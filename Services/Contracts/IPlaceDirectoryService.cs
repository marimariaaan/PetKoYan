using PetKoYan.Models;
using PetKoYan.Models.Dtos;

namespace PetKoYan.Services.Contracts;

public interface IPlaceDirectoryService
{
    Task<List<PlaceVenue>> GetAllPlacesAsync(string? search = null);
    Task<ServiceResult<PlaceVenue>> SavePlaceAsync(UserAccount actor, PlaceEditorModel model);
    Task<ServiceResult> UpdatePinAsync(UserAccount actor, long placeId, double lat, double lng);
    Task<ServiceResult> DeletePlaceAsync(UserAccount actor, long placeId);
    Task<List<PlaceReview>> GetReviewsForPlaceAsync(long placeId);
    Task<ServiceResult<PlaceReview>> AddReviewAsync(UserAccount actor, long placeId, int rating, string comment);
}
