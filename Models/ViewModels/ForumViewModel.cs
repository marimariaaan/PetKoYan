using PetKoYan.Services.Contracts;

namespace PetKoYan.Models.ViewModels;

public class ForumIndexViewModel
{
    public List<SubForumSummary> SubForums { get; set; } = new();
    public List<ForumPostCard> Posts { get; set; } = new();

    public string ActiveSlug { get; set; } = "all";
    public bool JoinedOnly { get; set; }
    public string Sort { get; set; } = "hot";
    public string SearchQuery { get; set; } = string.Empty;
    public string CurrentUserId { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }

    public SubForumSummary? ActiveSubForum =>
        ActiveSlug == "all"
            ? null
            : SubForums.FirstOrDefault(s => s.SubForum.Slug.Equals(ActiveSlug, StringComparison.OrdinalIgnoreCase));
}

public class ForumThreadViewModel
{
    public ForumPostCard Thread { get; set; } = null!;
    public List<SubForumSummary> SubForums { get; set; } = new();
    public string CurrentUserId { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }
}
