namespace HRTDB.Domain.UnitConversion;

public sealed record HormoneMass(string ParentCode, decimal MolecularWeight, decimal ParentMolecularWeight)
{
    public decimal ParentMassMg(decimal compoundMg)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(compoundMg);
        return compoundMg * ParentMolecularWeight / MolecularWeight;
    }
}
