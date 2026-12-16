namespace PetKoYan.Models.ViewModels;

/// <summary>
/// ViewModel for the reusable Care Calendar partial (<c>Views/Shared/_CareCalendar.cshtml</c>).
/// Supports browsing previous and next months while highlighting upcoming and overdue appointments.
/// </summary>
public class CareCalendarViewModel
{
    public int Year { get; set; } = DateTime.Now.Year;
    public int Month { get; set; } = DateTime.Now.Month;
    public int ActivePetIndex { get; set; }
    public List<HealthRecord> UpcomingRecords { get; set; } = new();

    public DateTime FirstOfMonth => new(Year, Month, 1);
    public DateTime PreviousMonth => FirstOfMonth.AddMonths(-1);
    public DateTime NextMonth => FirstOfMonth.AddMonths(1);

    public int OverdueCount => UpcomingRecords.Count(r => r.EffectiveStatus == HealthRecordStatus.Overdue);
    public int PendingUpcomingCount => UpcomingRecords.Count(r => r.EffectiveStatus == HealthRecordStatus.Upcoming);
}

/// <summary>
/// ViewModel for the reusable Health Record card partial (<c>Views/Shared/_HealthRecordCard.cshtml</c>).
/// Used in read-only preview mode on the Dashboard and in full edit mode on the Pet Passport page.
/// </summary>
public class HealthRecordCardViewModel
{
    public long PetId { get; set; }
    public int ActivePetIndex { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string PetAnimalType { get; set; } = string.Empty;
    public string PetBirthday { get; set; } = string.Empty;
    public List<HealthRecord> Records { get; set; } = new();
    public bool Editable { get; set; }
    public bool IsEditing { get; set; }
    public long? EditingRecordId { get; set; }
}

/// <summary>
/// Represents a single upcoming or overdue vaccination/appointment reminder shown in the topbar notification bell.
/// </summary>
public class VaccinationNotificationViewModel
{
    public long RecordId { get; set; }
    public int PetIndex { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string RecordName { get; set; } = string.Empty;
    public DateOnly AppointmentDate { get; set; }
    public string Provider { get; set; } = string.Empty;
    public bool IsOverdue { get; set; }
    public int DaysUntilDue { get; set; }

    public string DueLabel => DaysUntilDue switch
    {
        < -1 => $"Overdue by {Math.Abs(DaysUntilDue)} days",
        -1 => "Overdue by 1 day",
        0 => "Due today",
        1 => "Due tomorrow",
        _ => $"Due in {DaysUntilDue} days"
    };
}
