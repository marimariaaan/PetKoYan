using PetKoYan.Models.Dtos;

namespace PetKoYan.Models.ViewModels;

/// <summary>
/// ViewModel for the Interactive Map & Pet-Friendly Places Directory (<c>Views/Directory/Index.cshtml</c>).
/// Serves both Pet Parents (viewing places + posting star reviews) and Admins (CRUD + map pinning).
/// </summary>
public class DirectoryViewModel
{
    public List<PlaceVenue> Places { get; set; } = new();
    public string SearchQuery { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }

    /// <summary>Optional place ID to automatically open in the detail/reviews dialog on page load.</summary>
    public long? SelectedPlaceId { get; set; }

    /// <summary>Optional place ID currently waiting to be pinned by clicking the map (Admin only).</summary>
    public long? PinningPlaceId { get; set; }

    public PlaceEditorModel PlaceForm { get; set; } = new();

    public static string GetVenueColor(PlaceType type) => type switch
    {
        PlaceType.Clinic => "teal",
        PlaceType.Park => "sage",
        PlaceType.Cafe => "coral",
        _ => "yellow"
    };

    public static string GetVenueIcon(PlaceType type) => type switch
    {
        PlaceType.Clinic => "heart",
        PlaceType.Park => "location",
        PlaceType.Cafe => "paw",
        _ => "edit"
    };
}
