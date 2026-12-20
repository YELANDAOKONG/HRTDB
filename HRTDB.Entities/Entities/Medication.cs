namespace HRTDB.Entities.Entities;

public class Medication : Domain.Models.Medication
{
    public ICollection<MedicationLog> MedicationLogs { get; set; } = [];
}
