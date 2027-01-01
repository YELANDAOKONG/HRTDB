using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HRTDB.Entities.Encryption.Configurations;

internal sealed class BoundField(string name, FieldCipher cipher, ValueConverter? conversion, Type provider)
{
    public string Name => name;

    internal byte[]? Encrypt(object? value, string row)
    {
        if (value is null)
        {
            return null;
        }
        var input = conversion == null ? value : conversion.ConvertToProvider(value);
        var bytes = FieldEncoding.Encode(input!);
        return cipher.Encrypt(bytes, provider == typeof(byte[]) || provider == typeof(string), row);
    }
}
