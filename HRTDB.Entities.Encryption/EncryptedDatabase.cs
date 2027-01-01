using System.Security.Cryptography;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using HRTDB.Cryptography.Algorithms;
using HRTDB.Domain.Models;

namespace HRTDB.Entities.Encryption;

/// <summary>Unlocks a local SQLite file. Dispose all contexts before disposing this store.</summary>
public sealed class EncryptedDatabase : IDisposable
{
    private readonly StoreKeys _keys;
    private readonly ServiceProvider _services = new ServiceCollection().AddEntityFrameworkSqlite().BuildServiceProvider();
    private readonly DbContextOptions<HrtDbContext> _options;
    private bool _disposed;

    private EncryptedDatabase(string connectionString, StoreKeys keys)
    {
        _keys = keys;
        // Converters belong to this store. Neither model nor compiled queries may cross stores.
        _options = new DbContextOptionsBuilder<HrtDbContext>()
            .UseSqlite(connectionString)
            .UseInternalServiceProvider(_services)
            .Options;
    }

    public HrtDbContext CreateContext()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new HrtDbContext(_options, _keys);
    }

    /// <summary>Creates or unlocks a store using Argon2id on the supplied password bytes.</summary>
    public static Task<EncryptedDatabase> OpenAsync(string path, ReadOnlyMemory<byte> password,
        CancellationToken cancellationToken = default)
    {
        if (password.IsEmpty)
        {
            throw new ArgumentException("A password is required.", nameof(password));
        }
        return OpenCoreAsync(path, password, StoreKeys.FromPassword, cancellationToken);
    }

    /// <summary>Creates or unlocks a store using HKDF-SHA-512 on caller-supplied random key material.</summary>
    /// <remarks>Supply at least 32 random bytes. The caller owns the key and must keep it valid until completion.</remarks>
    public static Task<EncryptedDatabase> OpenWithKeyAsync(string path, ReadOnlyMemory<byte> keyMaterial,
        CancellationToken cancellationToken = default)
    {
        if (keyMaterial.Length < 32)
        {
            throw new ArgumentException("The external encryption key must contain at least 32 bytes.", nameof(keyMaterial));
        }
        return OpenCoreAsync(path, keyMaterial, StoreKeys.FromKey, cancellationToken);
    }

    private static async Task<EncryptedDatabase> OpenCoreAsync(string path, ReadOnlyMemory<byte> credential,
        Func<ReadOnlyMemory<byte>, byte[], StoreKeys> deriveKeys, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
        var options = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(path), ForeignKeys = true, Pooling = false
        };
        await using var connection = new SqliteConnection(options.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = connection.BeginTransaction();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM sqlite_schema WHERE name NOT GLOB 'sqlite_*')";
        var empty = (long)(await command.ExecuteScalarAsync(cancellationToken))! == 0;
        var salt = PasswordKeyDerivation.GenerateSalt();
        byte[]? verifier = null;
        if (!empty)
        {
            command.CommandText = "SELECT EXISTS(SELECT 1 FROM sqlite_schema WHERE type = 'table' AND name = 'StoreKeys')";
            if ((long)(await command.ExecuteScalarAsync(cancellationToken))! == 0)
            {
                throw new InvalidDataException("The file is not an encrypted HRTDB database.");
            }
            command.CommandText = "SELECT Salt, Verifier FROM StoreKeys WHERE Id = 1";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken) ||
                reader.GetValue(0) is not byte[] storedSalt || storedSalt.Length != PasswordKeyDerivation.SaltLength ||
                reader.GetValue(1) is not byte[] storedVerifier || storedVerifier.Length != MessageAuthentication.TagLength)
            {
                throw new CryptographicException("Invalid encrypted store metadata.");
            }
            salt = storedSalt;
            verifier = storedVerifier;
        }
        var keys = deriveKeys(credential, salt);
        options.Mode = SqliteOpenMode.ReadWrite;
        var store = new EncryptedDatabase(options.ConnectionString, keys);
        try
        {
            if (empty)
            {
                command.CommandText = """
                    CREATE TABLE StoreKeys (Id INTEGER PRIMARY KEY CHECK (Id = 1), Salt BLOB NOT NULL, Verifier BLOB NOT NULL);
                    """;
                await command.ExecuteNonQueryAsync(cancellationToken);
                await using var context = store.CreateContext();
                context.Database.SetDbConnection(connection);
                await context.Database.UseTransactionAsync(transaction, cancellationToken);
                command.CommandText = context.Database.GenerateCreateScript();
                await command.ExecuteNonQueryAsync(cancellationToken);
                context.LabMarkers.AddRange(BuiltInLabMarkers.Create());
                await context.SaveChangesAsync(cancellationToken);
            }

            // The virtual columns supply the row identity. Authenticate their definitions at unlock.
            command.CommandText = """
                SELECT CAST(group_concat(hex(sql), ':' ORDER BY name) AS BLOB)
                FROM sqlite_schema WHERE type = 'table' AND name NOT GLOB 'sqlite_*'
                """;
            var schema = (byte[])(await command.ExecuteScalarAsync(cancellationToken))!;
            var tag = keys.Tag("Store table definitions", schema);
            if (empty)
            {
                command.CommandText = "INSERT INTO StoreKeys VALUES (1, $salt, $tag)";
                command.Parameters.AddWithValue("$salt", salt);
                command.Parameters.AddWithValue("$tag", tag);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            else if (!CryptographicOperations.FixedTimeEquals(tag, verifier!))
            {
                throw new CryptographicException("Invalid credentials or incompatible encrypted store schema.");
            }
            await transaction.CommitAsync(cancellationToken);
            return store;
        }
        catch
        {
            store.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _keys.Dispose();
        _services.Dispose();
    }
}
