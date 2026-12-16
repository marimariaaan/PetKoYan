using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using PetKoYan.Models;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Shared base class for PetKo'Yan! MVC Controllers.
/// Centralizes reading the signed-in user's ID/role from Cookie Authentication claims,
/// issuing login cookies, populating the authenticated shell header, and storing toast alerts.
/// </summary>
public abstract class AppControllerBase : Controller
{
    /// <summary>The authenticated user's database ID stored inside the auth cookie.</summary>
    protected string CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    /// <summary>True when the current session is the Admin account.</summary>
    protected bool IsAdmin => User.IsInRole(nameof(UserRole.Admin));

    /// <summary>
    /// Writes an encrypted ASP.NET Core authentication cookie for the given account.
    /// </summary>
    protected async Task SignInAccountAsync(UserAccount account)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, account.Id),
            new(ClaimTypes.Name, account.Username),
            new(ClaimTypes.GivenName, account.OwnerName),
            new(ClaimTypes.Email, account.Email),
            new(ClaimTypes.Role, account.Role.ToString())
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true });
    }

    /// <summary>
    /// Loads the current user from SQLite into <c>ViewBag.ShellUser</c> so <c>_AppShellLayout.cshtml</c>
    /// can render the topbar profile badge (avatar + @username) and highlight the active nav link.
    /// </summary>
    protected async Task<UserAccount?> PopulateAppShellAsync(IAuthService authService, string activeNav)
    {
        ViewBag.ActiveNav = activeNav;
        ViewBag.IsAdmin = IsAdmin;

        if (string.IsNullOrEmpty(CurrentUserId)) return null;

        var account = await authService.GetByIdAsync(CurrentUserId);
        ViewBag.ShellUser = account;

        if (!IsAdmin && account is not null)
        {
            var petService = HttpContext.RequestServices.GetService<IPetPassportService>();
            if (petService is not null)
            {
                var pets = await petService.GetPetsForUserAsync(CurrentUserId);
                var today = DateOnly.FromDateTime(DateTime.Today);
                var cutoff = today.AddDays(7);
                var alerts = new List<VaccinationNotificationViewModel>();

                for (var idx = 0; idx < pets.Count; idx++)
                {
                    var pet = pets[idx];
                    var petName = string.IsNullOrWhiteSpace(pet.Name) ? $"Pet #{idx + 1}" : pet.Name;
                    foreach (var rec in pet.HealthRecords)
                    {
                        if (rec.Status == HealthRecordStatus.Completed || !rec.AppointmentDate.HasValue)
                            continue;

                        var apptDate = rec.AppointmentDate.Value;
                        if (apptDate > cutoff)
                            continue;

                        var daysUntil = apptDate.DayNumber - today.DayNumber;
                        alerts.Add(new VaccinationNotificationViewModel
                        {
                            RecordId = rec.Id,
                            PetIndex = idx,
                            PetName = petName,
                            RecordName = rec.Name,
                            AppointmentDate = apptDate,
                            Provider = rec.Provider,
                            IsOverdue = daysUntil < 0,
                            DaysUntilDue = daysUntil
                        });
                    }
                }

                ViewBag.VaccinationAlerts = alerts
                    .OrderBy(a => a.AppointmentDate)
                    .ToList();
            }
        }

        return account;
    }

    /// <summary>
    /// Queues a one-time notification banner in MVC <see cref="Controller.TempData"/>
    /// that survives a redirect (Post-Redirect-Get pattern).
    /// </summary>
    protected void SetToast(string type, string message)
    {
        TempData["ToastType"] = type;       // "success", "error", or "info"
        TempData["ToastMessage"] = message;
    }
}
