using HRTDB.Domain.Enums;

namespace HRTDB.Domain.UnitConversion;

/// <summary>
/// Provides unit conversion utilities for <see cref="LabUnit"/> values.
/// </summary>
/// <remarks>
/// <para>
/// <b>Pure scale conversions</b> (mass↔mass or molar↔molar of the same dimension) are always
/// lossless and require no analyte-specific data.
/// </para>
/// <para>
/// <b>Cross-dimension conversions</b> (mass concentration ↔ molar concentration) require the
/// molecular weight of the analyte in g/mol. Use <see cref="MolecularWeights"/> for common
/// HRT-related analytes, or supply the value directly to
/// <see cref="Convert(decimal, LabUnit, LabUnit, decimal)"/>.
/// </para>
/// </remarks>
public static class LabUnitConverter
{
    // ── Molecular weights (g/mol, PubChem average mass) ──────────────────────

    /// <summary>
    /// Molecular weights (g/mol) for common HRT-related analytes.
    /// Source: PubChem average molecular mass values.
    /// </summary>
    public static class MolecularWeights
    {
        /// <summary>Estradiol (E2) — C₁₈H₂₄O₂ — 272.38 g/mol.</summary>
        public const decimal Estradiol = 272.38m;

        /// <summary>Estrone (E1) — C₁₈H₂₂O₂ — 270.37 g/mol.</summary>
        public const decimal Estrone = 270.37m;

        /// <summary>Estriol (E3) — C₁₈H₂₄O₃ — 288.38 g/mol.</summary>
        public const decimal Estriol = 288.38m;

        /// <summary>Testosterone — C₁₉H₂₈O₂ — 288.42 g/mol.</summary>
        public const decimal Testosterone = 288.42m;

        /// <summary>Dihydrotestosterone (DHT) — C₁₉H₃₀O₂ — 290.44 g/mol.</summary>
        public const decimal Dht = 290.44m;

        /// <summary>DHEA (Dehydroepiandrosterone) — C₁₉H₂₈O₂ — 288.42 g/mol.</summary>
        public const decimal Dhea = 288.42m;

        /// <summary>DHEA-S (Dehydroepiandrosterone sulfate) — C₁₉H₂₈O₅S — 368.50 g/mol.</summary>
        public const decimal DheaS = 368.50m;

        /// <summary>Progesterone — C₂₁H₃₀O₂ — 314.46 g/mol.</summary>
        public const decimal Progesterone = 314.46m;

        /// <summary>Cortisol — C₂₁H₃₀O₅ — 362.46 g/mol.</summary>
        public const decimal Cortisol = 362.46m;

        /// <summary>Aldosterone — C₂₁H₂₈O₅ — 360.44 g/mol.</summary>
        public const decimal Aldosterone = 360.44m;
    }

    // ── Scale factors (all expressed relative to base SI unit per litre) ─────
    //   Mass base: g/L  |  Molar base: mol/L
    //   Factors map each LabUnit to (gPerL_factor, molPerL_factor).
    //   Exactly one of the two will be non-null for any given unit family.

    private static readonly Dictionary<LabUnit, (decimal? gPerLFactor, decimal? molPerLFactor)>
        ScaleToBase = new()
        {
            // ── Mass concentration (relative to g/L) ─────────────────────────
            // μg/mL = μg/mL × (1e-6 g/μg) × (1000 mL/L) = 1e-3 g/L
            { LabUnit.UgPerMl,         (1e-3m,  null) },
            // μg/dL = μg/dL × (1e-6) × (10 dL/L) = 1e-5 g/L
            { LabUnit.UgPerDl,         (1e-5m,  null) },
            // μg/L  = 1e-6 g/L
            { LabUnit.UgPerL,          (1e-6m,  null) },
            // ng/mL = 1e-9 × 1000 = 1e-6 g/L
            { LabUnit.NgPerMl,         (1e-6m,  null) },
            // ng/dL = 1e-9 × 10   = 1e-8 g/L
            { LabUnit.NgPerDl,         (1e-8m,  null) },
            // ng/L  = 1e-9 g/L
            { LabUnit.NgPerL,          (1e-9m,  null) },
            // pg/mL = 1e-12 × 1000 = 1e-9 g/L
            { LabUnit.PgPerMl,         (1e-9m,  null) },
            // pg/dL = 1e-12 × 10   = 1e-11 g/L
            { LabUnit.PgPerDl,         (1e-11m, null) },
            // pg/L  = 1e-12 g/L
            { LabUnit.PgPerL,          (1e-12m, null) },
            // g/L   = 1 g/L
            { LabUnit.GPerL,           (1m,     null) },
            // g/dL  = 10 g/L
            { LabUnit.GPerDl,          (10m,    null) },
            // mg/dL = 1e-3 × 10 = 1e-2 g/L
            { LabUnit.MgPerDl,         (1e-2m,  null) },

            // ── Molar concentration (relative to mol/L) ──────────────────────
            // nmol/mL = 1e-9 × 1000 = 1e-6 mol/L
            { LabUnit.NmolPerMl,       (null, 1e-6m)  },
            // nmol/dL = 1e-9 × 10   = 1e-8 mol/L
            { LabUnit.NmolPerDl,       (null, 1e-8m)  },
            // nmol/L  = 1e-9 mol/L
            { LabUnit.NmolPerL,        (null, 1e-9m)  },
            // pmol/dL = 1e-12 × 10  = 1e-11 mol/L
            { LabUnit.PmolPerDl,       (null, 1e-11m) },
            // pmol/L  = 1e-12 mol/L
            { LabUnit.PmolPerL,        (null, 1e-12m) },
            // mmol/L  = 1e-3 mol/L
            { LabUnit.MmolPerL,        (null, 1e-3m)  },

            // ── Percentage, counts, enzyme activity ──────────────────────────
            // These units are not interconvertible with mass/molar units.
            { LabUnit.Percentage,      (null, null) },
            { LabUnit.NumberPerMicroL, (null, null) },
            { LabUnit.UPerL,           (null, null) },
            { LabUnit.MEqPerL,         (null, null) },

            // ── International units ──────────────────────────────────────────
            // IU-family units are substance-specific and not interconvertible here.
            { LabUnit.IuPerMl,         (null, null) },
            { LabUnit.MiuPerMl,        (null, null) },
            { LabUnit.MicroIuPerMl,    (null, null) },
            { LabUnit.IuPerL,          (null, null) },
            { LabUnit.MiuPerL,         (null, null) },
        };

