namespace HRTDB.Data.Serialization;

internal readonly record struct EnvelopeVersion(int Major, int Minor, int Patch, int Revision)
{
    internal static EnvelopeVersion Current => new(0, 0, 0, 0);

    public override string ToString() => FormattableString.Invariant($"{Major}.{Minor}.{Patch}.{Revision}");
}
