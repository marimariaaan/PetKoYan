namespace PetKoYan.Models.Dtos;

public sealed record SearchResultItem(
    string Id,
    string Category,
    string Title,
    string Detail,
    string TargetUrl,
    int? PetIndex = null);
