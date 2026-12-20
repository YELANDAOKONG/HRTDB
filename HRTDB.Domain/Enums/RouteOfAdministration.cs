namespace HRTDB.Domain.Enums;

/// <summary>
/// Route by which a medication is administered.
/// </summary>
public enum RouteOfAdministration
{
    /// <summary>Swallowed and absorbed via the gastrointestinal tract.</summary>
    Oral,

    /// <summary>Dissolved under the tongue for sublingual absorption.</summary>
    Sublingual,

    /// <summary>Dissolved between the gums and cheek for buccal absorption.</summary>
    Buccal,

    /// <summary>Applied via adhesive transdermal patch.</summary>
    TransdermalPatch,

    /// <summary>Applied as a topical gel onto the skin.</summary>
    TransdermalGel,

    /// <summary>Injected into muscle tissue (IM).</summary>
    IntramuscularInjection,

    /// <summary>Injected into subcutaneous fat (SC / SubQ).</summary>
    SubcutaneousInjection,

    /// <summary>Administered vaginally.</summary>
    Vaginal,

    /// <summary>Administered rectally.</summary>
    Rectal,

    /// <summary>Administered via nasal spray or drops.</summary>
    Intranasal,

    /// <summary>Surgically implanted pellet or rod.</summary>
    Implant,

    /// <summary>Injection recorded without a known anatomical route.</summary>
    UnspecifiedInjection
}
