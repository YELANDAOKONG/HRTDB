using System.Security.Cryptography;

using MessagePack;
using Newtonsoft.Json.Bson;
using Newtonsoft.Json.Linq;

using HRTDB.Data.Enums;
using HRTDB.Data.Models;

namespace HRTDB.Data.Tests;

public sealed class MessagePackDataTests
{
    // Produced by Python msgpack 1.1.2 with use_bin_type=True; do not regenerate with the .NET writer.
    private const string PythonSnapshot = """
        3gATrkdlbmVyYWxWZXJzaW9uhaVNYWpvcgClTWlub3IApVBhdGNoAKhSZXZpc2lvbgCkVHlwZadVbmtub3duqFByb2ZpbGVzkYip
        Q3JlYXRlZEF02SEyMDI2LTAxLTAyVDAwOjAwOjAwLjAwMDAwMDErMDE6MDCpVXBkYXRlZEF0vDIwMjYtMDEtMDJUMDA6MDA6MDAu
        MDAwMDAwMFqiSWTZJDEwMDAwMDAwLTAwMDAtMDAwMC0wMDAwLTAwMDAwMDAwMDAwMatEaXNwbGF5TmFtZaPpm6qmSGVpZ2h0vjE3
        MC4xMjM0NTY3ODkwMTIzNDU2Nzg5MDEyMzQ1NqpIZWlnaHRVbml0qkNlbnRpbWV0ZXKmV2VpZ2h0pTFFLTI4qldlaWdodFVuaXSo
        S2lsb2dyYW2rTWVkaWNhdGlvbnOQrk1lZGljYXRpb25Mb2dzkLNNZWRpY2F0aW9uVGVtcGxhdGVzkK9NZWRpY2F0aW9uUGxhbnOQ
        rUludmVudG9yeUxvdHOQqkxhYk1hcmtlcnOQqkxhYlJlcG9ydHOQtkJvZHlNZWFzdXJlbWVudFJlY29yZHOQuUdlbmVyYWxNZWFz
        dXJlbWVudFJlY29yZHOQrkpvdXJuYWxSZWNvcmRzkYepQ3JlYXRlZEF02SEyMDI2LTAxLTAyVDAwOjAwOjAwLjAwMDAwMDErMDE6
        MDCpVXBkYXRlZEF0vDIwMjYtMDEtMDJUMDA6MDA6MDAuMDAwMDAwMFqiSWTZJDIwMDAwMDAwLTAwMDAtMDAwMC0wMDAwLTAwMDAw
        MDAwMDAwMqlQcm9maWxlSWTZJDEwMDAwMDAwLTAwMDAtMDAwMC0wMDAwLTAwMDAwMDAwMDAwMaREYXRlqjIwMjYtMDEtMDGpTW9v
        ZFNjb3Jlyz/gAAAAAAAApFRpbWXArU1lZGljYWxFdmVudHOQslN5bXB0b21EZWZpbml0aW9uc5CuU3ltcHRvbVJlY29yZHOQq0F0
        dGFjaG1lbnRzkYepQ3JlYXRlZEF02SEyMDI2LTAxLTAyVDAwOjAwOjAwLjAwMDAwMDErMDE6MDCpVXBkYXRlZEF0vDIwMjYtMDEt
        MDJUMDA6MDA6MDAuMDAwMDAwMFqiSWTZJDMwMDAwMDAwLTAwMDAtMDAwMC0wMDAwLTAwMDAwMDAwMDAwM69Kb3VybmFsUmVjb3Jk
        SWTZJDIwMDAwMDAwLTAwMDAtMDAwMC0wMDAwLTAwMDAwMDAwMDAwMqhGaWxlTmFtZapzYW1wbGUuYmluq0NvbnRlbnRUeXBluGFw
        cGxpY2F0aW9uL29jdGV0LXN0cmVhbadDb250ZW50xAMA/yq1RXN0aW1hdGlvblByZWZlcmVuY2VzkLBQZXJzb25hbFBrTW9kZWxz
        kKpNaWxlc3RvbmVzkA==
        """;

    [Fact]
    public void Import_PythonSnapshot_PreservesExactValues()
    {
        var snapshot = HrtDbData.Import(Convert.FromBase64String(PythonSnapshot), DataFormat.MessagePack);
        AssertSnapshotValues(snapshot);

        var reimported = HrtDbData.Import(HrtDbData.Export(snapshot, DataFormat.MessagePack), DataFormat.MessagePack);
        AssertSnapshotValues(reimported);
    }

