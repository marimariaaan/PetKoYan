# PetKo'Yan! — 4-Track Parallel Development Plan

> **Goal:** Refactor the monolithic Blazor prototype (`Components/Pages/Home.razor` + `data.json`) into a clean, database-backed, multi-page ASP.NET Core Blazor Server application across **4 conflict-free parallel tracks**.
>
> **Base Branch:** `dev-branch` (all 4 members branch off `dev-branch` **after** Stage 0 Pre-Split Setup is merged).

---

## 1. Shared Contracts First (Pre-Split Setup)

Before anyone starts their track, **one person (or the group together)** creates and merges a single `chore/shared-contracts` PR into `dev-branch`. Locking these files first guarantees all 4 tracks compile against identical models, schemas, and service signatures with zero merge conflicts later.

### 1.1 Repo & Project Setup
* Add NuGet packages to `PetKoYan.csproj`:
  * `Microsoft.EntityFrameworkCore.Sqlite`
  * `Microsoft.EntityFrameworkCore.Design`
* Add `.gitignore` (ignore `bin/`, `obj/`, `*.db`, `*.db-shm`, `*.db-wal`, `appsettings.Local.json`).
* Untrack existing `bin/` and `obj/` artifacts from Git (`git rm -r --cached bin obj`).
* Add shared read-only UI primitives extracted from `Home.razor` into `Components/Shared/`:
  * `Components/Shared/AppIcon.razor`
  * `Components/Shared/BrandLogo.razor`
  * `Components/Shared/ConfirmDialog.razor`

### 1.2 Locked Domain Models & Database Schema (`Models/` + `Data/PetKoYanDbContext.cs`)

```csharp
// Models/Enums.cs
public enum UserRole { User, Admin }
public enum HealthRecordStatus { Upcoming, Completed }
public enum SupplyStatus { Needed, Bought, Low }
public enum PlaceType { Clinic, Park, Cafe, Others }
```

| Entity / Table | Primary Key & Foreign Keys | Columns |
| :--- | :--- | :--- |
| **`Users`** (`Models/UserAccount.cs`) | `Id` (`string` PK) | `OwnerName`, `Username` *(unique)*, `Email` *(unique)*, `PasswordHash`, `Role` (`UserRole`), `PhotoUrl`, `CreatedAt`, `UpdatedAt` |
| **`Pets`** (`Models/PetPassport.cs`) | `Id` (`long` PK), `UserId` (`string` FK → `Users`) | `Name`, `AnimalType`, `Breed`, `Birthday`, `PetParent`, `CurrentWeight`, `Allergies`, `Notes`, `PhotoUrl`, `CreatedAt` |
| **`HealthRecords`** (`Models/HealthRecord.cs`) | `Id` (`long` PK), `PetId` (`long` FK → `Pets`, cascade delete) | `Name`, `AppointmentDate` (`DateOnly?`), `Provider`, `Status` (`HealthRecordStatus`), `Notes` |
| **`SupplyItems`** (`Models/SupplyItem.cs`) | `Id` (`long` PK), `UserId` (`string` FK → `Users`) | `Name`, `Status` (`SupplyStatus`), `Color`, `SortOrder`, `UpdatedAt` |
| **`Places`** (`Models/PlaceVenue.cs`) | `Id` (`long` PK) | `Type` (`PlaceType`), `Name`, `Info`, `Address`, `PhotoUrl`, `Latitude` (`double?`), `Longitude` (`double?`), `UpdatedAt` |
| **`PlaceReviews`** (`Models/PlaceReview.cs`) | `Id` (`long` PK), `PlaceId` (`long` FK → `Places`, cascade delete), `UserId` (`string` FK → `Users`) | `AuthorUsername`, `Rating` (`int`, 1–5), `Comment`, `CreatedAt` |

### 1.3 Locked Shared DTOs (`Models/Dtos/`)
* `AuthModels.cs`: `LoginRequest`, `SignupRequest`, `AdminLoginRequest`, `ChangePasswordRequest`, `UpdateAccountRequest`, `ServiceResult`, `ServiceResult<T>`
* `PlaceEditorModel.cs`: `PlaceEditorModel` (with `[Required]`, `[StringLength]`), `GeocodeResult(double Lat, double Lng, string DisplayName)`
* `SearchResultItem.cs`: `SearchResultItem(string Id, string Category, string Title, string Detail, string TargetUrl, int? PetIndex = null)`

### 1.4 Locked Service Interfaces (`Services/Contracts/`)

