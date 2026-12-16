using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Manages pet-friendly venues around PUP Mabini Campus and user star reviews.
/// Enforces server-side Admin authorization before creating, editing, re-pinning, or deleting places.
/// </summary>
public class PlaceDirectoryService : IPlaceDirectoryService
{
    private readonly PetKoYanDbContext _db;
    private readonly IMediaUploadService _mediaUpload;

    public PlaceDirectoryService(PetKoYanDbContext db, IMediaUploadService mediaUpload)
    {
        _db = db;
        _mediaUpload = mediaUpload;
    }

    public async Task<List<PlaceVenue>> GetAllPlacesAsync(string? search = null)
    {
        var query = _db.Places
            .Include(p => p.Reviews.OrderByDescending(r => r.CreatedAt))
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term) ||
                p.Address.ToLower().Contains(term) ||
                p.Info.ToLower().Contains(term));
        }

        return await query.OrderBy(p => p.Id).ToListAsync();
    }

    public async Task<ServiceResult<PlaceVenue>> SavePlaceAsync(UserAccount actor, PlaceEditorModel model)
    {
        if (actor.Role != UserRole.Admin)
        {
            return ServiceResult<PlaceVenue>.Fail("Only administrators can manage map places.");
        }

        var trimmedName = model.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            return ServiceResult<PlaceVenue>.Fail("Place name is required.");
        }

        if (model.Id.HasValue && model.Id.Value > 0)
        {
            var existing = await _db.Places.FirstOrDefaultAsync(p => p.Id == model.Id.Value);
            if (existing is null)
            {
                return ServiceResult<PlaceVenue>.Fail("Place not found.");
            }

            var oldPhoto = existing.PhotoUrl;
            existing.Type = model.Type;
            existing.Name = trimmedName;
            existing.Info = model.Info?.Trim() ?? string.Empty;
            existing.Address = model.Address?.Trim() ?? string.Empty;

            if (!string.IsNullOrWhiteSpace(model.PhotoUrl) &&
                !string.Equals(oldPhoto, model.PhotoUrl, StringComparison.Ordinal))
            {
                existing.PhotoUrl = model.PhotoUrl;
                await _mediaUpload.DeleteImageIfLocalAsync(oldPhoto);
            }

            if (model.Latitude.HasValue && model.Longitude.HasValue)
            {
                existing.Latitude = model.Latitude;
                existing.Longitude = model.Longitude;
            }

            existing.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return ServiceResult<PlaceVenue>.Ok(existing);
        }

        var created = new PlaceVenue
        {
            Type = model.Type,
            Name = trimmedName,
            Info = model.Info?.Trim() ?? string.Empty,
            Address = model.Address?.Trim() ?? string.Empty,
            PhotoUrl = model.PhotoUrl?.Trim() ?? string.Empty,
            Latitude = model.Latitude,
            Longitude = model.Longitude,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Places.Add(created);
        await _db.SaveChangesAsync();
        return ServiceResult<PlaceVenue>.Ok(created);
    }

    public async Task<ServiceResult> UpdatePinAsync(UserAccount actor, long placeId, double lat, double lng)
    {
        if (actor.Role != UserRole.Admin)
        {
            return ServiceResult.Fail("Only administrators can pin places on the map.");
        }

        var existing = await _db.Places.FirstOrDefaultAsync(p => p.Id == placeId);
        if (existing is null)
        {
            return ServiceResult.Fail("Place not found.");
        }

        existing.Latitude = lat;
        existing.Longitude = lng;
        existing.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> DeletePlaceAsync(UserAccount actor, long placeId)
    {
        if (actor.Role != UserRole.Admin)
        {
            return ServiceResult.Fail("Only administrators can delete places.");
        }

        var existing = await _db.Places.FirstOrDefaultAsync(p => p.Id == placeId);
        if (existing is null)
        {
            return ServiceResult.Fail("Place not found.");
        }

        var oldPhoto = existing.PhotoUrl;
        _db.Places.Remove(existing); // Cascades to PlaceReviews
        await _db.SaveChangesAsync();

        await _mediaUpload.DeleteImageIfLocalAsync(oldPhoto);
        return ServiceResult.Ok();
    }

    public Task<List<PlaceReview>> GetReviewsForPlaceAsync(long placeId)
    {
        return _db.PlaceReviews
            .Where(r => r.PlaceId == placeId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();
    }

    public async Task<ServiceResult<PlaceReview>> AddReviewAsync(
        UserAccount actor,
        long placeId,
        int rating,
        string comment)
    {
        if (actor.Role == UserRole.Admin)
        {
            return ServiceResult<PlaceReview>.Fail("Admin accounts manage places rather than posting reviews.");
        }

        if (rating < 1 || rating > 5)
        {
            return ServiceResult<PlaceReview>.Fail("Please pick a star rating from 1 to 5.");
        }

        var placeExists = await _db.Places.AnyAsync(p => p.Id == placeId);
        if (!placeExists)
        {
            return ServiceResult<PlaceReview>.Fail("Place not found.");
        }

        // One review per user per place: submitting again edits the existing one
        var ownReviews = await _db.PlaceReviews
            .Where(r => r.PlaceId == placeId && r.UserId == actor.Id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        var review = ownReviews.FirstOrDefault();
        if (review is null)
        {
            review = new PlaceReview { PlaceId = placeId, UserId = actor.Id, CreatedAt = DateTime.UtcNow };
            _db.PlaceReviews.Add(review);
        }
        else
        {
            _db.PlaceReviews.RemoveRange(ownReviews.Skip(1)); // clear older duplicates
        }

        review.AuthorUsername = actor.Username;
        review.Rating = rating;
        review.Comment = comment?.Trim() ?? string.Empty;
        await _db.SaveChangesAsync();
        return ServiceResult<PlaceReview>.Ok(review);
    }
}
