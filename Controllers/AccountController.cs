using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Manages the Pet Parent's Account settings (<c>/Account</c>):
/// profile photo upload, owner name / username / email updates, and password changes.
/// </summary>
[Authorize(Roles = nameof(UserRole.User))]
public class AccountController : AppControllerBase
{
    private readonly IAuthService _authService;
    private readonly IMediaUploadService _mediaUpload;

    public AccountController(IAuthService authService, IMediaUploadService mediaUpload)
    {
        _authService = authService;
        _mediaUpload = mediaUpload;
    }

    /// <summary>GET /Account</summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await PopulateAppShellAsync(_authService, "account");
        if (user is null) return RedirectToAction("Index", "Auth");

        var vm = new AccountViewModel
        {
            User = user,
            ProfileForm = new UpdateAccountRequest
            {
                OwnerName = user.OwnerName,
                Username = user.Username,
                Email = user.Email
            },
            PasswordMessage = TempData["PasswordMessage"] as string
        };

        return View(vm);
    }

    /// <summary>POST /Account/UpdateProfile — Saves updated owner info and refreshes auth cookie claims.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(UpdateAccountRequest profileForm)
    {
        if (!ModelState.IsValid)
        {
            SetToast("error", "Please enter a valid owner name, username, and email address.");
            return RedirectToAction(nameof(Index));
        }

        var result = await _authService.UpdateProfileAsync(CurrentUserId, profileForm);
        if (!result.Succeeded || result.Data is null)
        {
            SetToast("error", result.ErrorMessage ?? "Could not update account.");
            return RedirectToAction(nameof(Index));
        }

        // Refresh cookie claims so the new @username and OwnerName appear immediately
        await SignInAccountAsync(result.Data);
        SetToast("success", "Account information updated!");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>POST /Account/UploadPhoto — Uploads a new profile avatar and deletes the previous local file.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadPhoto(IFormFile? photo)
    {
        if (photo is null)
        {
            SetToast("error", "Please select an image file.");
            return RedirectToAction(nameof(Index));
        }

        var user = await _authService.GetByIdAsync(CurrentUserId);
        if (user is null) return RedirectToAction("Index", "Auth");

        var upload = await _mediaUpload.SaveImageAsync(photo);
        if (!upload.Succeeded || string.IsNullOrWhiteSpace(upload.Data))
        {
            SetToast("error", upload.ErrorMessage ?? "Photo upload failed.");
            return RedirectToAction(nameof(Index));
        }

        var oldPhoto = user.PhotoUrl;
        await _authService.UpdatePhotoAsync(CurrentUserId, upload.Data);
        await _mediaUpload.DeleteImageIfLocalAsync(oldPhoto);

        SetToast("success", "Profile photo updated!");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>POST /Account/ChangePassword — Validates current password and stores a new salted hash.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest passwordForm)
    {
        if (!ModelState.IsValid)
        {
            TempData["PasswordMessage"] = "Enter your current password and a new password of at least 8 characters.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _authService.ChangePasswordAsync(CurrentUserId, passwordForm);
        if (!result.Succeeded)
        {
            TempData["PasswordMessage"] = result.ErrorMessage ?? "Could not update password.";
            return RedirectToAction(nameof(Index));
        }

        TempData["PasswordMessage"] = "Your password has been updated.";
        SetToast("success", "Password updated!");
        return RedirectToAction(nameof(Index));
    }
}