```csharp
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

public interface IMediaUploadService
{
    Task<ServiceResult<string>> SaveImageAsync(IBrowserFile file, string folder = "uploads", long maxBytes = 5 * 1024 * 1024);
    Task DeleteImageIfLocalAsync(string? imageUrl);
}

public interface IPetPassportService
{
    Task<List<PetPassport>> GetPetsForUserAsync(string userId);
    Task<PetPassport> CreatePetAsync(string userId, string defaultParentName);
    Task<ServiceResult<PetPassport>> UpdatePetAsync(string userId, PetPassport updatedPet);
    Task<ServiceResult> DeletePetAsync(string userId, long petId);
    Task<ServiceResult<HealthRecord>> AddHealthRecordAsync(string userId, long petId, HealthRecord record);
    Task<ServiceResult<HealthRecord>> UpdateHealthRecordAsync(string userId, HealthRecord record);
    Task<ServiceResult> DeleteHealthRecordAsync(string userId, long recordId);
    Task<List<HealthRecord>> GetUpcomingAppointmentsAsync(string userId, int year, int month);
}

public interface ISupplyService
{
    Task<List<SupplyItem>> GetSuppliesForUserAsync(string userId);
    Task<ServiceResult<SupplyItem>> AddSupplyAsync(string userId, string name);
    Task<ServiceResult<SupplyItem>> UpdateStatusAsync(string userId, long itemId, SupplyStatus status);
    Task<ServiceResult<SupplyItem>> RenameSupplyAsync(string userId, long itemId, string newName);
    Task<ServiceResult> DeleteSupplyAsync(string userId, long itemId);
}

public interface ISearchService
{
    Task<List<SearchResultItem>> SearchAsync(string userId, bool isAdmin, string query);
}

public interface IPlaceDirectoryService
{
    Task<List<PlaceVenue>> GetAllPlacesAsync(string? search = null);
    Task<ServiceResult<PlaceVenue>> SavePlaceAsync(UserAccount actor, PlaceEditorModel model);
    Task<ServiceResult> UpdatePinAsync(UserAccount actor, long placeId, double lat, double lng);
    Task<ServiceResult> DeletePlaceAsync(UserAccount actor, long placeId);
    Task<List<PlaceReview>> GetReviewsForPlaceAsync(long placeId);
    Task<ServiceResult<PlaceReview>> AddReviewAsync(UserAccount actor, long placeId, int rating, string comment);
}

public interface IGeocodingService
{
    Task<GeocodeResult?> LookupAddressAsync(string address, CancellationToken ct = default);
}
```

### 1.5 Locked Shared State (`State/`)
* `State/AppSessionState.cs`: Holds `UserAccount? CurrentUser`, `bool IsAuthenticated`, `bool IsAdmin`, `int ActivePetIndex`, `event Action? OnChange`, plus helper methods (`SetUser`, `ClearSession`, `SetActivePetIndex`, `NotifyStateChanged`).
* `State/ToastService.cs`: Holds `IReadOnlyList<ToastMessage> Messages`, `ShowSuccess(string)`, `ShowError(string)`, `ShowInfo(string)`, `Dismiss(Guid)`, `event Action? OnChange`.

### 1.6 Locked Route Table
| Route | Page Component | Access |
| :--- | :--- | :--- |
| `/` | `Home.razor` (Cover + Loading) | Public |
| `/auth` | `Auth.razor` | Public |
| `/dashboard` | `Dashboard.razor` | Authenticated (User) |
| `/passport` | `PetPassport.razor` | Authenticated (User) |
| `/supplies` | `Supplies.razor` | Authenticated (User) |
| `/directory` | `Directory.razor` | Authenticated (User + Admin) |
| `/account` | `Account.razor` | Authenticated (User) |

> **CSS Conflict Rule:** Do **not** edit `wwwroot/app.css` in individual feature tracks. Put any new component-specific styles inside your own component's isolated `.razor.css` file.

---

## 2. Task Distribution by Member

### Member 1 — Infrastructure, Database, Auth & Account (`track/auth-infra`) — **MVC Completed**
**Focus:** Database initialization, authentication/security, media upload pipeline, app shell layout, toast alerts, and cleanup of unused template files.

