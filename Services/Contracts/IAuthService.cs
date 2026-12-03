using PetKoYan.Models;
using PetKoYan.Models.Dtos;

namespace PetKoYan.Services.Contracts;

public interface IAuthService
{
    Task<ServiceResult<UserAccount>> LoginAsync(LoginRequest request);
    Task<ServiceResult<UserAccount>> SignupAsync(SignupRequest request);
    Task<ServiceResult<UserAccount>> LoginAsAdminAsync(string adminCode);
    Task<ServiceResult<UserAccount>> UpdateProfileAsync(string userId, UpdateAccountRequest request);
    Task<ServiceResult> UpdatePhotoAsync(string userId, string photoUrl);
    Task<ServiceResult> ChangePasswordAsync(string userId, ChangePasswordRequest request);
    Task<UserAccount?> GetByIdAsync(string userId);
}
