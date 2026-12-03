using System.ComponentModel.DataAnnotations;
using PetKoYan.Models;

namespace PetKoYan.Models.Dtos;

public class PlaceEditorModel
{
    public long? Id { get; set; }

    [Required(ErrorMessage = "Place type is required.")]
    public PlaceType Type { get; set; } = PlaceType.Clinic;

    [Required(ErrorMessage = "Place name is required.")]
    [StringLength(160, ErrorMessage = "Place name cannot exceed 160 characters.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Details cannot exceed 1000 characters.")]
    public string Info { get; set; } = string.Empty;

    [StringLength(400, ErrorMessage = "Address cannot exceed 400 characters.")]
    public string Address { get; set; } = string.Empty;

    [StringLength(500)]
    public string PhotoUrl { get; set; } = string.Empty;

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }
}

public sealed record GeocodeResult(double Lat, double Lng, string DisplayName);
