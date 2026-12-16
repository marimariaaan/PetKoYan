using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetKoYan.Models;

namespace PetKoYan.Data;

/// <summary>
/// Initializes the SQLite database on application startup.
/// Creates the schema if it does not exist yet, ensures the local Admin account exists,
/// and performs a one-time import of legacy accounts, pets, supplies, places, and reviews
/// from <c>data.json</c> so no existing prototype data is lost.
/// </summary>
public static class DbInitializer
{
    public const string AdminAccountId = "petkoyan-local-admin";
    public const string DefaultPlaceholderPhoto = "/assets/upload-placeholder.png";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static async Task InitializeAsync(IServiceProvider serviceProvider, string contentRootPath)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PetKoYanDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<UserAccount>>();

        // Creates petkoyan.db and all tables defined in PetKoYanDbContext if missing.
        await db.Database.EnsureCreatedAsync();

        // Ensure newer columns exist on already-created SQLite databases (idempotent).
        await EnsureHealthRecordColumnsAsync(db);

        // Ensure the single Admin identity always exists in the Users table.
        await EnsureAdminAccountAsync(db, passwordHasher);

        // One-time import from data.json when the database has no regular users or places yet.
        var hasRegularUsers = await db.Users.AnyAsync(u => u.Role == UserRole.User);
        var hasPlaces = await db.Places.AnyAsync();

        if (!hasRegularUsers && !hasPlaces)
        {
            var dataJsonPath = Path.Combine(contentRootPath, "data.json");
            if (File.Exists(dataJsonPath))
            {
                await ImportLegacyJsonAsync(db, passwordHasher, dataJsonPath);
            }
        }

