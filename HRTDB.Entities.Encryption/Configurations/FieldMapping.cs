using System.Security.Cryptography;
using System.Text;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using HRTDB.Domain.Models;

namespace HRTDB.Entities.Encryption.Configurations;

internal static class FieldMapping
{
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
                var cipher = new FieldCipher(keys, entity.Name + "." + field.Name);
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

    internal static void UpdateIndexes(HrtDbContext context, StoreKeys keys)
    {
        foreach (var entry in context.ChangeTracker.Entries()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            foreach (var property in entry.Metadata.GetProperties())
            {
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
                    Enum value => FieldConverter<int>.Encode(Convert.ToInt32(value)),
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