#### Assigned Modules & Responsibilities
- [x] Implement `Data/DbInitializer.cs` (auto-create SQLite schema + one-time import of existing accounts, pets, supplies, places, and reviews from `data.json`, skipping corrupted legacy keys).
- [x] Implement `Services/AuthService.cs` using ASP.NET Core `IPasswordHasher<UserAccount>` (no plaintext passwords), reading admin access code from `IConfiguration["Admin:AccessCode"]` instead of hardcoded constants.
- [x] Implement session persistence via ASP.NET Core Cookie Authentication (`PetKoYan.Auth` in `Program.cs` + `Controllers/AppControllerBase.cs`) so refreshing the browser keeps users logged in (with stale-cookie safeguard in `AuthController`).
- [x] Implement `Services/MediaUploadService.cs` (`IFormFile`) with MIME/extension/magic-byte validation (JPEG, PNG, WebP, GIF), 5 MB max file size handling, and orphan image deletion when photos are replaced or deleted.
- [x] Build `Views/Shared/_AppShellLayout.cshtml` + `_Layout.cshtml` (Sidebar navigation, Topbar with user avatar/admin badge, shared logout confirmation modal, and live Global Search box).
- [x] Build `Views/Shared/_ToastBanner.cshtml` connected to MVC `TempData` (`AppControllerBase.SetToast`) with auto-dismiss in `wwwroot/js/app.js`.
- [x] Slim down `Controllers/HomeController.cs` + `Views/Home/Index.cshtml` & `Loading.cshtml` to Cover + Loading transition → navigates to `/Auth` (or `/Dashboard` / `/Directory` if session exists).
- [x] Build `Controllers/AuthController.cs` + `Views/Auth/Index.cshtml` (Login, Sign Up, Admin Access, Forgot Password, Antiforgery validation, real error states).
- [x] Build `Controllers/AccountController.cs` + `Views/Account/Index.cshtml` (profile photo upload via `IMediaUploadService`, owner/username/email editing, password change with confirmation modal).
- [x] Remove unused Blazor scaffold files (`Components/`, `State/`, `wwwroot/_framework/`, `wwwroot/sync.js`) and legacy unauthenticated `/api/data` and `/api/upload-base64` endpoints.

#### Exclusive File Ownership (ASP.NET Core MVC)
* `Data/DbInitializer.cs`
* `Services/AuthService.cs`
* `Services/MediaUploadService.cs`
* `Controllers/AppControllerBase.cs`, `HomeController.cs`, `AuthController.cs`, `AccountController.cs`
* `Views/Shared/_Layout.cshtml`, `_AppShellLayout.cshtml`, `_ToastBanner.cshtml`, `_BrandLogo.cshtml`, `_Icon.cshtml`
* `Views/Home/Index.cshtml`, `Loading.cshtml`, `Error.cshtml`
* `Views/Auth/Index.cshtml`
* `Views/Account/Index.cshtml`
* `wwwroot/js/app.js` & `wwwroot/css/mvc-enhancements.css`

#### Mocking Strategy
* Register temporary stub implementations for `IPetPassportService`, `ISupplyService`, `ISearchService`, and `IPlaceDirectoryService` in a local dev branch test harness (or temporary DI block) returning empty/fixture lists.
* Test full Sign Up → Reload persistence → Login → Admin Login → Profile Photo Upload → Password Change → Logout flows independently on `/`, `/auth`, and `/account`.

---

### Member 2 — Pet Passports, Health Records & Care Calendar (`track/pet-passport`)
**Focus:** Multi-pet data CRUD, vaccination/health records management, and the interactive Care Calendar component.

#### Assigned Modules & Responsibilities
- [x] Implement `Services/PetPassportService.cs` against `PetKoYanDbContext` with ownership verification (`pet.UserId == userId`), cascade deletion of health records, and monthly upcoming appointment queries.
- [x] Build `Components/Shared/CareCalendar.razor`:
  * Month/Year Previous & Next navigation (no longer locked to `DateTime.Now`).
  * Highlight today and appointment days; render clickable upcoming appointments list.
  * Emit `EventCallback<HealthRecord>` when an appointment is clicked so Dashboard and Passport can jump directly to it.
- [x] Build `Components/Shared/HealthRecordCard.razor`:
  * Supports both `Editable="true"` (Passport view: inline edit, add record, delete confirmation, status dropdown) and `Editable="false"` (Dashboard preview card).
  * Empty state when a pet has 0 health records.
- [x] Build `Components/Pages/PetPassport.razor` (`/passport`):
  * Multi-pet pager with flip animation, Add Pet, and Remove Pet confirmation (disabled when 1 pet left).
  * Validated `<EditForm>` for pet details (explicit Save instead of writing to disk on every keystroke) + loading spinner during photo upload.
  * Calls `IMediaUploadService` for pet photo changes (and deletes old replaced photo).

