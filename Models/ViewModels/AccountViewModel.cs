using PetKoYan.Models.Dtos;

namespace PetKoYan.Models.ViewModels;

/// <summary>
/// ViewModel for the Account Settings page (<c>Views/Account/Index.cshtml</c>).
/// Separates profile info editing from password updating into clean strongly-typed forms.
/// </summary>
public class AccountViewModel
{
    public UserAccount User { get; set; } = new();
    public UpdateAccountRequest ProfileForm { get; set; } = new();
    public ChangePasswordRequest PasswordForm { get; set; } = new();
    public string? PasswordMessage { get; set; }
}
