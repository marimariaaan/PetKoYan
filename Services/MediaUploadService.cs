using Microsoft.AspNetCore.Http;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Safely validates and stores uploaded images under <c>wwwroot/uploads/</c>,
/// and cleans up old local images when replaced or deleted.
///
/// Security layers enforced before saving any upload:
///   1. Non-empty file and maximum byte size check (default 5 MB).
///   2. Declared MIME type and filename extension allowlist.
///   3. Binary magic-byte header inspection (JPEG, PNG, GIF, WebP) so disguised
///      non-image files (e.g., an HTML or EXE file renamed to .jpg) are rejected.
///   4. Random GUID filename to prevent collisions and path traversal attacks.
/// </summary>
public class MediaUploadService : IMediaUploadService
{
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp",
        "image/gif"
    };

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif"
    };

    private readonly IWebHostEnvironment _env;

    public MediaUploadService(IWebHostEnvironment env)
    {
        _env = env;
    }

    public async Task<ServiceResult<string>> SaveImageAsync(
        IFormFile file,
        string folder = "uploads",
        long maxBytes = 5 * 1024 * 1024)
    {
        // 1. Validate file presence and max file size
        if (file is null || file.Length == 0)
        {
            return ServiceResult<string>.Fail("Please choose a valid image file.");
        }

        if (file.Length > maxBytes)
        {
            var maxMb = maxBytes / (1024 * 1024);
            return ServiceResult<string>.Fail($"Image is too large. Maximum allowed size is {maxMb} MB.");
        }

        // 2. Validate declared extension and MIME type
        var ext = Path.GetExtension(file.FileName);
        var hasValidExt = !string.IsNullOrWhiteSpace(ext) && AllowedExtensions.Contains(ext);
        var hasValidMime = !string.IsNullOrWhiteSpace(file.ContentType) && AllowedMimeTypes.Contains(file.ContentType);

        if (!hasValidExt && !hasValidMime)
        {
            return ServiceResult<string>.Fail("Only JPG, PNG, WebP, and GIF images are supported.");
        }

        // 3. Read the first 12 bytes to inspect the true binary signature ("magic bytes")
        await using var inputStream = file.OpenReadStream();
        var header = new byte[12];
        int bytesRead = 0;
        while (bytesRead < header.Length)
        {
            var chunk = await inputStream.ReadAsync(header.AsMemory(bytesRead, header.Length - bytesRead));
            if (chunk == 0) break;
            bytesRead += chunk;
        }

        var detectedExt = DetectImageExtensionFromMagicBytes(header, bytesRead);
        if (detectedExt is null)
        {
            return ServiceResult<string>.Fail("The uploaded file is not a valid JPG, PNG, WebP, or GIF image.");
        }

        // 4. Write the verified image to wwwroot/{folder}/{Guid}{ext}
        var webRoot = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
        var targetDir = Path.Combine(webRoot, folder);
        Directory.CreateDirectory(targetDir);

        var fileName = $"{Guid.NewGuid()}{detectedExt}";
        var fullPath = Path.Combine(targetDir, fileName);

        await using var outputStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await outputStream.WriteAsync(header.AsMemory(0, bytesRead));
        await inputStream.CopyToAsync(outputStream);

        return ServiceResult<string>.Ok($"/{folder.Trim('/')}/{fileName}");
    }

    public Task DeleteImageIfLocalAsync(string? imageUrl)
    {
        // Never delete built-in assets (e.g. /assets/upload-placeholder.png) or external URLs
        if (string.IsNullOrWhiteSpace(imageUrl) || !imageUrl.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        var webRoot = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
        var fileName = Path.GetFileName(imageUrl);
        if (string.IsNullOrWhiteSpace(fileName)) return Task.CompletedTask;

        var fullPath = Path.Combine(webRoot, "uploads", fileName);
        if (File.Exists(fullPath))
        {
            try { File.Delete(fullPath); }
            catch { /* Ignore file lock errors during cleanup */ }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Inspects the leading bytes of an uploaded stream to confirm its real image format.
    /// Returns the canonical file extension if recognized, or <c>null</c> if invalid.
    /// </summary>
    private static string? DetectImageExtensionFromMagicBytes(byte[] header, int length)
    {
        // JPEG: FF D8 FF
        if (length >= 3 &&
            header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return ".jpg";
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (length >= 8 &&
            header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
            header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
        {
            return ".png";
        }

        // GIF: "GIF87a" or "GIF89a"
        if (length >= 6 &&
            header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38 &&
            (header[4] == 0x37 || header[4] == 0x39) && header[5] == 0x61)
        {
            return ".gif";
        }

        // WebP: "RIFF" + 4-byte file size + "WEBP"
        if (length >= 12 &&
            header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
            header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
        {
            return ".webp";
        }

        return null;
    }
}
