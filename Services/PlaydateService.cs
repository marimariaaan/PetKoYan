using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Powers the localized swipe-based Playdate Matcher: computes compatibility scores
/// by energy level, size, species/breed, and neighborhood area, records swipes, and detects mutual matches.
/// </summary>
public class PlaydateService : IPlaydateService
{
    private readonly PetKoYanDbContext _db;

    public PlaydateService(PetKoYanDbContext db)
    {
        _db = db;
    }

    public async Task<List<PlaydateCandidate>> GetDiscoveryCandidatesAsync(
        string userId,
        long activePetId,
        PetEnergyLevel? energyFilter = null,
        PetSize? sizeFilter = null,
        string? areaFilter = null,
        string? breedQuery = null)
    {
        var activePet = await _db.Pets
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == activePetId && p.UserId == userId);

        if (activePet is null) return new List<PlaydateCandidate>();

        var swipedIds = await _db.PlaydateSwipes
            .Where(s => s.FromPetId == activePetId)
            .Select(s => s.ToPetId)
            .ToListAsync();

        var query = _db.Pets
            .Include(p => p.User)
            .Where(p => p.UserId != userId &&
                        p.IsOpenForPlaydates &&
                        !swipedIds.Contains(p.Id));

        if (energyFilter.HasValue)
            query = query.Where(p => p.EnergyLevel == energyFilter.Value);

        if (sizeFilter.HasValue)
            query = query.Where(p => p.Size == sizeFilter.Value);

        var candidates = await query.ToListAsync();