#### Exclusive File Ownership
* `Services/PetPassportService.cs`
* `Components/Shared/CareCalendar.razor` & `CareCalendar.razor.css`
* `Components/Shared/HealthRecordCard.razor` & `HealthRecordCard.razor.css`
* `Components/Pages/PetPassport.razor` & `PetPassport.razor.css`

#### Mocking Strategy
* Use a local test `AppSessionState` seeded with 1 test `UserAccount` (e.g., `id = "dev-user"`) and a `MockMediaUploadService` that returns `/assets/upload-placeholder.png` (or in-memory data URL).
* Test `/passport`, `CareCalendar`, and `HealthRecordCard` directly against a local SQLite DB file created via `EnsureCreated()` in development.

---

### Member 3 — Dashboard Overview, Supply Checklist & Global Search (`track/dashboard-supplies`) — **MVC Completed**
**Focus:** Inventory checklist CRUD, Dashboard home overview, and unified cross-app Global Search.

#### Assigned Modules & Responsibilities
- [x] Implement `Services/SupplyService.cs` against `PetKoYanDbContext` (per-user CRUD, status transitions `Needed`/`Bought`/`Low`, validation, default starter items seeding via `EnsureStarterSuppliesAsync`).
- [x] Implement `Services/SearchService.cs` searching across the user's pets, health records, supply items, and pet-friendly places (respecting admin vs. user scope) and returning categorized `SearchResultItem` links.
- [x] Build `Views/Shared/_GlobalSearch.cshtml` + `Controllers/SearchController.cs` + debounced search UI in `wwwroot/js/app.js` (categorized dropdown results grouped by Pets / Health Records / Supplies / Places with category icons, clear button, Escape/outside-click close, request cancellation, and "No results found" empty state).
- [x] Build `Controllers/SuppliesController.cs` + `Views/Supplies/Index.cshtml` (`/Supplies`):
  * Interactive status dropdown menu (`Needed`, `Bought`, `Running low`) with outside-click/Escape close and selected state.
  * Inline edit mode (rename/remove items + cancel), validated add new item form, live progress bar (`bought / total`) with status breakdown, and empty state with starter essentials seeding.
- [x] Build `Controllers/DashboardController.cs` + `Views/Dashboard/Index.cshtml` (`/Dashboard`):
  * Multi-pet passport flip card stack synced with `PetKoYan.ActivePetIndex` cookie & 3D flip animation (plus zero-pet safeguard).
  * Embedded `_CareCalendar`, `_HealthRecordCard` (`Editable = false`), and Supply List overview card with color-coded status badges.

#### Exclusive File Ownership
* `Services/SupplyService.cs`
* `Services/SearchService.cs`
* `Components/Shared/GlobalSearch.razor` & `GlobalSearch.razor.css`
* `Components/Pages/Dashboard.razor` & `Dashboard.razor.css`
* `Components/Pages/Supplies.razor` & `Supplies.razor.css`

#### Mocking Strategy
* Create lightweight local stub implementations of `IPetPassportService` (returns 2 mock pets with upcoming vaccines) and `IPlaceDirectoryService` (returns 3 mock places) to test `Dashboard.razor` and `GlobalSearch.razor` before Members 2 & 4 merge.
* For `CareCalendar` and `HealthRecordCard`, either pull Member 2's initial stub markup or render placeholder cards until Stage 2 integration.

---

### Member 4 — Interactive Campus Map, Places Directory, Reviews & Admin Manager (`track/map-directory`)
**Focus:** Leaflet interactive map, local Leaflet bundling, Nominatim geocoding, place CRUD (Admin), and user ratings/reviews.

#### Assigned Modules & Responsibilities
- [ ] Implement `Services/PlaceDirectoryService.cs` against `PetKoYanDbContext`:
  * Server-side `actor.Role == UserRole.Admin` guard on `SavePlaceAsync`, `UpdatePinAsync`, and `DeletePlaceAsync` (cascade delete reviews + call `IMediaUploadService.DeleteImageIfLocalAsync`).
  * Authenticated user review submission (`Rating` 1–5 validated server-side) and average rating calculation.
- [ ] Implement `Services/GeocodingService.cs` (Nominatim Philippines search via typed `HttpClient`, in-memory caching of previous lookups, `CancellationToken` support, graceful timeout/offline error handling).
- [ ] Bundle Leaflet `1.9.4` JS/CSS locally into `wwwroot/lib/leaflet/` so the map works without CDN failures.
- [ ] Harden & extend `wwwroot/mapInterop.js`:
  * Escape/sanitize place names before passing into `bindTooltip` (prevent XSS).
  * Add `flyToPin(lat, lng)` so clicking a venue card or geocoding an address smoothly centers the map.
  * Add `Escape` key handler to exit full-screen map view.
