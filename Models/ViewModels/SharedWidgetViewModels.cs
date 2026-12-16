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
    public List<HealthRecord> Records { get; set; } = new();
    public bool Editable { get; set; }
    public bool IsEditing { get; set; }
}
