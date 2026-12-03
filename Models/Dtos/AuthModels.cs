using System.ComponentModel.DataAnnotations;

namespace PetKoYan.Models.Dtos;

public class ServiceResult
{
    public bool Succeeded { get; init; }
    public string? ErrorMessage { get; init; }

    public static ServiceResult Ok() => new() { Succeeded = true };
    public static ServiceResult Fail(string error) => new() { Succeeded = false, ErrorMessage = error };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; init; }

    public static ServiceResult<T> Ok(T data) => new() { Succeeded = true, Data = data };
    public new static ServiceResult<T> Fail(string error) => new() { Succeeded = false, ErrorMessage = error };
}

public class LoginRequest
{
    [Required(ErrorMessage = "Username or email is required.")]
    public string Username { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
    public string Password { get; set; } = string.Empty;
}

public class SignupRequest
{
    [Required(ErrorMessage = "Owner name is required.")]
    [StringLength(120)]
    public string OwnerName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Username is required.")]
    [StringLength(80)]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
    public string Password { get; set; } = string.Empty;
}

public class AdminLoginRequest
{
    [Required(ErrorMessage = "Admin code is required.")]
    public string AdminCode { get; set; } = string.Empty;
}

public class UpdateAccountRequest
{
    [Required(ErrorMessage = "Owner name is required.")]
    [StringLength(120)]
    public string OwnerName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Username is required.")]
    [StringLength(80)]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(200)]
    public string Email { get; set; } = string.Empty;
}

public class ChangePasswordRequest
{
    [Required(ErrorMessage = "Current password is required.")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "New password is required.")]
    [MinLength(8, ErrorMessage = "New password must be at least 8 characters.")]
    public string NewPassword { get; set; } = string.Empty;
}
