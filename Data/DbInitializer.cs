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

        // Ensure newer columns & community tables exist on already-created SQLite databases (idempotent).
        await EnsureHealthRecordColumnsAsync(db);
        await EnsurePlaydateAndForumSchemaAsync(db);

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

        // Seed Furparent Forum sub-forums, starter threads, and community Playdate Matcher pets (idempotent).
        await SeedCommunityDataAsync(db, passwordHasher);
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

    private static async Task EnsurePlaydateAndForumSchemaAsync(PetKoYanDbContext db)
    {
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync();
        try
        {
            var petColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA table_info(Pets);";
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var name = reader["name"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(name)) petColumns.Add(name);
                }
            }

            async Task ExecAsync(string sql)
            {
                using var c = conn.CreateCommand();
                c.CommandText = sql;
                await c.ExecuteNonQueryAsync();
            }

            if (!petColumns.Contains("EnergyLevel"))
                await ExecAsync("ALTER TABLE Pets ADD COLUMN EnergyLevel TEXT NOT NULL DEFAULT 'Playful';");
            if (!petColumns.Contains("Size"))
                await ExecAsync("ALTER TABLE Pets ADD COLUMN Size TEXT NOT NULL DEFAULT 'Medium';");
            if (!petColumns.Contains("Area"))
                await ExecAsync("ALTER TABLE Pets ADD COLUMN Area TEXT NOT NULL DEFAULT 'Metro Manila';");
            if (!petColumns.Contains("PlaydateBio"))
                await ExecAsync("ALTER TABLE Pets ADD COLUMN PlaydateBio TEXT NOT NULL DEFAULT '';");
            if (!petColumns.Contains("IsOpenForPlaydates"))
                await ExecAsync("ALTER TABLE Pets ADD COLUMN IsOpenForPlaydates INTEGER NOT NULL DEFAULT 1;");

            await ExecAsync("""
                CREATE TABLE IF NOT EXISTS PlaydateSwipes (
                    Id INTEGER NOT NULL CONSTRAINT PK_PlaydateSwipes PRIMARY KEY AUTOINCREMENT,
                    FromPetId INTEGER NOT NULL,
                    ToPetId INTEGER NOT NULL,
                    IsLike INTEGER NOT NULL,
                    CreatedAt TEXT NOT NULL,
                    CONSTRAINT FK_PlaydateSwipes_Pets_FromPetId FOREIGN KEY (FromPetId) REFERENCES Pets (Id) ON DELETE CASCADE,
                    CONSTRAINT FK_PlaydateSwipes_Pets_ToPetId FOREIGN KEY (ToPetId) REFERENCES Pets (Id) ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS IX_PlaydateSwipes_FromPetId_ToPetId ON PlaydateSwipes (FromPetId, ToPetId);

                CREATE TABLE IF NOT EXISTS ForumSubForums (
                    Id INTEGER NOT NULL CONSTRAINT PK_ForumSubForums PRIMARY KEY AUTOINCREMENT,
                    Slug TEXT NOT NULL,
                    Name TEXT NOT NULL,
                    Description TEXT NOT NULL DEFAULT '',
                    Category TEXT NOT NULL DEFAULT 'Topic',
                    IconEmoji TEXT NOT NULL DEFAULT '🐾'
                );
                CREATE UNIQUE INDEX IF NOT EXISTS IX_ForumSubForums_Slug ON ForumSubForums (Slug);

                CREATE TABLE IF NOT EXISTS ForumMemberships (
                    Id INTEGER NOT NULL CONSTRAINT PK_ForumMemberships PRIMARY KEY AUTOINCREMENT,
                    SubForumId INTEGER NOT NULL,
                    UserId TEXT NOT NULL,
                    JoinedAt TEXT NOT NULL,
                    CONSTRAINT FK_ForumMemberships_ForumSubForums_SubForumId FOREIGN KEY (SubForumId) REFERENCES ForumSubForums (Id) ON DELETE CASCADE,
                    CONSTRAINT FK_ForumMemberships_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS IX_ForumMemberships_SubForumId_UserId ON ForumMemberships (SubForumId, UserId);

                CREATE TABLE IF NOT EXISTS ForumPosts (
                    Id INTEGER NOT NULL CONSTRAINT PK_ForumPosts PRIMARY KEY AUTOINCREMENT,
                    SubForumId INTEGER NOT NULL,
                    UserId TEXT NOT NULL,
                    AuthorUsername TEXT NOT NULL DEFAULT '',
                    Title TEXT NOT NULL,
                    Body TEXT NOT NULL,
                    ImageUrl TEXT NOT NULL DEFAULT '',
                    Score INTEGER NOT NULL DEFAULT 0,
                    CreatedAt TEXT NOT NULL,
                    CONSTRAINT FK_ForumPosts_ForumSubForums_SubForumId FOREIGN KEY (SubForumId) REFERENCES ForumSubForums (Id) ON DELETE CASCADE,
                    CONSTRAINT FK_ForumPosts_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS ForumComments (
                    Id INTEGER NOT NULL CONSTRAINT PK_ForumComments PRIMARY KEY AUTOINCREMENT,
                    PostId INTEGER NOT NULL,
                    UserId TEXT NOT NULL,
                    AuthorUsername TEXT NOT NULL DEFAULT '',
                    Body TEXT NOT NULL,
                    CreatedAt TEXT NOT NULL,
                    CONSTRAINT FK_ForumComments_ForumPosts_PostId FOREIGN KEY (PostId) REFERENCES ForumPosts (Id) ON DELETE CASCADE,
                    CONSTRAINT FK_ForumComments_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS ForumVotes (
                    Id INTEGER NOT NULL CONSTRAINT PK_ForumVotes PRIMARY KEY AUTOINCREMENT,
                    PostId INTEGER NOT NULL,
                    UserId TEXT NOT NULL,
                    Value INTEGER NOT NULL,
                    UpdatedAt TEXT NOT NULL,
                    CONSTRAINT FK_ForumVotes_ForumPosts_PostId FOREIGN KEY (PostId) REFERENCES ForumPosts (Id) ON DELETE CASCADE,
                    CONSTRAINT FK_ForumVotes_Users_UserId FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS IX_ForumVotes_PostId_UserId ON ForumVotes (PostId, UserId);
                """);
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
    }

    private static async Task SeedCommunityDataAsync(
        PetKoYanDbContext db,
        IPasswordHasher<UserAccount> passwordHasher)
    {
        // 1. Seed community furparent accounts & playdate-ready pets if not present
        var communityUsers = new[]
        {
            ("community-bantay", "Kuya Marco", "bantay_qc", "bantay@petkoyan.local", "Bantay", "Dog", "Aspin", "2024-03-14", PetEnergyLevel.Playful, PetSize.Medium, "Quezon City", "Friendly rescued Aspin who loves fetch at QC Memorial Circle and sharing treats!"),
            ("community-mochi", "Ate Bea", "mochi_makati", "mochi@petkoyan.local", "Mochi", "Cat", "Puspin", "2025-01-10", PetEnergyLevel.Chill, PetSize.Small, "Makati", "Calm indoor-harness Puspin who enjoys quiet stroller walks at Legazpi Park."),
            ("community-cookie", "Jules", "cookie_bgc", "cookie@petkoyan.local", "Cookie", "Dog", "Shih Tzu", "2024-08-22", PetEnergyLevel.Playful, PetSize.Small, "BGC / Taguig", "Social fluffball looking for small-dog playdates around High Street every Saturday."),
            ("community-choco", "Tricia", "choco_manila", "choco@petkoyan.local", "Choco", "Dog", "Golden Retriever", "2023-11-05", PetEnergyLevel.Zoomies, PetSize.Large, "Manila", "High-energy goofball who loves running with other big dogs and swimming!")
        };

        var seededPetIds = new List<long>();
        foreach (var item in communityUsers)
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == item.Item1);
            if (user is null)
            {
                user = new UserAccount
                {
                    Id = item.Item1,
                    OwnerName = item.Item2,
                    Username = item.Item3,
                    Email = item.Item4,
                    Role = UserRole.User,
                    PhotoUrl = "/assets/default-owner.svg",
                    CreatedAt = DateTime.UtcNow.AddDays(-14),
                    UpdatedAt = DateTime.UtcNow.AddDays(-14)
                };
                user.PasswordHash = passwordHasher.HashPassword(user, "CommunityDemo123!");
                db.Users.Add(user);
                await db.SaveChangesAsync();

                var pet = new PetPassport
                {
                    UserId = user.Id,
                    Name = item.Item5,
                    AnimalType = item.Item6,
                    Breed = item.Item7,
                    Birthday = item.Item8,
                    PetParent = user.OwnerName,
                    PhotoUrl = "/assets/default-pet.svg",
                    EnergyLevel = item.Item9,
                    Size = item.Item10,
                    Area = item.Item11,
                    PlaydateBio = item.Item12,
                    IsOpenForPlaydates = true,
                    CreatedAt = DateTime.UtcNow.AddDays(-14)
                };
                db.Pets.Add(pet);
                await db.SaveChangesAsync();
                seededPetIds.Add(pet.Id);
            }
        }

        // 2. Seed Sub-Forums (Reddit-Style Tambayan)
        if (!await db.ForumSubForums.AnyAsync())
        {
            var subForums = new List<ForumSubForum>
            {
                new() { Slug = "aspin-lovers", Name = "Aspin Lovers", Description = "Celebrating smart, loyal, and resilient Filipino Aspins — adoption stories, training, and care tips.", Category = "Breed", IconEmoji = "🐶" },
                new() { Slug = "puspin-care", Name = "Puspin Care", Description = "Everything for Puspin furparents: litter setups, indoor enrichment, and affordable vet care.", Category = "Breed", IconEmoji = "🐱" },
                new() { Slug = "diet-and-nutrition", Name = "Diet & Nutrition", Description = "Kibble reviews, homemade boiled meals, allergy-safe treats, and hydration tips.", Category = "Topic", IconEmoji = "🥣" },
                new() { Slug = "ask-for-advice", Name = "Ask for Advice", Description = "Questions on puppy vaccines, deworming schedules, grooming, or first-time furparent worries.", Category = "Topic", IconEmoji = "💬" },
                new() { Slug = "metro-manila-meetups", Name = "Local Areas & Meetups", Description = "Organize park playdates around QC, Manila, Makati, BGC, Pasig, and nearby campuses.", Category = "Local Area", IconEmoji = "📍" },
                new() { Slug = "cute-stories", Name = "Cute Stories", Description = "Share funny zoomies, wholesome milestones, and adorable pet moments!", Category = "Topic", IconEmoji = "✨" }
            };
            db.ForumSubForums.AddRange(subForums);
            await db.SaveChangesAsync();

            var bySlug = subForums.ToDictionary(s => s.Slug, s => s.Id);

            var starterPosts = new List<ForumPost>
            {
                new()
                {
                    SubForumId = bySlug["aspin-lovers"],
                    UserId = "community-bantay",
                    AuthorUsername = "bantay_qc",
                    Title = "How I socialized my rescued Aspin in 3 weeks (QC Circle tips!)",
                    Body = "When we first adopted Bantay, he was shy around leashed dogs. Starting with short 10-minute morning walks near QC Memorial Circle and rewarding calm eye contact with boiled chicken worked wonders. Now he has 3 regular playdate buddies!",
                    Score = 24,
                    CreatedAt = DateTime.UtcNow.AddHours(-30)
                },
                new()
                {
                    SubForumId = bySlug["puspin-care"],
                    UserId = "community-mochi",
                    AuthorUsername = "mochi_makati",
                    Title = "Best dust-free tofu litter brands that actually control odor in a small condo?",
                    Body = "Sharing our experience after testing 4 brands for Mochi: unscented fine-grain tofu litter + scooping twice a day keeps our studio smelling completely fresh. Drop your favorite budget-friendly brands below!",
                    Score = 19,
                    CreatedAt = DateTime.UtcNow.AddHours(-18)
                },
                new()
                {
                    SubForumId = bySlug["diet-and-nutrition"],
                    UserId = "community-cookie",
                    AuthorUsername = "cookie_bgc",
                    Title = "PSA: Easy DIY kalabasa + malunggay topper for picky eaters",
                    Body = "Steamed mashed squash (kalabasa) with a tiny pinch of malunggay leaves mixed into kibble helped Cookie's digestion and coat shine. Always check with your vet first if your pet has sensitive tummies!",
                    Score = 31,
                    CreatedAt = DateTime.UtcNow.AddHours(-12)
                },
                new()
                {
                    SubForumId = bySlug["ask-for-advice"],
                    UserId = "community-choco",
                    AuthorUsername = "choco_manila",
                    Title = "Puppy 5-in-1 booster schedule — 2 weeks or 3 weeks apart?",
                    Body = "Our vet scheduled Choco's puppy series every 3 weeks until 16 weeks old, then annual boosters after that. Sharing this tip: keep your vaccine stickers scanned in PetKo'Yan! so you never forget the lot number or vet name.",
                    Score = 15,
                    CreatedAt = DateTime.UtcNow.AddHours(-6)
                },
                new()
                {
                    SubForumId = bySlug["metro-manila-meetups"],
                    UserId = "community-cookie",
                    AuthorUsername = "cookie_bgc",
                    Title = "Saturday 4 PM Small-Dog Playdate at BGC High Street Park!",
                    Body = "Anyone around BGC/Makati this Saturday afternoon? Bringing extra water bowls and poop bags. Swipe right on Cookie in Playdate Matcher or comment below if you're joining!",
                    Score = 12,
                    CreatedAt = DateTime.UtcNow.AddHours(-3)
                }
            };

            db.ForumPosts.AddRange(starterPosts);
            await db.SaveChangesAsync();

            db.ForumComments.AddRange(
                new ForumComment
                {
                    PostId = starterPosts[0].Id,
                    UserId = "community-choco",
                    AuthorUsername = "choco_manila",
                    Body = "Boiled chicken treats are magic! Choco would love to meet Bantay at QC Circle sometime.",
                    CreatedAt = DateTime.UtcNow.AddHours(-22)
                },
                new ForumComment
                {
                    PostId = starterPosts[2].Id,
                    UserId = "community-bantay",
                    AuthorUsername = "bantay_qc",
                    Body = "Tried kalabasa topper this morning and Bantay finished his bowl in 30 seconds. Super helpful tip!",
                    CreatedAt = DateTime.UtcNow.AddHours(-8)
                },
                new ForumComment
                {
                    PostId = starterPosts[3].Id,
                    UserId = "community-mochi",
                    AuthorUsername = "mochi_makati",
                    Body = "Yes! Saving the PDF Health Record before boarding or grooming appointments saved us so much time.",
                    CreatedAt = DateTime.UtcNow.AddHours(-2)
                });
            await db.SaveChangesAsync();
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