        // If no places were imported (e.g., fresh install without data.json), seed default campus places.
        if (!await db.Places.AnyAsync())
        {
            db.Places.AddRange(CreateDefaultPlaces());
            await db.SaveChangesAsync();
        }
    }

    private static async Task EnsureHealthRecordColumnsAsync(PetKoYanDbContext db)
    {
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync();
        try
        {
            var existingColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var checkCmd = conn.CreateCommand())
            {
                checkCmd.CommandText = "PRAGMA table_info(HealthRecords);";
                using var reader = await checkCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var colName = reader["name"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(colName))
                    {
                        existingColumns.Add(colName);
                    }
                }
            }

            if (!existingColumns.Contains("StickerPhotoUrl"))
            {
                using var alterCmd = conn.CreateCommand();
                alterCmd.CommandText = "ALTER TABLE HealthRecords ADD COLUMN StickerPhotoUrl TEXT NOT NULL DEFAULT '';";
                await alterCmd.ExecuteNonQueryAsync();
            }

            if (!existingColumns.Contains("VeterinarianName"))
            {
                using var alterCmd = conn.CreateCommand();
                alterCmd.CommandText = "ALTER TABLE HealthRecords ADD COLUMN VeterinarianName TEXT NOT NULL DEFAULT '';";
                await alterCmd.ExecuteNonQueryAsync();
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
    }

    private static async Task EnsureAdminAccountAsync(
        PetKoYanDbContext db,
        IPasswordHasher<UserAccount> passwordHasher)
    {
        var adminExists = await db.Users.AnyAsync(u => u.Id == AdminAccountId);
        if (adminExists) return;

        var admin = new UserAccount
        {
            Id = AdminAccountId,
            OwnerName = "PetKo 'Yan! Admin",
            Username = "admin",
            Email = "admin@petkoyan.local",
            Role = UserRole.Admin,
            PhotoUrl = DefaultPlaceholderPhoto,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        admin.PasswordHash = passwordHasher.HashPassword(admin, Guid.NewGuid().ToString("N"));

        db.Users.Add(admin);
        await db.SaveChangesAsync();
    }

    private static async Task ImportLegacyJsonAsync(
        PetKoYanDbContext db,
        IPasswordHasher<UserAccount> passwordHasher,
        string dataJsonPath)
    {
        LegacyAppData? legacyData;
        try
        {
            var rawJson = await File.ReadAllTextAsync(dataJsonPath);
            legacyData = JsonSerializer.Deserialize<LegacyAppData>(rawJson, JsonOptions);
        }
        catch
        {
            return;
        }

        var storage = legacyData?.RawStorage;
        if (storage is null || storage.Count == 0) return;

        // 1. Import Users + each user's Pets, HealthRecords, and Supplies
        var importedUsers = new Dictionary<string, UserAccount>(StringComparer.OrdinalIgnoreCase);

        if (storage.TryGetValue("petkoyan-users", out var usersJson) && !string.IsNullOrWhiteSpace(usersJson))
        {
            var legacyUsers = TryDeserialize<List<LegacyUser>>(usersJson) ?? new();
            foreach (var lu in legacyUsers)
            {
                if (string.IsNullOrWhiteSpace(lu.Username) || string.IsNullOrWhiteSpace(lu.Email))
                    continue;

                var userId = string.IsNullOrWhiteSpace(lu.Id)
                    ? $"account-{Guid.NewGuid():N}"
                    : lu.Id.Trim();

                if (await db.Users.AnyAsync(u => u.Id == userId || u.Username == lu.Username || u.Email == lu.Email))
                    continue;

                var photoKey = $"petkoyan-{userId}-owner-photo";
                var ownerPhoto = storage.TryGetValue(photoKey, out var savedPhoto)
                    ? NormalizePhoto(savedPhoto)
                    : DefaultPlaceholderPhoto;

                var user = new UserAccount
                {
                    Id = userId,
                    OwnerName = string.IsNullOrWhiteSpace(lu.Owner) ? lu.Username.Trim() : lu.Owner.Trim(),
                    Username = lu.Username.Trim(),
                    Email = lu.Email.Trim().ToLowerInvariant(),
                    Role = UserRole.User,
                    PhotoUrl = ownerPhoto,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                // Hash legacy plaintext password securely using ASP.NET Core Identity PasswordHasher
                var initialPassword = string.IsNullOrEmpty(lu.Password) ? "changeme123" : lu.Password;
                user.PasswordHash = passwordHasher.HashPassword(user, initialPassword);

                db.Users.Add(user);
                await db.SaveChangesAsync();

                importedUsers[user.Username] = user;

                // Import this user's pets and health records
                ImportUserPets(db, storage, user);

                // Import this user's supply checklist
                ImportUserSupplies(db, storage, user);

                await db.SaveChangesAsync();
            }
        }

        // 2. Import Pet-Friendly Places
        var importedPlacesByName = new Dictionary<string, PlaceVenue>(StringComparer.OrdinalIgnoreCase);

        if (storage.TryGetValue("petkoyan-places", out var placesJson) && !string.IsNullOrWhiteSpace(placesJson))
        {
            var legacyPlaces = TryDeserialize<List<LegacyPlace>>(placesJson) ?? new();
            foreach (var lp in legacyPlaces)
            {
                if (string.IsNullOrWhiteSpace(lp.Name)) continue;

                var venue = new PlaceVenue
                {
                    Type = ParsePlaceType(lp.Type),
                    Name = lp.Name.Trim(),
                    Info = lp.Info?.Trim() ?? string.Empty,
                    Address = lp.Address?.Trim() ?? string.Empty,
                    PhotoUrl = lp.Photo?.Trim() ?? string.Empty,
                    Latitude = lp.Pin?.Lat,
                    Longitude = lp.Pin?.Lng,
                    UpdatedAt = DateTime.UtcNow
                };

                db.Places.Add(venue);
                await db.SaveChangesAsync();
                importedPlacesByName[venue.Name] = venue;
            }
        }

        // 3. Import Place Reviews (linked to the newly inserted Places & Users)
        if (storage.TryGetValue("petkoyan-place-reviews", out var reviewsJson) && !string.IsNullOrWhiteSpace(reviewsJson))
        {
            var legacyReviews = TryDeserialize<List<LegacyReview>>(reviewsJson) ?? new();
            foreach (var lr in legacyReviews)
            {
                if (string.IsNullOrWhiteSpace(lr.Venue) || !importedPlacesByName.TryGetValue(lr.Venue.Trim(), out var place))
                    continue;

                var authorName = string.IsNullOrWhiteSpace(lr.User) ? "petparent" : lr.User.Trim();
                var authorUserId = importedUsers.TryGetValue(authorName, out var matchedUser)
                    ? matchedUser.Id
                    : AdminAccountId;

                db.PlaceReviews.Add(new PlaceReview
                {
                    PlaceId = place.Id,
                    UserId = authorUserId,
                    AuthorUsername = authorName,
                    Rating = Math.Clamp(lr.Rating, 1, 5),
                    Comment = lr.Comment?.Trim() ?? string.Empty,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await db.SaveChangesAsync();
        }
    }

    private static void ImportUserPets(PetKoYanDbContext db, Dictionary<string, string> storage, UserAccount user)
    {
        var petsKey = $"petkoyan-{user.Id}-pets";
        if (!storage.TryGetValue(petsKey, out var petsJson) || string.IsNullOrWhiteSpace(petsJson))
            return;

        var legacyPets = TryDeserialize<List<LegacyPetEntry>>(petsJson) ?? new();
        foreach (var entry in legacyPets)
        {
            var details = entry.Pet ?? new LegacyPetDetails();
            var pet = new PetPassport
            {
                UserId = user.Id,
                Name = details.Name?.Trim() ?? string.Empty,
                AnimalType = details.AnimalType?.Trim() ?? string.Empty,
                Breed = details.Breed?.Trim() ?? string.Empty,
                Birthday = details.Birthday?.Trim() ?? string.Empty,
                PetParent = string.IsNullOrWhiteSpace(details.PetParent) ? user.OwnerName : details.PetParent.Trim(),
                CurrentWeight = details.CurrentWeight?.Trim() ?? string.Empty,
                Allergies = details.Allergies?.Trim() ?? string.Empty,
                Notes = details.Notes?.Trim() ?? string.Empty,
                PhotoUrl = NormalizePhoto(entry.Photo),
                CreatedAt = DateTime.UtcNow
            };

            if (entry.HealthRecords is not null)
            {
                foreach (var hr in entry.HealthRecords)
                {
                    if (string.IsNullOrWhiteSpace(hr.Name)) continue;

                    DateOnly? apptDate = null;
                    if (DateOnly.TryParse(hr.Date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                    {
                        apptDate = parsed;
                    }

                    var status = string.Equals(hr.Status, "Completed", StringComparison.OrdinalIgnoreCase)
                        ? HealthRecordStatus.Completed
                        : HealthRecordStatus.Upcoming;

                    pet.HealthRecords.Add(new HealthRecord
                    {
                        Name = hr.Name.Trim(),
                        AppointmentDate = apptDate,
                        Provider = hr.Provider?.Trim() ?? string.Empty,
                        Status = status
                    });
                }
            }

            db.Pets.Add(pet);
        }
    }

    private static void ImportUserSupplies(PetKoYanDbContext db, Dictionary<string, string> storage, UserAccount user)
    {
        var suppliesKey = $"petkoyan-{user.Id}-supplies";
        if (!storage.TryGetValue(suppliesKey, out var suppliesJson) || string.IsNullOrWhiteSpace(suppliesJson))
            return;

        var legacySupplies = TryDeserialize<List<LegacySupply>>(suppliesJson) ?? new();
        int order = 0;
        foreach (var ls in legacySupplies)
        {
            if (string.IsNullOrWhiteSpace(ls.Name)) continue;

            var status = ParseSupplyStatus(ls.Status, ls.Checked);
            db.SupplyItems.Add(new SupplyItem
            {
                UserId = user.Id,
                Name = ls.Name.Trim(),
                Status = status,
                Color = string.IsNullOrWhiteSpace(ls.Color) ? "coral" : ls.Color.Trim(),
                SortOrder = order++,
                UpdatedAt = DateTime.UtcNow
            });
        }
    }

    private static string NormalizePhoto(string? photo)
    {
        if (string.IsNullOrWhiteSpace(photo) ||
            photo == "/assets/default-pet.svg" ||
            photo == "/assets/default-owner.svg")
        {
            return DefaultPlaceholderPhoto;
        }
        return photo.Trim();
    }

    private static SupplyStatus ParseSupplyStatus(string? status, bool isChecked)
    {
        if (string.Equals(status, "bought", StringComparison.OrdinalIgnoreCase)) return SupplyStatus.Bought;
        if (string.Equals(status, "low", StringComparison.OrdinalIgnoreCase)) return SupplyStatus.Low;
        if (string.Equals(status, "needed", StringComparison.OrdinalIgnoreCase)) return SupplyStatus.Needed;
        return isChecked ? SupplyStatus.Bought : SupplyStatus.Needed;
    }

    private static PlaceType ParsePlaceType(string? rawType)
    {
        var lower = (rawType ?? string.Empty).ToLowerInvariant();
        if (lower.Contains("clinic") || lower.Contains("vet") || lower.Contains("hospital")) return PlaceType.Clinic;
        if (lower.Contains("park")) return PlaceType.Park;
        if (lower.Contains("cafe") || lower.Contains("café")) return PlaceType.Cafe;
        return PlaceType.Others;
    }

    private static T? TryDeserialize<T>(string json)
    {
        try { return JsonSerializer.Deserialize<T>(json, JsonOptions); }
        catch { return default; }
    }

    private static List<PlaceVenue> CreateDefaultPlaces() => new()
    {
        new()
        {
            Type = PlaceType.Clinic,
            Name = "Vets in Practice Animal Hospital",
            Info = "Open all day · Walk-ins welcome",
            Address = "Santa Mesa, Manila",
            Latitude = 14.6032,
            Longitude = 121.0056
        },
        new()
        {
            Type = PlaceType.Cafe,
            Name = "Barkada Brew",
            Info = "Outdoor seating · Water bowls",
            Address = "University Ave, Santa Mesa, Manila",
            Latitude = 14.6021,
            Longitude = 121.0178
        },
        new()
        {
            Type = PlaceType.Others,
            Name = "Grooming salons near PUP",
            Info = "Open until 7 PM · Booking required",
            Address = "Sta. Mesa, Manila",
            Latitude = 14.5925,
            Longitude = 121.0020
        },
        new()
        {
            Type = PlaceType.Park,
            Name = "PUP Linear Park",
            Info = "Leash required · Wide green lawn",
            Address = "Mabini Campus, Santa Mesa, Manila",
            Latitude = 14.5930,
            Longitude = 121.0204
        }
    };

    // Private helper classes matching the legacy data.json shape
    private sealed class LegacyAppData { public Dictionary<string, string>? RawStorage { get; set; } }
    private sealed class LegacyUser { public string? Id { get; set; } public string? Owner { get; set; } public string? Username { get; set; } public string? Email { get; set; } public string? Password { get; set; } }
    private sealed class LegacyPetEntry { public LegacyPetDetails? Pet { get; set; } public string? Photo { get; set; } public List<LegacyHealthRecord>? HealthRecords { get; set; } }
    private sealed class LegacyPetDetails { public string? Name { get; set; } public string? PetParent { get; set; } public string? Birthday { get; set; } public string? Breed { get; set; } public string? AnimalType { get; set; } public string? Allergies { get; set; } public string? CurrentWeight { get; set; } public string? Notes { get; set; } }
    private sealed class LegacyHealthRecord { public string? Name { get; set; } public string? Date { get; set; } public string? Provider { get; set; } public string? Status { get; set; } }
    private sealed class LegacySupply { public string? Name { get; set; } public bool Checked { get; set; } public string? Color { get; set; } public string? Status { get; set; } }
    private sealed class LegacyPin { public double Lat { get; set; } public double Lng { get; set; } }
    private sealed class LegacyPlace { public string? Type { get; set; } public string? Name { get; set; } public string? Info { get; set; } public string? Photo { get; set; } public string? Address { get; set; } public LegacyPin? Pin { get; set; } }
    private sealed class LegacyReview { public string? Venue { get; set; } public string? User { get; set; } public int Rating { get; set; } public string? Comment { get; set; } }
}
