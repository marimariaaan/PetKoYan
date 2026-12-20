using System.ComponentModel.DataAnnotations;

namespace PetKoYan.Models;

/// <summary>
/// A community sub-forum inside The Furparent Forum (Reddit-Style Tambayan),
/// e.g. p/AspinLovers, p/PuspinCare, p/DietAndNutrition, p/AskForAdvice.
/// </summary>
public class ForumSubForum
{
    [Key]
    public long Id { get; set; }

    [Required]
    [MaxLength(60)]
    public string Slug { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(300)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(40)]
    public string Category { get; set; } = "Topic";

    [MaxLength(16)]
    public string IconEmoji { get; set; } = "🐾";

    public List<ForumPost> Posts { get; set; } = new();
    public List<ForumMembership> Memberships { get; set; } = new();
}

/// <summary>Tracks which users joined which sub-forums.</summary>
public class ForumMembership
{
    [Key]
    public long Id { get; set; }

    public long SubForumId { get; set; }

    [Required]
    [MaxLength(128)]
    public string UserId { get; set; } = string.Empty;

    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    public ForumSubForum? SubForum { get; set; }
    public UserAccount? User { get; set; }
}

/// <summary>A discussion thread posted inside a sub-forum.</summary>
public class ForumPost
{
    [Key]
    public long Id { get; set; }

    public long SubForumId { get; set; }

    [Required]
    [MaxLength(128)]
    public string UserId { get; set; } = string.Empty;

    [MaxLength(80)]
    public string AuthorUsername { get; set; } = string.Empty;

    [Required]
    [MaxLength(180)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(4000)]
    public string Body { get; set; } = string.Empty;

    [MaxLength(500)]
    public string ImageUrl { get; set; } = string.Empty;

    /// <summary>Net score (upvotes minus downvotes) kept in sync with ForumVotes.</summary>
    public int Score { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ForumSubForum? SubForum { get; set; }
    public UserAccount? User { get; set; }
    public List<ForumComment> Comments { get; set; } = new();
    public List<ForumVote> Votes { get; set; } = new();
}

/// <summary>A reply comment on a forum thread.</summary>
public class ForumComment
{
    [Key]
    public long Id { get; set; }

    public long PostId { get; set; }

    [Required]
    [MaxLength(128)]
    public string UserId { get; set; } = string.Empty;

    [MaxLength(80)]
    public string AuthorUsername { get; set; } = string.Empty;

    [Required]
    [MaxLength(1500)]
    public string Body { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ForumPost? Post { get; set; }
    public UserAccount? User { get; set; }
}

/// <summary>Stores a user's upvote (+1) or downvote (-1) on a forum post.</summary>
public class ForumVote
{
    [Key]
    public long Id { get; set; }

    public long PostId { get; set; }

    [Required]
    [MaxLength(128)]
    public string UserId { get; set; } = string.Empty;

    /// <summary>+1 for upvote, -1 for downvote.</summary>
    public int Value { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ForumPost? Post { get; set; }
    public UserAccount? User { get; set; }
}
