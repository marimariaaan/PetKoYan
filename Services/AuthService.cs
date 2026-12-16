using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Handles all user account operations: Sign Up, Login, Admin Login, Profile Updates,
/// Avatar Photo changes, and Password changes.
/// Passwords are never stored in plain text — we use ASP.NET Core's <see cref="IPasswordHasher{TUser}"/>.
/// </summary>
public class AuthService : IAuthService
{
    private readonly PetKoYanDbContext _db;
    private readonly IPasswordHasher<UserAccount> _passwordHasher;
    private readonly IConfiguration _configuration;

    public AuthService(
        PetKoYanDbContext db,
        IPasswordHasher<UserAccount> passwordHasher,
        IConfiguration configuration)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _configuration = configuration;
    }

    public async Task<ServiceResult<UserAccount>> LoginAsync(LoginRequest request)
    {
        var identifier = request.Username.Trim().ToLowerInvariant();
        var emailInput = request.Email.Trim().ToLowerInvariant();

        // Allow matching by username or email (case-insensitive)
        var user = await _db.Users.FirstOrDefaultAsync(u =>
            u.Role == UserRole.User &&
            (u.Username.ToLower() == identifier ||
             (!string.IsNullOrEmpty(emailInput) && u.Email.ToLower() == emailInput) ||
             u.Email.ToLower() == identifier));

        if (user is null)
        {
            return ServiceResult<UserAccount>.Fail("We couldn't find those account details. Please try again.");
        }

        // Verify the submitted password against the stored cryptographic hash
        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return ServiceResult<UserAccount>.Fail("We couldn't find those account details. Please try again.");
        }

        return ServiceResult<UserAccount>.Ok(user);
    }

    public async Task<ServiceResult<UserAccount>> SignupAsync(SignupRequest request)
    {
        var trimmedOwner = request.OwnerName.Trim();
        var trimmedUsername = request.Username.Trim();
        var trimmedEmail = request.Email.Trim().ToLowerInvariant();

        // Ensure username and email are unique
        var usernameExists = await _db.Users.AnyAsync(u => u.Username.ToLower() == trimmedUsername.ToLower());
        if (usernameExists)
        {
            return ServiceResult<UserAccount>.Fail("That username has already been used. Please choose another.");
        }

        var emailExists = await _db.Users.AnyAsync(u => u.Email.ToLower() == trimmedEmail);
        if (emailExists)
        {
            return ServiceResult<UserAccount>.Fail("That email address has already been used. Please choose another.");
        }

        var newUser = new UserAccount
        {
            Id = $"account-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}-{Guid.NewGuid().ToString("N")[..6]}",
            OwnerName = trimmedOwner,
            Username = trimmedUsername,
            Email = trimmedEmail,
            Role = UserRole.User,
            PhotoUrl = DbInitializer.DefaultPlaceholderPhoto,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        newUser.PasswordHash = _passwordHasher.HashPassword(newUser, request.Password);

        // Give every new pet parent 1 starter Pet Passport (with Anti-Rabies record)
        var starterPet = new PetPassport
        {
            UserId = newUser.Id,
            PetParent = trimmedOwner,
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

        // Give every new pet parent 4 starter Supply Checklist items
        var starterSupplies = new List<SupplyItem>
        {
            new() { UserId = newUser.Id, Name = "Pet food", Status = SupplyStatus.Needed, Color = "coral", SortOrder = 0 },
            new() { UserId = newUser.Id, Name = "Water bowl", Status = SupplyStatus.Needed, Color = "sage", SortOrder = 1 },
            new() { UserId = newUser.Id, Name = "Collar and leash", Status = SupplyStatus.Needed, Color = "teal", SortOrder = 2 },
            new() { UserId = newUser.Id, Name = "Pet shampoo", Status = SupplyStatus.Needed, Color = "yellow", SortOrder = 3 }
        };

        _db.Users.Add(newUser);
        _db.Pets.Add(starterPet);
        _db.SupplyItems.AddRange(starterSupplies);
        await _db.SaveChangesAsync();

        return ServiceResult<UserAccount>.Ok(newUser);
    }

    public async Task<ServiceResult<UserAccount>> LoginAsAdminAsync(string adminCode)
    {
        // Admin secret code is read from appsettings.json ("Admin:AccessCode")
        var expectedCode = _configuration["Admin:AccessCode"] ?? "PetKoYarn";
        if (!string.Equals(adminCode?.Trim(), expectedCode, StringComparison.Ordinal))
        {
            return ServiceResult<UserAccount>.Fail("That admin code is not valid. Please check it and try again.");
        }

        var admin = await _db.Users.FirstOrDefaultAsync(u => u.Id == DbInitializer.AdminAccountId);
        if (admin is null)
        {
            return ServiceResult<UserAccount>.Fail("Admin account is not initialized.");
        }

        return ServiceResult<UserAccount>.Ok(admin);
    }

    public async Task<ServiceResult<UserAccount>> UpdateProfileAsync(string userId, UpdateAccountRequest request)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
        {
            return ServiceResult<UserAccount>.Fail("Account not found.");
        }

        var trimmedOwner = request.OwnerName.Trim();
        var trimmedUsername = request.Username.Trim();
        var trimmedEmail = request.Email.Trim().ToLowerInvariant();

        var usernameTaken = await _db.Users.AnyAsync(u => u.Id != userId && u.Username.ToLower() == trimmedUsername.ToLower());
        if (usernameTaken)
        {
            return ServiceResult<UserAccount>.Fail("That username is already taken by another account.");
        }

        var emailTaken = await _db.Users.AnyAsync(u => u.Id != userId && u.Email.ToLower() == trimmedEmail);
        if (emailTaken)
        {
            return ServiceResult<UserAccount>.Fail("That email address is already in use.");
        }

        user.OwnerName = trimmedOwner;
        user.Username = trimmedUsername;
        user.Email = trimmedEmail;
        user.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return ServiceResult<UserAccount>.Ok(user);
    }

    public async Task<ServiceResult> UpdatePhotoAsync(string userId, string photoUrl)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return ServiceResult.Fail("Account not found.");

        user.PhotoUrl = photoUrl;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> ChangePasswordAsync(string userId, ChangePasswordRequest request)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return ServiceResult.Fail("Account not found.");

        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword);
        if (verification == PasswordVerificationResult.Failed)
        {
            return ServiceResult.Fail("Your current password does not match.");
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, request.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return ServiceResult.Ok();
    }

    public Task<UserAccount?> GetByIdAsync(string userId)
    {
        return _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
    }
}
