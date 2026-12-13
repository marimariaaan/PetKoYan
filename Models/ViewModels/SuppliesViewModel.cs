namespace PetKoYan.Models.ViewModels;

/// <summary>
/// ViewModel for the Supply Checklist page (<c>Views/Supplies/Index.cshtml</c>).
/// Computes progress metrics so the Razor view stays simple and declarative.
/// </summary>
public class SuppliesViewModel
{
    public List<SupplyItem> Items { get; set; } = new();
    public bool IsEditing { get; set; }

    public int TotalCount => Items.Count;
    public int BoughtCount => Items.Count(i => i.Status == SupplyStatus.Bought);
    public double ProgressPercent => TotalCount > 0 ? Math.Round(BoughtCount * 100.0 / TotalCount, 2) : 0;
}

/// <summary>
/// Form item submitted when saving renamed supply items in bulk edit mode.
/// </summary>
public class SupplyRenameItem
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
