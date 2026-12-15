namespace PetKoYan.Models;

public enum UserRole
{
    User,
    Admin
}

public enum HealthRecordStatus
{
    Upcoming,
    Completed,
    Overdue
}

public enum SupplyStatus
{
    Needed,
    Bought,
    Low
}

public enum PlaceType
{
    Clinic,
    Park,
    Cafe,
    Others
}
