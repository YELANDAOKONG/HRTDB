using System.Collections.Immutable;

namespace HRTDB.Synchronization.Models;

public sealed record EncryptedBlock(Guid BlockId, long KeyEpoch, ImmutableArray<byte> Ciphertext);