    [Theory]
    [InlineData("90", "root must be a map")]
    [InlineData("8080", "exactly one document")]
    [InlineData("81a17882a161c0a161c0", "duplicate keys")]
    [InlineData("8101c0", "keys must be strings")]
    [InlineData("81a1ffc0", "invalid data")]
    [InlineData("81a178a1ff", "invalid data")]
    [InlineData("81a178c70000", "unsupported value type")]
    [InlineData("81a178ca3f800000", "unsupported value type")]
    [InlineData("81a178cb7ff0000000000000", "must be finite")]
    [InlineData("81a178cfffffffffffffffff", "invalid data")]
    [InlineData("81a178c402ff", "invalid data")]
    public void Import_MalformedMessagePack_RejectsInvalidEncoding(string hex, string errorText)
    {
        var data = Convert.FromHexString(hex);
        var error = Assert.Throws<InvalidDataException>(() => HrtDbData.Import(data, DataFormat.MessagePack));
        Assert.Contains(errorText, error.Message);
    }

    [Fact]
    public void Import_DeeplyNestedMessagePack_RejectsBeforeValidation()
    {
        const int nestedArrays = 32;
        byte[] data = [0x81, 0xa1, (byte)'x', .. Enumerable.Repeat((byte)0x91, nestedArrays), 0xc0];
        var error = Assert.Throws<InvalidDataException>(() => HrtDbData.Import(data, DataFormat.MessagePack));
        Assert.Contains("nesting depth", error.Message);
    }

    [Fact]
    public void Import_TooManyMessagePackValues_RejectsBeforeMaterializingArray()
    {
        const int elements = 1_000_000;
        byte[] data = [0x81, 0xa1, (byte)'x', 0xdd, 0x00, 0x0f, 0x42, 0x40, .. Enumerable.Repeat((byte)0xc0, elements)];
        var error = Assert.Throws<InvalidDataException>(() => HrtDbData.Import(data, DataFormat.MessagePack));
        Assert.Contains("value count", error.Message);
    }

    [Fact]
    public void Import_BsonEnvelopeReencodedAsMessagePack_RejectsChangedFormat()
    {
        var credentials = DataEncryptionCredentials.FromKey(RandomNumberGenerator.GetBytes(32));
        var bson = HrtDbData.Export(new DataSnapshot(), DataFormat.Bson, credentials);
        using var stream = new MemoryStream(bson, writable: false);
        using var reader = new BsonDataReader(stream);
        var envelope = JObject.Load(reader);
        var encoded = EncodeEnvelope(envelope);

        Assert.True(HrtDbData.IsEncrypted(encoded, DataFormat.MessagePack));
        var error = Assert.Throws<InvalidDataException>(() => HrtDbData.Import(encoded, DataFormat.MessagePack, credentials));
        Assert.Equal("The encrypted data could not be authenticated.", error.Message);
    }

    private static byte[] EncodeEnvelope(JObject envelope)
    {
        using MessagePackWriter writer = new();
        writer.WriteMapHeader(envelope.Count);
        writer.WriteString("EnvelopeVersion");
        var version = (JObject)envelope["EnvelopeVersion"]!;
        writer.WriteMapHeader(version.Count);
        foreach (var component in version.Properties())
        {
            writer.WriteString(component.Name);
            writer.WriteInt64(component.Value.Value<long>());
        }

        writer.WriteString("KeyDerivation");
        writer.WriteString(envelope.Value<string>("KeyDerivation"));
        writer.WriteString("Salt");
        writer.WriteBinary(envelope.Value<byte[]>("Salt").AsSpan());
        writer.WriteString("Ciphertext");
        writer.WriteBinary(envelope.Value<byte[]>("Ciphertext").AsSpan());
        return writer.ToArray();
    }

    private static void AssertSnapshotValues(DataSnapshot snapshot)
    {
        var profile = Assert.Single(snapshot.Profiles);
        Assert.Equal("雪", profile.DisplayName);
        Assert.Equal(170.12345678901234567890123456m, profile.Height);
        Assert.Equal(1e-28m, profile.Weight);
        var expectedInstant = new DateTimeOffset(2026, 1, 1, 23, 0, 0, TimeSpan.Zero).AddTicks(1);
        Assert.True(expectedInstant.EqualsExact(profile.CreatedAt));

        var journal = Assert.Single(snapshot.JournalRecords);
        Assert.Equal(profile.Id, journal.ProfileId);
        Assert.Equal(new DateOnly(2026, 1, 1), journal.Date);
        Assert.Null(journal.Time);
        Assert.Equal(0.5, journal.MoodScore);

        var attachment = Assert.Single(snapshot.Attachments);
        Assert.Equal(journal.Id, attachment.JournalRecordId);
        Assert.Equal([0, 255, 42], attachment.Content);
    }
}
