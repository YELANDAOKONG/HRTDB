using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using HRTDB.Domain.Models;

namespace HRTDB.Entities.Encryption.Configurations;

internal static class FieldMapping
{
    private const string Ciphertext = "HRTDB:Ciphertext";
    private const string Source = "HRTDB:BlindIndexSource";

    internal static void Configure(ModelBuilder builder, StoreKeys keys)
    {
        foreach (var entity in builder.Model.GetEntityTypes().ToArray())
        {
            var fields = entity.GetProperties().Where(IsEncrypted).ToHashSet();
            foreach (var index in entity.GetIndexes().Where(i => i.Properties.Any(fields.Contains)).ToArray())
            {
                var properties = index.Properties.Select(p => fields.Contains(p) ? BlindIndex(entity, p) : p).ToArray();
                var filter = index.GetFilter();
                var unique = index.IsUnique;
                entity.RemoveIndex(index);
                var replacement = entity.AddIndex(properties);
                replacement.IsUnique = unique;
                replacement.SetFilter(filter);
            }

            foreach (var field in fields)
            {
                var type = Nullable.GetUnderlyingType(field.ClrType) ?? field.ClrType;
                var existing = type.IsEnum ? null : field.GetValueConverter();
                var provider = existing?.ProviderClrType ?? type;
                var table = StoreObjectIdentifier.Table(entity.GetTableName()!);
                var column = field.GetColumnName(table)!;
                var cipher = new FieldCipher(keys, table.Name + "." + column);
                var backing = entity.AddProperty(field.Name + "Ciphertext", typeof(byte[]));
                backing.SetColumnName(column);
                backing.IsNullable = field.IsNullable;
                var keySql = string.Join(" || ':' || ", entity.FindPrimaryKey()!.Properties
                    .Select(p => $"\"{p.GetColumnName(table)}\""));
                // A virtual column supplies the actual primary key even for scalar projections.
                field.SetColumnName(column + "Bound");
                field.SetComputedColumnSql($"CAST({keySql} || X'00' || \"{column}\" AS BLOB)");
                field.ValueGenerated = ValueGenerated.OnAddOrUpdate;
                field.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
                field.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
                backing.SetAnnotation(Ciphertext, new BoundField(field.Name, cipher, existing, provider));
                var converter = (ValueConverter)Activator.CreateInstance(
                    typeof(FieldConverter<>).MakeGenericType(provider), cipher)!;
                field.SetProviderClrType(null);
                field.SetValueConverter(existing?.ComposeWith(converter) ?? converter);
                field.SetColumnType("BLOB");
            }
        }
    }

    private static bool IsEncrypted(IMutableProperty field)
    {
        var type = Nullable.GetUnderlyingType(field.ClrType) ?? field.ClrType;
        if (type == typeof(Guid) || field.IsKey() || field.IsForeignKey())
        {
            return false;
        }
        if (type == typeof(DateOnly))
        {
            return field.DeclaringType.ClrType == typeof(Profile);
        }
        if (type == typeof(DateTimeOffset) || type == typeof(TimeOnly) || type == typeof(TimeSpan))
        {
            return false;
        }
        return field.Name is not ("Position" or "Row" or "Column" or "Revision" or "IsBuiltIn");
    }

    private static IMutableProperty BlindIndex(IMutableEntityType entity, IMutableProperty source)
    {
        var name = source.Name + "Index";
        var property = entity.FindProperty(name) ?? entity.AddProperty(name, typeof(byte[]));
        property.IsNullable = source.IsNullable;
        property.SetAnnotation(Source, source.Name);
        return property;
    }

    internal static void PrepareFields(HrtDbContext context, StoreKeys keys)
    {
        foreach (var entry in context.ChangeTracker.Entries()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            var row = string.Join(":", entry.Metadata.FindPrimaryKey()!.Properties.Select(p =>
            {
                var part = entry.Property(p.Name);
                if (part.IsTemporary)
                {
                    throw new InvalidOperationException("Encrypted rows require permanent keys before saving.");
                }
                return part.CurrentValue switch
                {
                    Guid id => id.ToString("D").ToUpperInvariant(),
                    int position => position.ToString(CultureInfo.InvariantCulture),
                    _ => throw new InvalidOperationException("Unsupported row key.")
                };
            }));
            foreach (var property in entry.Metadata.GetProperties())
            {
                if (property[Ciphertext] is BoundField field)
                {
                    var input = entry.Property(field.Name);
                    if (entry.State == EntityState.Added || input.IsModified)
                    {
                        entry.Property(property.Name).CurrentValue = field.Encrypt(input.CurrentValue, row);
                    }
                    continue;
                }
                if (property[Source] is not string name)
                {
                    continue;
                }
                var source = entry.Property(name);
                if (entry.State != EntityState.Added && !source.IsModified)
                {
                    continue;
                }
                var bytes = source.CurrentValue switch
                {
                    null => null,
                    string text => Encoding.UTF8.GetBytes(text),
                    Enum value => FieldEncoding.Encode(Convert.ToInt32(value)),
                    _ => throw new InvalidOperationException("Unsupported blind index type.")
                };
                try
                {
                    entry.Property(property.Name).CurrentValue = bytes == null ? null :
                        keys.Tag("Index " + entry.Metadata.Name + "." + name, bytes);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(bytes);
                }
            }
        }
    }
}