- [ ] Build `Components/Shared/CampusMap.razor` (encapsulates Leaflet init/update/dispose lifecycle, `[JSInvokable]` pin-click & marker-click callbacks, full-screen toggle, and pinning instruction banner).
- [ ] Build `Components/Pages/Directory.razor` (`/directory`):
  * User mode: place cards with photo, category badge, average star rating, address, search filter, and Place Detail + Reviews modal (with 1–5 star picker validation).
  * Admin mode: Map Place Manager toolbar, validated `<EditForm>` Place Editor modal with debounced address auto-pinning + photo upload, Re-pin on map workflow, and delete confirmation dialog.

#### Exclusive File Ownership
* `Services/PlaceDirectoryService.cs`
* `Services/GeocodingService.cs`
* `Components/Shared/CampusMap.razor` & `CampusMap.razor.css`
* `Components/Pages/Directory.razor` & `Directory.razor.css`
* `wwwroot/mapInterop.js`
* `wwwroot/lib/leaflet/*`

#### Mocking Strategy
* Test both **User** and **Admin** modes at `/directory` using a temporary dev-only role switch in `AppSessionState` (no need to wait for Member 1's login screen).
* Use a `MockMediaUploadService` that returns a sample `/uploads/` or placeholder path while testing the Admin Place Editor photo preview.

---

## 3. Integration & Merge Order

Merge each track into `dev-branch` in dependency order so each merge keeps the build green and testable:

1. **Stage 0 — Shared Contracts (`chore/shared-contracts` → `dev-branch`)**
   * Lock `PetKoYan.csproj`, `.gitignore`, `Models/`, `Data/PetKoYanDbContext.cs`, `Services/Contracts/`, `State/`, and shared primitives (`AppIcon`, `BrandLogo`, `ConfirmDialog`).
   * Everyone runs `git pull origin dev-branch` and cuts their track branch (`track/auth-infra`, `track/pet-passport`, `track/dashboard-supplies`, `track/map-directory`).

2. **Stage 1 — Core Infrastructure & Auth (Merge Member 1: `track/auth-infra` → `dev-branch`)**
   * Wire `PetKoYanDbContext`, `DbInitializer`, `AuthService`, `MediaUploadService`, `AppSessionState`, and `ToastService` in `Program.cs`.
   * Update `Components/Routes.razor` and `Components/App.razor` (layout + route auth).
   * **Checkpoint Verify:** `dotnet build` passes; database auto-creates and seeds `data.json`; Cover → Auth → Account + page-refresh session persistence work end-to-end.

3. **Stage 2 — Pet Passports & Health Records (Merge Member 2: `track/pet-passport` → `dev-branch`)**
   * Register `IPetPassportService` → `PetPassportService` in `Program.cs`.
   * Remove Member 2's local mock helpers.
   * **Checkpoint Verify:** Log in → `/passport` shows migrated pets (e.g., *Larry* and *Muehehe*), edits persist across restart, pet photo uploads save and clean up old files, health records update `CareCalendar`.

4. **Stage 3 — Map, Places & Reviews (Merge Member 4: `track/map-directory` → `dev-branch`)**
   * Register `IPlaceDirectoryService` and `IGeocodingService` (typed `HttpClient`) in `Program.cs`; switch `App.razor` Leaflet script tag to `/lib/leaflet/leaflet.js`.
   * **Checkpoint Verify:** As User: view map pins, click card/marker, post star review. As Admin (`Admin:AccessCode`): add place with address auto-pin, upload venue photo, re-pin on map, delete place and confirm review cascade.

5. **Stage 4 — Dashboard, Supplies & Global Search (Merge Member 3: `track/dashboard-supplies` → `dev-branch`)**
   * Register `ISupplyService` and `ISearchService` in `Program.cs`; mount `<GlobalSearch />` inside `AppShellLayout.razor`.
   * Remove any temporary stubs used during isolated development.
   * **Checkpoint Verify:** Full end-to-end smoke test:
     1. Sign up a new user → starter pet & starter supplies created → persists after `F5` refresh.
     2. Add upcoming vaccine on `/passport` → immediately highlighted on `/dashboard` `CareCalendar`.
     3. Update supply status on `/supplies` → immediately reflected on `/dashboard` Supply card.
     4. Global search finds pets, supplies, and places and routes directly to each view.
     5. Admin edits a place on `/directory` → User sees updated pin, photo, and reviews immediately.
     6. `dotnet build` passes with **0 errors and 0 warnings**, then merge `dev-branch` → `main`.
