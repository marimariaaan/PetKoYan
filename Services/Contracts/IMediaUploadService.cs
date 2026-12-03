using Microsoft.AspNetCore.Components.Forms;
using PetKoYan.Models.Dtos;

namespace PetKoYan.Services.Contracts;

public interface IMediaUploadService
{
    Task<ServiceResult<string>> SaveImageAsync(
        IBrowserFile file,
        string folder = "uploads",
        long maxBytes = 5 * 1024 * 1024);

    Task DeleteImageIfLocalAsync(string? imageUrl);
}
