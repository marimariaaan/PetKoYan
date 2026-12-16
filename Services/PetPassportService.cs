using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Manages multi-pet passports and vaccination/health records in SQLite.
/// Every mutation verifies that the pet belongs to the currently signed-in user.
/// </summary>
public class PetPassportService : IPetPassportService
{
    private readonly PetKoYanDbContext _db;
    private readonly IMediaUploadService _mediaUpload;

    public PetPassportService(PetKoYanDbContext db, IMediaUploadService mediaUpload)
    {
        _db = db;
        _mediaUpload = mediaUpload;
    }

    public async Task<List<PetPassport>> GetPetsForUserAsync(string userId)
    {
        var pets = await _db.Pets
            .Where(p => p.UserId == userId)
            .Include(p => p.HealthRecords.OrderBy(r => r.Id))
            .OrderBy(p => p.Id)
            .ToListAsync();

        // Ensure every pet parent always has at least 1 pet passport card
        if (pets.Count == 0)
        {
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            var starter = await CreatePetAsync(userId, user?.OwnerName ?? string.Empty);
            pets.Add(starter);
        }

        return pets;
    }

    public async Task<PetPassport> CreatePetAsync(string userId, string defaultParentName)
    {
        var pet = new PetPassport
        {
            UserId = userId,
            PetParent = defaultParentName,
            PhotoUrl = DbInitializer.DefaultPlaceholderPhoto,
            CreatedAt = DateTime.UtcNow,
            HealthRecords = new List<HealthRecord>
            {
                new()
                {
                    Name = "Anti-Rabies",
                    Status = HealthRecordStatus.Completed
                }
            }
        };

        _db.Pets.Add(pet);
        await _db.SaveChangesAsync();
        return pet;
    }

    public async Task<ServiceResult<PetPassport>> UpdatePetAsync(string userId, PetPassport updatedPet)
    {
        var existing = await _db.Pets.FirstOrDefaultAsync(p => p.Id == updatedPet.Id && p.UserId == userId);
        if (existing is null)
        {
            return ServiceResult<PetPassport>.Fail("Pet passport not found.");
        }

        existing.Name = updatedPet.Name?.Trim() ?? string.Empty;
        existing.AnimalType = updatedPet.AnimalType?.Trim() ?? string.Empty;
        existing.Breed = updatedPet.Breed?.Trim() ?? string.Empty;
        existing.Birthday = updatedPet.Birthday?.Trim() ?? string.Empty;
        existing.PetParent = updatedPet.PetParent?.Trim() ?? string.Empty;
        existing.CurrentWeight = updatedPet.CurrentWeight?.Trim() ?? string.Empty;
        existing.Allergies = updatedPet.Allergies?.Trim() ?? string.Empty;
        existing.Notes = updatedPet.Notes?.Trim() ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(updatedPet.PhotoUrl))
        {
            existing.PhotoUrl = updatedPet.PhotoUrl;
        }

