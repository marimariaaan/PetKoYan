using System.ComponentModel.DataAnnotations;
using PetKoYan.Services;

namespace PetKoYan.Models.ViewModels;

/// <summary>
/// ViewModel for the Supply Checklist page (<c>Views/Supplies/Index.cshtml</c>).
/// Computes progress metrics and status breakdowns so the Razor view stays simple and declarative.
/// </summary>
public class SuppliesViewModel
{
    public List<SupplyItem> Items { get; set; } = new();
    public bool IsEditing { get; set; }
    public AddSupplyInputModel NewItem { get; set; } = new();
    public string? ValidationError { get; set; }

    public int TotalCount => Items.Count;
    public int BoughtCount => Items.Count(i => i.Status == SupplyStatus.Bought);
    public int LowCount => Items.Count(i => i.Status == SupplyStatus.Low);
    public int NeededCount => Items.Count(i => i.Status == SupplyStatus.Needed);
    public double ProgressPercent => TotalCount > 0 ? Math.Round(BoughtCount * 100.0 / TotalCount, 2) : 0;

    public static string GetStatusLabel(SupplyStatus status) => SupplyService.GetStatusDisplayLabel(status);
}

/// <summary>
/// Validated form input model for adding a new supply item.
/// </summary>
public class AddSupplyInputModel
{
    [Required(ErrorMessage = "Please enter a supply item name.")]
    [StringLength(SupplyService.MaxNameLength, ErrorMessage = "Supply name must be 160 characters or fewer.")]
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// Staged edit item submitted when saving bulk edits (rename, status change, or removal).
/// Nothing is persisted until the user clicks "Save all items"; clicking "Cancel" discards all staged changes.
/// </summary>
public class SupplyEditItem
{
    public long Id { get; set; }

    [StringLength(SupplyService.MaxNameLength, ErrorMessage = "Item name must be 160 characters or fewer.")]
    public string Name { get; set; } = string.Empty;

    public SupplyStatus Status { get; set; } = SupplyStatus.Needed;

    public bool IsDeleted { get; set; }
}
