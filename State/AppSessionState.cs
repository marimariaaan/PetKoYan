using PetKoYan.Models;

namespace PetKoYan.State;

public static class AppRoutes
{
    public const string Home = "/";
    public const string Auth = "/auth";
    public const string Dashboard = "/dashboard";
    public const string Passport = "/passport";
    public const string Supplies = "/supplies";
    public const string Directory = "/directory";
    public const string Account = "/account";
}

public class AppSessionState
{
    public UserAccount? CurrentUser { get; private set; }
    public bool IsAuthenticated => CurrentUser is not null;
    public bool IsAdmin => CurrentUser?.Role == UserRole.Admin;
    public int ActivePetIndex { get; private set; }

    public event Action? OnChange;

    public void SetUser(UserAccount user)
    {
        CurrentUser = user;
        ActivePetIndex = 0;
        NotifyStateChanged();
    }

    public void UpdateCurrentUser(UserAccount updatedUser)
    {
        CurrentUser = updatedUser;
        NotifyStateChanged();
    }

    public void SetActivePetIndex(int index)
    {
        ActivePetIndex = Math.Max(0, index);
        NotifyStateChanged();
    }

    public void ClearSession()
    {
        CurrentUser = null;
        ActivePetIndex = 0;
        NotifyStateChanged();
    }

    public void NotifyStateChanged() => OnChange?.Invoke();
}