        await _db.SaveChangesAsync();
        return ServiceResult<PetPassport>.Ok(existing);
    }

    public async Task<ServiceResult> DeletePetAsync(string userId, long petId)
    {
        var userPets = await _db.Pets
            .Include(p => p.HealthRecords)
            .Where(p => p.UserId == userId)
            .ToListAsync();
        if (userPets.Count <= 1)
        {
            return ServiceResult.Fail("You must keep at least one pet passport.");
        }

        var target = userPets.FirstOrDefault(p => p.Id == petId);
        if (target is null)
        {
            return ServiceResult.Fail("Pet passport not found.");
        }

        var oldPhoto = target.PhotoUrl;
        var stickerPhotos = target.HealthRecords
            .Select(r => r.StickerPhotoUrl)
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .ToList();

        _db.Pets.Remove(target); // EF Core cascade-deletes this pet's HealthRecords
        await _db.SaveChangesAsync();

        await _mediaUpload.DeleteImageIfLocalAsync(oldPhoto);
        foreach (var stickerUrl in stickerPhotos)
        {
            await _mediaUpload.DeleteImageIfLocalAsync(stickerUrl);
        }
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult<HealthRecord>> AddHealthRecordAsync(string userId, long petId, HealthRecord record)
    {
        var ownsPet = await _db.Pets.AnyAsync(p => p.Id == petId && p.UserId == userId);
        if (!ownsPet)
        {
            return ServiceResult<HealthRecord>.Fail("Pet passport not found.");
        }

        var entry = new HealthRecord
        {
            PetId = petId,
            Name = string.IsNullOrWhiteSpace(record.Name) ? "New health record" : record.Name.Trim(),
            AppointmentDate = record.AppointmentDate,
            Provider = record.Provider?.Trim() ?? string.Empty,
            VeterinarianName = record.VeterinarianName?.Trim() ?? string.Empty,
            Status = record.Status,
            Notes = record.Notes?.Trim() ?? string.Empty,
            StickerPhotoUrl = record.StickerPhotoUrl?.Trim() ?? string.Empty
        };

        _db.HealthRecords.Add(entry);
        await _db.SaveChangesAsync();
        return ServiceResult<HealthRecord>.Ok(entry);
    }

    public async Task<ServiceResult<HealthRecord>> UpdateHealthRecordAsync(string userId, HealthRecord record)
    {
        var existing = await _db.HealthRecords
            .Include(r => r.Pet)
            .FirstOrDefaultAsync(r => r.Id == record.Id && r.Pet != null && r.Pet.UserId == userId);

        if (existing is null)
        {
            return ServiceResult<HealthRecord>.Fail("Health record not found.");
        }

        existing.Name = string.IsNullOrWhiteSpace(record.Name) ? "Untitled record" : record.Name.Trim();
        existing.AppointmentDate = record.AppointmentDate;
        existing.Provider = record.Provider?.Trim() ?? string.Empty;
        existing.VeterinarianName = record.VeterinarianName?.Trim() ?? string.Empty;
        existing.Status = record.Status;
        existing.Notes = record.Notes?.Trim() ?? string.Empty;

        await _db.SaveChangesAsync();
        return ServiceResult<HealthRecord>.Ok(existing);
    }

    public async Task<ServiceResult<string>> UpdateHealthRecordStickerAsync(string userId, long recordId, string stickerPhotoUrl)
    {
        var existing = await _db.HealthRecords
            .Include(r => r.Pet)
            .FirstOrDefaultAsync(r => r.Id == recordId && r.Pet != null && r.Pet.UserId == userId);

        if (existing is null)
        {
            return ServiceResult<string>.Fail("Health record not found.");
        }

        var previousUrl = existing.StickerPhotoUrl;
        existing.StickerPhotoUrl = stickerPhotoUrl?.Trim() ?? string.Empty;
        await _db.SaveChangesAsync();
        return ServiceResult<string>.Ok(previousUrl);
    }

    public async Task<HealthRecord?> GetHealthRecordForUserAsync(string userId, long recordId)
    {
        return await _db.HealthRecords
            .Include(r => r.Pet)
            .FirstOrDefaultAsync(r => r.Id == recordId && r.Pet != null && r.Pet.UserId == userId);
    }

    public async Task<ServiceResult> DeleteHealthRecordAsync(string userId, long recordId)
    {
        var existing = await _db.HealthRecords
            .Include(r => r.Pet)
            .FirstOrDefaultAsync(r => r.Id == recordId && r.Pet != null && r.Pet.UserId == userId);

        if (existing is null)
        {
            return ServiceResult.Fail("Health record not found.");
        }

        var oldSticker = existing.StickerPhotoUrl;
        _db.HealthRecords.Remove(existing);
        await _db.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(oldSticker))
        {
            await _mediaUpload.DeleteImageIfLocalAsync(oldSticker);
        }

        return ServiceResult.Ok();
    }

    public async Task<List<HealthRecord>> GetUpcomingAppointmentsAsync(string userId, int year, int month)
    {
        return await _db.HealthRecords
            .Include(r => r.Pet)
            .Where(r =>
                r.Pet != null &&
                r.Pet.UserId == userId &&
                r.Status == HealthRecordStatus.Upcoming &&
                r.AppointmentDate.HasValue &&
                r.AppointmentDate.Value.Year == year &&
                r.AppointmentDate.Value.Month == month)
            .OrderBy(r => r.AppointmentDate)
            .ToListAsync();
    }
}
