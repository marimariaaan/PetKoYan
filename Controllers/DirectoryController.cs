using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Powers the Interactive Campus Map &amp; Pet-Friendly Places Directory (<c>/Directory</c>).
/// - Pet Parents can search places, view pins on the Leaflet map, and post 1–5 star reviews.
/// - Admins can add/edit/delete places, upload venue photos, auto-geocode addresses, and click-to-pin on the map.
/// </summary>
[Authorize]
public class DirectoryController : AppControllerBase
{
    private readonly IAuthService _authService;
    private readonly IPlaceDirectoryService _directoryService;
    private readonly IGeocodingService _geocodingService;
    private readonly IMediaUploadService _mediaUpload;

    public DirectoryController(
        IAuthService authService,
        IPlaceDirectoryService directoryService,
        IGeocodingService geocodingService,
        IMediaUploadService mediaUpload)
    {
        _authService = authService;
        _directoryService = directoryService;
        _geocodingService = geocodingService;
        _mediaUpload = mediaUpload;
    }

    /// <summary>GET /Directory?search=...&amp;selectedId=...&amp;pinningId=...</summary>
    [HttpGet]
    public async Task<IActionResult> Index(string? search = null, long? selectedId = null, long? pinningId = null)
    {
        var user = await PopulateAppShellAsync(_authService, "directory");
        if (user is null) return RedirectToAction("Index", "Auth");

        var places = await _directoryService.GetAllPlacesAsync(search);
        var vm = new DirectoryViewModel
        {
            Places = places,
            SearchQuery = search ?? string.Empty,
            IsAdmin = IsAdmin,
            SelectedPlaceId = IsAdmin ? null : selectedId,
            PinningPlaceId = IsAdmin ? pinningId : null
        };

        return View(vm);
    }

    /// <summary>POST /Directory/AddReview — Pet Parent submits a 1–5 star rating and comment.</summary>
    [HttpPost]
    [Authorize(Roles = nameof(UserRole.User))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddReview(long placeId, int rating, string? comment)
    {
        var user = await _authService.GetByIdAsync(CurrentUserId);
        if (user is null) return RedirectToAction("Index", "Auth");

        var isEdit = (await _directoryService.GetReviewsForPlaceAsync(placeId)).Any(r => r.UserId == user.Id);
        var result = await _directoryService.AddReviewAsync(user, placeId, rating, comment ?? string.Empty);
        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not post review.");
        }
        else
        {
            SetToast("success", isEdit ? "Your review has been updated." : "Thanks! Your review has been posted.");
        }

        return RedirectToAction(nameof(Index), new { selectedId = placeId });
    }

    /// <summary>POST /Directory/SavePlace — Admin creates or updates a pet-friendly place.</summary>
    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Admin))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePlace(PlaceEditorModel model, IFormFile? photoFile)
    {
        var actor = await _authService.GetByIdAsync(CurrentUserId);
        if (actor is null) return RedirectToAction("Index", "Auth");

        // Validate before uploading so a rejected form leaves no orphaned photo
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(model, new ValidationContext(model), errors, validateAllProperties: true))
        {
            SetToast("error", errors[0].ErrorMessage ?? "Please check the place details.");
            return RedirectToAction(nameof(Index));
        }

        // Handle optional venue photo upload
        if (photoFile is not null && photoFile.Length > 0)
        {
            var upload = await _mediaUpload.SaveImageAsync(photoFile);
            if (!upload.Succeeded || string.IsNullOrWhiteSpace(upload.Data))
            {
                SetToast("error", upload.ErrorMessage ?? "Venue photo upload failed.");
                return RedirectToAction(nameof(Index));
            }
            model.PhotoUrl = upload.Data;
        }

        // If no coordinates were provided yet but an address was typed, try geocoding automatically
        if ((!model.Latitude.HasValue || !model.Longitude.HasValue) && !string.IsNullOrWhiteSpace(model.Address))
        {
            var geo = await _geocodingService.LookupAddressAsync(model.Address);
            if (geo is not null)
            {
                model.Latitude = geo.Lat;
                model.Longitude = geo.Lng;
            }
        }

        var isNew = !model.Id.HasValue || model.Id.Value == 0;
        var result = await _directoryService.SavePlaceAsync(actor, model);
        if (!result.Succeeded || result.Data is null)
        {
            SetToast("error", result.ErrorMessage ?? "Could not save place.");
            return RedirectToAction(nameof(Index));
        }

        // If a brand-new place still has no pin, enter Click-to-Pin mode automatically
        if (isNew && (!result.Data.Latitude.HasValue || !result.Data.Longitude.HasValue))
        {
            SetToast("info", $"Saved \"{result.Data.Name}\"! Click on the map to place its pin.");
            return RedirectToAction(nameof(Index), new { pinningId = result.Data.Id });
        }

        SetToast("success", isNew ? $"Added \"{result.Data.Name}\" to the map!" : $"Updated \"{result.Data.Name}\"!");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// POST /Directory/UpdatePin — JSON endpoint called by <c>directory-map.js</c> when an Admin clicks
    /// on the Leaflet map to pin or re-pin a venue.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Admin))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePin([FromBody] UpdatePinRequest request)
    {
        var actor = await _authService.GetByIdAsync(CurrentUserId);
        if (actor is null) return Unauthorized();

        var result = await _directoryService.UpdatePinAsync(actor, request.PlaceId, request.Lat, request.Lng);
        if (!result.Succeeded)
        {
            return BadRequest(new { error = result.ErrorMessage });
        }

        return Ok(new { succeeded = true, lat = request.Lat, lng = request.Lng });
    }

    /// <summary>POST /Directory/DeletePlace — Admin permanently deletes a venue and its reviews.</summary>
    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Admin))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePlace(long placeId)
    {
        var actor = await _authService.GetByIdAsync(CurrentUserId);
        if (actor is null) return RedirectToAction("Index", "Auth");

        var result = await _directoryService.DeletePlaceAsync(actor, placeId);
        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not delete place.");
        }
        else
        {
            SetToast("info", "Place removed from the directory.");
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// GET /Directory/Geocode?address=... — JSON endpoint called by the Admin Place Editor modal
    /// to auto-locate an address on the map via OpenStreetMap Nominatim.
    /// </summary>
    [HttpGet]
    [Authorize(Roles = nameof(UserRole.Admin))]
    public async Task<IActionResult> Geocode(string address, CancellationToken ct)
    {
        var result = await _geocodingService.LookupAddressAsync(address, ct);
        if (result is null)
        {
            return Json(new { found = false });
        }

        return Json(new
        {
            found = true,
            lat = result.Lat,
            lng = result.Lng,
            displayName = result.DisplayName
        });
    }

    public sealed record UpdatePinRequest(long PlaceId, double Lat, double Lng);
}