        if (!string.IsNullOrWhiteSpace(areaFilter) && !areaFilter.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var areaTerm = areaFilter.Trim();
            candidates = candidates
                .Where(p => p.Area.Contains(areaTerm, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(breedQuery))
        {
            var term = breedQuery.Trim();
            candidates = candidates
                .Where(p =>
                    p.Breed.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.AnimalType.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var scored = new List<PlaydateCandidate>();
        foreach (var pet in candidates)
        {
            var score = 50;
            var reasons = new List<string>();

            if (pet.EnergyLevel == activePet.EnergyLevel)
            {
                score += 20;
                reasons.Add($"Same {pet.EnergyLevel} energy");
            }

            if (pet.Size == activePet.Size)
            {
                score += 15;
                reasons.Add($"Same {pet.Size} size");
            }

            if (!string.IsNullOrWhiteSpace(pet.Area) &&
                !string.IsNullOrWhiteSpace(activePet.Area) &&
                pet.Area.Equals(activePet.Area, StringComparison.OrdinalIgnoreCase))
            {
                score += 10;
                reasons.Add($"Nearby in {pet.Area}");
            }

            if (!string.IsNullOrWhiteSpace(pet.Breed) &&
                !string.IsNullOrWhiteSpace(activePet.Breed) &&
                pet.Breed.Equals(activePet.Breed, StringComparison.OrdinalIgnoreCase))
            {
                score += 5;
                reasons.Add($"Fellow {pet.Breed}");
            }
            else if (!string.IsNullOrWhiteSpace(pet.AnimalType) &&
                     !string.IsNullOrWhiteSpace(activePet.AnimalType) &&
                     pet.AnimalType.Equals(activePet.AnimalType, StringComparison.OrdinalIgnoreCase))
            {
                reasons.Add($"Fellow {pet.AnimalType}");
            }

            if (reasons.Count == 0)
            {
                reasons.Add($"{pet.EnergyLevel} · {pet.Size}");
            }

            scored.Add(new PlaydateCandidate(
                pet,
                pet.User?.Username ?? "furparent",
                Math.Min(100, score),
                reasons));
        }

        return scored
            .OrderByDescending(c => c.CompatibilityScore)
            .ThenBy(c => c.Pet.Id)
            .ToList();
    }

    public async Task<List<PlaydateMatchItem>> GetMatchesAsync(string userId, long activePetId)
    {
        var ownsPet = await _db.Pets.AnyAsync(p => p.Id == activePetId && p.UserId == userId);
        if (!ownsPet) return new List<PlaydateMatchItem>();

        var myLikes = await _db.PlaydateSwipes
            .Where(s => s.FromPetId == activePetId && s.IsLike)
            .ToListAsync();

        if (myLikes.Count == 0) return new List<PlaydateMatchItem>();

        var likedPetIds = myLikes.Select(s => s.ToPetId).ToHashSet();

        var reciprocalLikes = await _db.PlaydateSwipes
            .Include(s => s.FromPet)
                .ThenInclude(p => p!.User)
            .Where(s => s.ToPetId == activePetId && s.IsLike && likedPetIds.Contains(s.FromPetId))
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();

        var result = new List<PlaydateMatchItem>();
        foreach (var rec in reciprocalLikes)
        {
            if (rec.FromPet is null) continue;
            result.Add(new PlaydateMatchItem(
                rec.FromPet,
                rec.FromPet.User?.Username ?? "furparent",
                rec.FromPet.User?.OwnerName ?? rec.FromPet.PetParent,
                rec.CreatedAt));
        }

        return result;
    }

    public async Task<ServiceResult<PlaydateSwipeOutcome>> RecordSwipeAsync(
        string userId,
        long fromPetId,
        long toPetId,
        bool isLike)
    {
        if (fromPetId == toPetId)
            return ServiceResult<PlaydateSwipeOutcome>.Fail("You cannot swipe on your own pet.");

        var myPet = await _db.Pets.FirstOrDefaultAsync(p => p.Id == fromPetId && p.UserId == userId);
        if (myPet is null)
            return ServiceResult<PlaydateSwipeOutcome>.Fail("Active pet not found.");

        var targetPet = await _db.Pets
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == toPetId && p.UserId != userId);
        if (targetPet is null)
            return ServiceResult<PlaydateSwipeOutcome>.Fail("Target pet not found.");

        var existing = await _db.PlaydateSwipes
            .FirstOrDefaultAsync(s => s.FromPetId == fromPetId && s.ToPetId == toPetId);

        if (existing is null)
        {
            _db.PlaydateSwipes.Add(new PlaydateSwipe
            {
                FromPetId = fromPetId,
                ToPetId = toPetId,
                IsLike = isLike,
                CreatedAt = DateTime.UtcNow
            });
        }
        else
        {
            existing.IsLike = isLike;
            existing.CreatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();

        var isMutual = false;
        if (isLike)
        {
            var reciprocal = await _db.PlaydateSwipes
                .FirstOrDefaultAsync(s => s.FromPetId == toPetId && s.ToPetId == fromPetId && s.IsLike);

            // Friendly starter community pets auto-match back so furparents can test & demo mutual matches right away
            if (reciprocal is null && targetPet.UserId.StartsWith("community-", StringComparison.OrdinalIgnoreCase))
            {
                _db.PlaydateSwipes.Add(new PlaydateSwipe
                {
                    FromPetId = toPetId,
                    ToPetId = fromPetId,
                    IsLike = true,
                    CreatedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync();
                isMutual = true;
            }
            else if (reciprocal is not null)
            {
                isMutual = true;
            }
        }

        return ServiceResult<PlaydateSwipeOutcome>.Ok(new PlaydateSwipeOutcome(
            isMutual,
            string.IsNullOrWhiteSpace(targetPet.Name) ? "New Buddy" : targetPet.Name,
            targetPet.User?.Username ?? "furparent",
            targetPet.Area));
    }

    public async Task<ServiceResult> UpdatePlaydateProfileAsync(
        string userId,
        long petId,
        PetEnergyLevel energyLevel,
        PetSize size,
        string area,
        string playdateBio,
        bool isOpenForPlaydates)
    {
        var pet = await _db.Pets.FirstOrDefaultAsync(p => p.Id == petId && p.UserId == userId);
        if (pet is null)
            return ServiceResult.Fail("Pet passport not found.");

        pet.EnergyLevel = energyLevel;
        pet.Size = size;
        pet.Area = string.IsNullOrWhiteSpace(area) ? "Metro Manila" : area.Trim();
        pet.PlaydateBio = playdateBio?.Trim() ?? string.Empty;
        pet.IsOpenForPlaydates = isOpenForPlaydates;

        await _db.SaveChangesAsync();
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> ResetPassesAsync(string userId, long fromPetId)
    {
        var ownsPet = await _db.Pets.AnyAsync(p => p.Id == fromPetId && p.UserId == userId);
        if (!ownsPet) return ServiceResult.Fail("Pet passport not found.");

        var passes = await _db.PlaydateSwipes
            .Where(s => s.FromPetId == fromPetId && !s.IsLike)
            .ToListAsync();

        if (passes.Count > 0)
        {
            _db.PlaydateSwipes.RemoveRange(passes);
            await _db.SaveChangesAsync();
        }

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> UnmatchAsync(string userId, long fromPetId, long otherPetId)
    {
        var ownsPet = await _db.Pets.AnyAsync(p => p.Id == fromPetId && p.UserId == userId);
        if (!ownsPet) return ServiceResult.Fail("Pet passport not found.");

        var swipes = await _db.PlaydateSwipes
            .Where(s => (s.FromPetId == fromPetId && s.ToPetId == otherPetId) ||
                        (s.FromPetId == otherPetId && s.ToPetId == fromPetId))
            .ToListAsync();

        if (swipes.Count > 0)
        {
            _db.PlaydateSwipes.RemoveRange(swipes);
            await _db.SaveChangesAsync();
        }

        return ServiceResult.Ok();
    }
}
