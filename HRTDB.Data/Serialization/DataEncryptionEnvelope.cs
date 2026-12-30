namespace HRTDB.Data.Serialization;

internal sealed class DataEncryptionEnvelope
{
    public required EnvelopeVersion EnvelopeVersion { get; init; }
    public string KeyDerivation { get; init; } = string.Empty;
    public byte[] Salt { get; init; } = [];
    public byte[] Ciphertext { get; init; } = [];
}
