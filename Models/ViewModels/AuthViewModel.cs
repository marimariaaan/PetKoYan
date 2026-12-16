using PetKoYan.Models.Dtos;

namespace PetKoYan.Models.ViewModels;

/// <summary>
/// ViewModel passed from <c>AuthController</c> to <c>Views/Auth/Index.cshtml</c>.
/// Holds the active tab ("login" or "signup"), form inputs, and any status/error message.
/// </summary>
public class AuthViewModel
{
    public string ActiveTab { get; set; } = "login";
    public bool IsAdminLogin { get; set; }
    public bool HasExistingUsers { get; set; }
    public string? Message { get; set; }

    public LoginRequest Login { get; set; } = new();
    public SignupRequest Signup { get; set; } = new();
    public string AdminCode { get; set; } = string.Empty;
}
