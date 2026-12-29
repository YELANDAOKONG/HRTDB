using HRTDB.Domain.Enums;
using static HRTDB.Domain.Enums.MedicationCategory;
using static HRTDB.Domain.Enums.RouteOfAdministration;

namespace HRTDB.Domain.Models;

/// <summary>Reusable definitions for creating separate products with their own strengths and IDs.</summary>
public static class MedicationCatalog
{
    public sealed class Entry(string code, string name, MedicationCategory category,
        params RouteOfAdministration[] routes)
    {
        public string Code { get; } = code;
        public string Name { get; } = name;
        public MedicationCategory Category { get; } = category;
        public IReadOnlyList<RouteOfAdministration> CommonRoutes { get; } = Array.AsReadOnly(routes);

        public Medication CreateMedication(Guid profileId) => new()
        {
            ProfileId = profileId,
            SubstanceCode = Code,
            GenericName = Name,
            Category = Category,
            CommonRoutes = [.. CommonRoutes]
        };
    }

    public static IReadOnlyList<Entry> Entries { get; } = Array.AsReadOnly<Entry>(
    [
        new("E1", "Estrone", Estrogen, Vaginal),
        new("ESTROPIPATE", "Estropipate", Estrogen, Oral),
        new("E3", "Estriol", Estrogen, Oral, Vaginal),
        new("EE", "Ethinyl estradiol", Estrogen, Oral),
        new("CEE", "Conjugated estrogens", Estrogen, Oral),
        new("PEP", "Polyestradiol phosphate", Estrogen, IntramuscularInjection),
        new("DES", "Diethylstilbestrol", Estrogen, Oral),
        new("EMP", "Estramustine phosphate", Other, Oral),
        new("E2", "Estradiol", Estrogen, Oral, Sublingual, TransdermalGel, TransdermalPatch),
        new("EV", "Estradiol valerate", Estrogen, Oral, Sublingual, IntramuscularInjection),
        new("EB", "Estradiol benzoate", Estrogen, IntramuscularInjection),
        new("EC", "Estradiol cypionate", Estrogen, IntramuscularInjection),
        new("EN", "Estradiol enanthate", Estrogen, IntramuscularInjection),
        new("EU", "Estradiol undecylate", Estrogen, IntramuscularInjection),
        new("T", "Testosterone", Androgen, TransdermalGel, TransdermalPatch, Intranasal, Implant),
        new("TC", "Testosterone cypionate", Androgen, IntramuscularInjection, SubcutaneousInjection),
        new("TE", "Testosterone enanthate", Androgen, IntramuscularInjection, SubcutaneousInjection),
        new("TU", "Testosterone undecanoate", Androgen, Oral, IntramuscularInjection),
        new("P4", "Progesterone", Progestogen, Oral),
        new("DYG", "Dydrogesterone", Progestogen, Oral),
        new("CMA", "Chlormadinone acetate", Progestogen, Oral),
        new("MPA", "Medroxyprogesterone acetate", Progestogen, Oral, IntramuscularInjection),
        new("NET", "Norethisterone", Progestogen, Oral),
        new("CPA", "Cyproterone acetate", Antiandrogen, Oral),
        new("SPIRO", "Spironolactone", Antiandrogen, Oral),
        new("BICA", "Bicalutamide", Antiandrogen, Oral),
        new("FLU", "Flutamide", Antiandrogen, Oral),
        new("FIN", "Finasteride", FiveAlphaReductaseInhibitor, Oral),
        new("DUT", "Dutasteride", FiveAlphaReductaseInhibitor, Oral),
        new("RLX", "Raloxifene", Serm, Oral),
        new("TAM", "Tamoxifen", Serm, Oral),
        new("LEUP", "Leuprorelin", GnrhAgonist, IntramuscularInjection, SubcutaneousInjection),
        new("TRIP", "Triptorelin", GnrhAgonist, IntramuscularInjection),
        new("GOS", "Goserelin", GnrhAgonist, Implant),
        new("HIST", "Histrelin", GnrhAgonist, Implant),
        new("BUS", "Buserelin", GnrhAgonist, Intranasal, SubcutaneousInjection),
        new("NAF", "Nafarelin", GnrhAgonist, Intranasal),
        new("DEG", "Degarelix", GnrhAntagonist, SubcutaneousInjection),
        new("CET", "Cetrorelix", GnrhAntagonist, SubcutaneousInjection),
        new("GAN", "Ganirelix", GnrhAntagonist, SubcutaneousInjection),
        new("REL", "Relugolix", GnrhAntagonist, Oral),
        new("ELA", "Elagolix", GnrhAntagonist, Oral),
        new("LINZ", "Linzagolix", GnrhAntagonist, Oral),
        new("GNRH", "Unspecified GnRH therapy", UnspecifiedGnrhTherapy)
    ]);

    private static readonly Dictionary<string, Entry> Lookup = BuildLookup();

    public static Entry? Find(string codeOrName) => Lookup.GetValueOrDefault(codeOrName.Trim());

    private static Dictionary<string, Entry> BuildLookup()
    {
        var lookup = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Entries)
        {
            lookup.Add(entry.Code, entry);
            if (!lookup.Comparer.Equals(entry.Code, entry.Name))
                lookup.Add(entry.Name, entry);
        }

        lookup.Add("Oestrone", lookup["E1"]);
        lookup.Add("Oestriol", lookup["E3"]);
        lookup.Add("Piperazine estrone sulfate", lookup["ESTROPIPATE"]);
        lookup.Add("Piperazine estrone sulphate", lookup["ESTROPIPATE"]);
        lookup.Add("BICAL", lookup["BICA"]);
        lookup.Add("RALOX", lookup["RLX"]);
        lookup.Add("EEn", lookup["EN"]);
        lookup.Add("Leuprolide", lookup["LEUP"]);
        lookup.Add("Norethindrone", lookup["NET"]);
        lookup.Add("Micronized progesterone", lookup["P4"]);
        return lookup;
    }
}
