# PetKo'Yan! — ASP.NET Core MVC Edition

**PetKo'Yan!** is a pet journal web application built with **ASP.NET Core MVC (.NET 9)**, **Entity Framework Core + SQLite**, **Cookie Authentication**, and **Leaflet** interactive maps.

---

## 1. How the MVC Architecture Works

Every browser request follows a clean, predictable path:

```text
Browser Request (e.g., GET /Passport?petIndex=0)
   │
   ▼
Program.cs (Middleware: Static Files → Routing → Cookie Auth → Authorization)
   │
   ▼
Controllers/ (e.g., PassportController.Index)
   │  Calls business logic services; never writes raw SQL directly.
   ▼
Services/ (e.g., PetPassportService)
   │  Enforces ownership/admin rules and queries SQLite via EF Core.
   ▼
Data/PetKoYanDbContext.cs  ◄──►  petkoyan.db (SQLite)
   │
   ▼
Models/ & Models/ViewModels/
   │  Controller packs data into a strongly-typed ViewModel.
   ▼
Views/ (e.g., Views/Passport/Index.cshtml + _AppShellLayout.cshtml)
   │  Renders clean HTML styled with wwwroot/app.css + wwwroot/js/*.js.
   ▼
HTML Response sent back to the Browser
```

When a user submits a form (`POST`), the app uses the standard MVC **Post-Redirect-Get (PRG)** pattern:
1. Controller validates the CSRF token (`[ValidateAntiForgeryToken]`) and input model.
2. Service saves changes to SQLite.
3. Controller stores a one-time notification in `TempData` and redirects (`RedirectToAction`), preventing duplicate form submissions on refresh.

---

## 2. Project Folder Map

| Folder / File | Layer | Responsibility |
| :--- | :--- | :--- |
| **`Program.cs`** | Startup | Registers MVC (`AddControllersWithViews`), SQLite `DbContext`, Cookie Authentication, Services, runs `DbInitializer`, and maps `{controller=Home}/{action=Index}/{id?}`. |
| **`Models/`** | **Model** (Entities) | Database tables: `UserAccount`, `PetPassport`, `HealthRecord`, `SupplyItem`, `PlaceVenue`, `PlaceReview`, `Enums`. |
| **`Models/Dtos/`** | **Model** (DTOs) | Request/result contracts (`LoginRequest`, `SignupRequest`, `PlaceEditorModel`, `SearchResultItem`, `ServiceResult`). |
| **`Models/ViewModels/`** | **Model** (ViewModels) | Strongly-typed objects tailored for each Razor View (`DashboardViewModel`, `PassportViewModel`, `SuppliesViewModel`, `DirectoryViewModel`, `AccountViewModel`, etc.). |
| **`Data/`** | Data Access | `PetKoYanDbContext.cs` (EF Core schema & cascade deletes) and `DbInitializer.cs` (creates `petkoyan.db` and imports legacy `data.json` on first run). |
| **`Services/Contracts/`** | Service Interfaces | Clean interfaces (`IAuthService`, `IPetPassportService`, `ISupplyService`, `IPlaceDirectoryService`, `IMediaUploadService`, `IGeocodingService`, `ISearchService`). |
| **`Services/`** | Business Logic | Concrete implementations of each service (password hashing, ownership verification, admin checks, file uploads, Nominatim geocoding, global search). |
| **`Controllers/`** | **Controller** | Thin HTTP handlers: `HomeController`, `AuthController`, `DashboardController`, `PassportController`, `SuppliesController`, `DirectoryController`, `AccountController`, `SearchController` (all inherit `AppControllerBase`). |
| **`Views/Shared/`** | **View** (Layouts & Partials) | `_Layout.cshtml`, `_AppShellLayout.cshtml`, `_BrandLogo.cshtml`, `_Icon.cshtml`, `_ToastBanner.cshtml`, `_CareCalendar.cshtml`, `_HealthRecordCard.cshtml`. |
| **`Views/{Feature}/`** | **View** (Pages) | Razor `.cshtml` pages matching each Controller (`Home`, `Auth`, `Dashboard`, `Passport`, `Supplies`, `Directory`, `Account`). |
| **`wwwroot/`** | Static Assets | `app.css` (main design), `css/mvc-enhancements.css`, `js/app.js` (global search, modals, dropdowns, toasts), `js/directory-map.js` (Leaflet map + reviews + admin geocoding/pinning), `assets/`, `uploads/`. |

---

## 3. Route Reference

| URL | Controller & Action | Access | Purpose |
| :--- | :--- | :--- | :--- |
| `/` | `HomeController.Index` | Public | Opening Cover page |
| `/Home/Loading` | `HomeController.Loading` | Public | Animated loading transition |
| `/Auth` | `AuthController.Index` | Public | Log In, Sign Up, and Admin Access |
| `/Dashboard` | `DashboardController.Index` | Pet Parent | Home overview: Pet flip card, Care Calendar, Supplies preview, Health preview |
| `/Passport` | `PassportController.Index` | Pet Parent | Multi-pet profile CRUD, photo upload, and Health/Vaccination records |
| `/Supplies` | `SuppliesController.Index` | Pet Parent | Supply checklist CRUD, statuses (`Needed` / `Bought` / `Running low`), progress bar |
| `/Directory` | `DirectoryController.Index` | Pet Parent & Admin | Interactive Leaflet map around PUP Mabini Campus, reviews (User), Place Manager & pinning (Admin) |
| `/Account` | `AccountController.Index` | Pet Parent | Profile photo upload, account details, password change |
| `/Search/Query?q=...` | `SearchController.Query` | Authenticated | JSON endpoint backing the Topbar Global Search bar |

---

## 4. Running the Project Locally

1. Install the **.NET 9 SDK** (or newer — `RollForward` is enabled in `PetKoYan.csproj`).
2. From the project folder, run:
   ```powershell
   dotnet restore
   dotnet run
   ```
3. Open the URL printed in the terminal (for example `https://localhost:5001` or `http://localhost:5000`).
4. On first launch, `DbInitializer` automatically creates `petkoyan.db` and imports any existing accounts, pets, supplies, places, and reviews from `data.json`.
   * **Admin Access Code:** configured in `appsettings.json` under `"Admin:AccessCode"` (default: `PetKoYarn`).