    // ── Public API ───────────────────────────────────────────────────────────

    /// <summary>
    /// Converts a value between two <see cref="LabUnit"/> values of the same dimension
    /// (mass↔mass or molar↔molar). No molecular weight required.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the conversion requires a molecular weight (cross-dimension) or
    /// when the units are not interconvertible (e.g., percentage, IU-family).
    /// </exception>
    public static decimal Convert(decimal value, LabUnit from, LabUnit to)
    {
        if (from == to) return value;

        var (fromG, fromMol) = GetScale(from);
        var (toG,   toMol)   = GetScale(to);

        // Same dimension: mass↔mass
        if (fromG.HasValue && toG.HasValue)
            return value * (fromG.Value / toG.Value);

        // Same dimension: molar↔molar
        if (fromMol.HasValue && toMol.HasValue)
            return value * (fromMol.Value / toMol.Value);

        // Cross-dimension: need molecular weight
        if ((fromG.HasValue && toMol.HasValue) || (fromMol.HasValue && toG.HasValue))
            throw new InvalidOperationException(
                $"Converting from {from} to {to} requires the analyte's molecular weight. " +
                $"Use {nameof(Convert)}(value, from, to, molecularWeightGPerMol) instead.");

        throw new InvalidOperationException(
            $"Unit {from} and {to} are not interconvertible (e.g., percentage, IU-family, mEq/L).");
    }

    /// <summary>
    /// Converts a value between any two <see cref="LabUnit"/> values, including
    /// cross-dimension (mass ↔ molar) conversions.
    /// </summary>
    /// <param name="value">The numeric value to convert.</param>
    /// <param name="from">Source unit.</param>
    /// <param name="to">Target unit.</param>
    /// <param name="molecularWeightGPerMol">
    /// Molecular weight of the analyte in g/mol. Use <see cref="MolecularWeights"/> for
    /// common HRT analytes. Required only for cross-dimension conversions; ignored otherwise.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="molecularWeightGPerMol"/> is zero or negative.
    /// </exception>
    public static decimal Convert(decimal value, LabUnit from, LabUnit to,
        decimal molecularWeightGPerMol)
    {
        if (from == to) return value;
        if (molecularWeightGPerMol <= 0)
            throw new ArgumentOutOfRangeException(nameof(molecularWeightGPerMol),
                "Molecular weight must be positive.");

        var (fromG, fromMol) = GetScale(from);
        var (toG,   toMol)   = GetScale(to);

        // Same dimension — MW not needed but accepted
        if (fromG.HasValue && toG.HasValue)
            return value * (fromG.Value / toG.Value);

        if (fromMol.HasValue && toMol.HasValue)
            return value * (fromMol.Value / toMol.Value);

        // Cross-dimension: mass → molar
        // v_gPerL = value × fromG
        // v_molPerL = v_gPerL / MW
        // result = v_molPerL / toMol
        if (fromG.HasValue && toMol.HasValue)
        {
            decimal gPerL   = value * fromG.Value;
            decimal molPerL = gPerL / molecularWeightGPerMol;
            return molPerL / toMol.Value;
        }

        // Cross-dimension: molar → mass
        if (fromMol.HasValue && toG.HasValue)
        {
            decimal molPerL = value * fromMol.Value;
            decimal gPerL   = molPerL * molecularWeightGPerMol;
            return gPerL / toG.Value;
        }

        throw new InvalidOperationException(
            $"Unit {from} and {to} are not interconvertible (e.g., percentage, IU-family, mEq/L).");
    }

    /// <summary>
    /// Returns true if the two units can be converted without a molecular weight.
    /// </summary>
    public static bool CanConvertDirect(LabUnit from, LabUnit to)
    {
        if (from == to) return true;
        var (fromG, fromMol) = GetScale(from);
        var (toG,   toMol)   = GetScale(to);
        return (fromG.HasValue && toG.HasValue) || (fromMol.HasValue && toMol.HasValue);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static (decimal? gPerLFactor, decimal? molPerLFactor) GetScale(LabUnit unit)
    {
        if (ScaleToBase.TryGetValue(unit, out var s)) return s;
        throw new ArgumentOutOfRangeException(nameof(unit), $"Unsupported LabUnit: {unit}");
    }
}
