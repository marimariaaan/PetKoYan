using PetKoYan.Models;
using PetKoYan.Models.Dtos;

namespace PetKoYan.Services.Contracts;

public sealed record PlaydateSwipeOutcome(
    bool IsMutualMatch,
    string MatchedPetName,
    string MatchedOwnerUsername,
    string MatchedArea);

public sealed record PlaydateCandidate(
    PetPassport Pet,
    string OwnerUsername,
    int CompatibilityScore,
    List<string> MatchReasons);

public sealed record PlaydateMatchItem(
    PetPassport Pet,
    string OwnerUsername,
    string OwnerName,
    DateTime MatchedAt);

public interface IPlaydateService
{
    Task<List<PlaydateCandidate>> GetDiscoveryCandidatesAsync(
        string userId,
        long activePetId,
        PetEnergyLevel? energyFilter = null,
        PetSize? sizeFilter = null,
        string? areaFilter = null,
        string? breedQuery = null);

    Task<List<PlaydateMatchItem>> GetMatchesAsync(string userId, long activePetId);

    Task<ServiceResult<PlaydateSwipeOutcome>> RecordSwipeAsync(
        string userId,
        long fromPetId,
        long toPetId,
        bool isLike);

    Task<ServiceResult> UpdatePlaydateProfileAsync(
        string userId,
        long petId,
        PetEnergyLevel energyLevel,
        PetSize size,
        string area,
        string playdateBio,
        bool isOpenForPlaydates);

    Task<ServiceResult> ResetPassesAsync(string userId, long fromPetId);
    Task<ServiceResult> UnmatchAsync(string userId, long fromPetId, long otherPetId);
}
