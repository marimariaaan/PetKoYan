using PetKoYan.Models;
using PetKoYan.Models.Dtos;

namespace PetKoYan.Services.Contracts;

public interface IPetPassportService
{
    Task<List<PetPassport>> GetPetsForUserAsync(string userId);
    Task<PetPassport> CreatePetAsync(string userId, string defaultParentName);
    Task<ServiceResult<PetPassport>> UpdatePetAsync(string userId, PetPassport updatedPet);
    Task<ServiceResult> DeletePetAsync(string userId, long petId);
    Task<ServiceResult<HealthRecord>> AddHealthRecordAsync(string userId, long petId, HealthRecord record);
    Task<ServiceResult<HealthRecord>> UpdateHealthRecordAsync(string userId, HealthRecord record);
    Task<ServiceResult<string>> UpdateHealthRecordStickerAsync(string userId, long recordId, string stickerPhotoUrl);
    Task<HealthRecord?> GetHealthRecordForUserAsync(string userId, long recordId);
    Task<ServiceResult> DeleteHealthRecordAsync(string userId, long recordId);
    Task<List<HealthRecord>> GetUpcomingAppointmentsAsync(string userId, int year, int month);
}
