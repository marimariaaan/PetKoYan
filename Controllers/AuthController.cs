using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Handles user authentication: Login, Sign Up, Admin Access Code Login, Forgot Password, and Logout.
/// Uses standard MVC Post-Redirect-Get (PRG) flows with ASP.NET Core Cookie Authentication.
/// </summary>
public class AuthController : AppControllerBase
{
    private readonly IAuthService _authService;
    private readonly PetKoYanDbContext _db;

    public AuthController(IAuthService authService, PetKoYanDbContext db)
    {
        _authService = authService;
        _db = db;
    }

    /// <summary>GET /Auth — Displays the Login / Sign Up / Admin Access page.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(string tab = "login", bool admin = false)
    {
        // If already signed in, verify the account still exists in SQLite before redirecting.
        // If the DB was reset and the cookie is stale, sign it out to prevent a redirect loop.
        if (User.Identity?.IsAuthenticated == true)
        {
            var existingUser = await _authService.GetByIdAsync(CurrentUserId);
            if (existingUser is not null)
            {
                return IsAdmin
                    ? RedirectToAction("Index", "Directory")
                    : RedirectToAction("Index", "Dashboard");
            }

            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }

        var vm = new AuthViewModel
        {
            ActiveTab = string.Equals(tab, "signup", StringComparison.OrdinalIgnoreCase) ? "signup" : "login",
            IsAdminLogin = admin && !string.Equals(tab, "signup", StringComparison.OrdinalIgnoreCase),
            HasExistingUsers = await _db.Users.AnyAsync(u => u.Role == UserRole.User)
        };

        return View(vm);
    }

    /// <summary>POST /Auth/Login — Authenticates a Pet Parent and signs them into a session cookie.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginRequest login)
    {
        if (!ModelState.IsValid)
        {
            return View("Index", new AuthViewModel
            {
                ActiveTab = "login",
                Login = login,
                HasExistingUsers = await _db.Users.AnyAsync(u => u.Role == UserRole.User),
                Message = "Please fill in your username, email, and a password of at least 8 characters."
            });
        }

        var result = await _authService.LoginAsync(login);
        if (!result.Succeeded || result.Data is null)
        {
            return View("Index", new AuthViewModel
            {
                ActiveTab = "login",
                Login = login,
                HasExistingUsers = await _db.Users.AnyAsync(u => u.Role == UserRole.User),
                Message = result.ErrorMessage
            });
        }

        await SignInAccountAsync(result.Data);
        SetToast("success", $"Welcome back, {result.Data.OwnerName}!");
        return RedirectToAction("Index", "Dashboard");
    }

    /// <summary>POST /Auth/Signup — Creates a new Pet Parent account with starter pet & supplies.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Signup(SignupRequest signup)
    {
        if (!ModelState.IsValid)
        {
            return View("Index", new AuthViewModel
            {
                ActiveTab = "signup",
                Signup = signup,
                HasExistingUsers = await _db.Users.AnyAsync(u => u.Role == UserRole.User),
                Message = "Please complete all fields (password must be at least 8 characters)."
            });
        }

        var result = await _authService.SignupAsync(signup);
        if (!result.Succeeded || result.Data is null)
        {
            return View("Index", new AuthViewModel
            {
                ActiveTab = "signup",
                Signup = signup,
                HasExistingUsers = await _db.Users.AnyAsync(u => u.Role == UserRole.User),
                Message = result.ErrorMessage
            });
        }

        await SignInAccountAsync(result.Data);
        SetToast("success", $"Account created! Welcome to PetKo'Yan!, {result.Data.OwnerName}.");
        return RedirectToAction("Index", "Dashboard");
    }

    /// <summary>POST /Auth/AdminLogin — Verifies the Admin access code and signs in as Admin.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdminLogin(string adminCode)
    {
        var result = await _authService.LoginAsAdminAsync(adminCode);
        if (!result.Succeeded || result.Data is null)
        {
            return View("Index", new AuthViewModel
            {
                ActiveTab = "login",
                IsAdminLogin = true,
                HasExistingUsers = await _db.Users.AnyAsync(u => u.Role == UserRole.User),
                Message = result.ErrorMessage
            });
        }

        await SignInAccountAsync(result.Data);
        SetToast("info", "Signed in to Admin Map Place Manager.");
        return RedirectToAction("Index", "Directory");
    }

    /// <summary>POST /Auth/ForgotPassword — Shows a helpful password reset message.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(string? email)
    {
        var trimmed = email?.Trim();
        var message = !string.IsNullOrWhiteSpace(trimmed)
            ? $"Password reset instructions were sent to {trimmed}."
            : "Enter your email address first.";

        return View("Index", new AuthViewModel
        {
            ActiveTab = "login",
            Login = new LoginRequest { Email = trimmed ?? string.Empty },
            HasExistingUsers = await _db.Users.AnyAsync(u => u.Role == UserRole.User),
            Message = message
        });
    }

    /// <summary>POST /Auth/Logout — Clears the authentication cookie and returns to the Cover page.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        SetToast("info", "You have logged out of PetKo'Yan!.");
        return RedirectToAction("Index", "Home");
    }
}
