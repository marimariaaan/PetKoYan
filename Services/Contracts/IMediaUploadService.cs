using Microsoft.AspNetCore.Http;
using PetKoYan.Models.Dtos;

namespace PetKoYan.Services.Contracts;

/// <summary>
/// Contract for validating, saving, and deleting uploaded image files (pet photos, owner avatars, venue photos).
/// In ASP.NET Core MVC, uploaded files from HTML multipart forms arrive as <see cref="IFormFile"/>.
/// </summary>
public interface IMediaUploadService
{
    /// <summary>
    /// Validates an uploaded image and writes it under <c>wwwroot/{folder}/</c>.
    /// Returns the public URL path (e.g., <c>/uploads/abc123.jpg</c>) on success.
    /// </summary>
    Task<ServiceResult<string>> SaveImageAsync(
        IFormFile file,
        string folder = "uploads",
        long maxBytes = 5 * 1024 * 1024);

    /// <summary>
    /// Deletes a previously uploaded file from <c>wwwroot/uploads/</c> if it is a local upload.
    /// Built-in placeholder assets under <c>/assets/</c> are never deleted.
    /// </summary>
    Task DeleteImageIfLocalAsync(string? imageUrl);
}
