using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Models.Dtos;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Services;

/// <summary>
/// Powers The Furparent Forum (Reddit-Style Tambayan): joinable sub-forums by breed, area, or topic,
/// thread creation with optional photos, upvote/downvote ranking, and threaded comments.
/// </summary>
public class ForumService : IForumService
{
    private readonly PetKoYanDbContext _db;
    private readonly IMediaUploadService _mediaUpload;

    public ForumService(PetKoYanDbContext db, IMediaUploadService mediaUpload)
    {
        _db = db;
        _mediaUpload = mediaUpload;
    }

    public async Task<List<SubForumSummary>> GetSubForumsAsync(string userId)
    {
        var subForums = await _db.ForumSubForums
            .Include(sf => sf.Memberships)
            .Include(sf => sf.Posts)
            .OrderBy(sf => sf.Id)
            .ToListAsync();

        return subForums.Select(sf => new SubForumSummary(
            sf,
            sf.Memberships.Count,
            sf.Posts.Count,
            sf.Memberships.Any(m => m.UserId == userId)
        )).ToList();
    }

    public async Task<ServiceResult<bool>> ToggleMembershipAsync(string userId, long subForumId)
    {
        var exists = await _db.ForumSubForums.AnyAsync(sf => sf.Id == subForumId);
        if (!exists) return ServiceResult<bool>.Fail("Sub-forum not found.");

        var membership = await _db.ForumMemberships
            .FirstOrDefaultAsync(m => m.SubForumId == subForumId && m.UserId == userId);

        if (membership is null)
        {
            _db.ForumMemberships.Add(new ForumMembership
            {
                SubForumId = subForumId,
                UserId = userId,
                JoinedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();
            return ServiceResult<bool>.Ok(true);
        }

        _db.ForumMemberships.Remove(membership);
        await _db.SaveChangesAsync();
        return ServiceResult<bool>.Ok(false);
    }

    public async Task<List<ForumPostCard>> GetPostsAsync(
        string userId,
        string? subForumSlug = null,
        bool joinedOnly = false,
        string sort = "hot",
        string? searchQuery = null)
    {
        var query = _db.ForumPosts
            .Include(p => p.SubForum)
            .Include(p => p.Comments)
            .Include(p => p.Votes)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(subForumSlug) && !subForumSlug.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var slug = subForumSlug.Trim().ToLowerInvariant();
            query = query.Where(p => p.SubForum != null && p.SubForum.Slug.ToLower() == slug);
        }
        else if (joinedOnly)
        {
            var joinedIds = await _db.ForumMemberships
                .Where(m => m.UserId == userId)
                .Select(m => m.SubForumId)
                .ToListAsync();
            query = query.Where(p => joinedIds.Contains(p.SubForumId));
        }

        var posts = await query.ToListAsync();

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            var q = searchQuery.Trim();
            posts = posts.Where(p =>
                p.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Body.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.AuthorUsername.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (p.SubForum?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        var now = DateTime.UtcNow;
        IEnumerable<ForumPost> ordered = (sort ?? "hot").ToLowerInvariant() switch
        {
            "top" => posts.OrderByDescending(p => p.Score).ThenByDescending(p => p.CreatedAt),
            "new" => posts.OrderByDescending(p => p.CreatedAt),
            _ => posts.OrderByDescending(p =>
            {
                var ageHours = Math.Max(1.0, (now - p.CreatedAt).TotalHours);
                return (p.Score + 1.0) / Math.Pow(ageHours + 2.0, 0.75);
            })
        };

        return ordered.Select(p => new ForumPostCard(
            p,
            p.SubForum?.Slug ?? "general",
            p.SubForum?.Name ?? "Tambayan",
            p.SubForum?.IconEmoji ?? "🐾",
            p.Comments.Count,
            p.Votes.FirstOrDefault(v => v.UserId == userId)?.Value ?? 0
        )).ToList();
    }

    public async Task<ForumPostCard?> GetPostDetailAsync(string userId, long postId)
    {
        var post = await _db.ForumPosts
            .Include(p => p.SubForum)
            .Include(p => p.Comments.OrderBy(c => c.CreatedAt))
            .Include(p => p.Votes)
            .FirstOrDefaultAsync(p => p.Id == postId);

        if (post is null) return null;

        return new ForumPostCard(
            post,
            post.SubForum?.Slug ?? "general",
            post.SubForum?.Name ?? "Tambayan",
            post.SubForum?.IconEmoji ?? "🐾",
            post.Comments.Count,
            post.Votes.FirstOrDefault(v => v.UserId == userId)?.Value ?? 0);
    }

    public async Task<ServiceResult<ForumPost>> CreatePostAsync(
        string userId,
        long subForumId,
        string title,
        string body,
        string? imageUrl = null)
    {
        var cleanTitle = title?.Trim() ?? string.Empty;
        var cleanBody = body?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cleanTitle))
            return ServiceResult<ForumPost>.Fail("Please enter a thread title.");
        if (string.IsNullOrWhiteSpace(cleanBody))
            return ServiceResult<ForumPost>.Fail("Please write your question, tip, or story.");

        var subForumExists = await _db.ForumSubForums.AnyAsync(sf => sf.Id == subForumId);
        if (!subForumExists)
            return ServiceResult<ForumPost>.Fail("Please choose a valid sub-forum.");

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
            return ServiceResult<ForumPost>.Fail("User account not found.");

        var post = new ForumPost
        {
            SubForumId = subForumId,
            UserId = userId,
            AuthorUsername = user.Username,
            Title = cleanTitle,
            Body = cleanBody,
            ImageUrl = imageUrl?.Trim() ?? string.Empty,
            Score = 1,
            CreatedAt = DateTime.UtcNow
        };

        _db.ForumPosts.Add(post);
        await _db.SaveChangesAsync();

        // Author automatically upvotes their own thread
        _db.ForumVotes.Add(new ForumVote
        {
            PostId = post.Id,
            UserId = userId,
            Value = 1,
            UpdatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        return ServiceResult<ForumPost>.Ok(post);
    }

    public async Task<ServiceResult<ForumVoteOutcome>> VotePostAsync(string userId, long postId, int value)
    {
        if (value != 1 && value != -1)
            return ServiceResult<ForumVoteOutcome>.Fail("Invalid vote value.");

        var post = await _db.ForumPosts.FirstOrDefaultAsync(p => p.Id == postId);
        if (post is null)
            return ServiceResult<ForumVoteOutcome>.Fail("Thread not found.");

        var existing = await _db.ForumVotes
            .FirstOrDefaultAsync(v => v.PostId == postId && v.UserId == userId);

        int newUserVote;
        if (existing is null)
        {
            _db.ForumVotes.Add(new ForumVote
            {
                PostId = postId,
                UserId = userId,
                Value = value,
                UpdatedAt = DateTime.UtcNow
            });
            post.Score += value;
            newUserVote = value;
        }
        else if (existing.Value == value)
        {
            // Clicking the same arrow again removes the vote
            _db.ForumVotes.Remove(existing);
            post.Score -= value;
            newUserVote = 0;
        }
        else
        {
            // Switching from upvote to downvote (or vice versa) shifts score by 2
            post.Score += value - existing.Value;
            existing.Value = value;
            existing.UpdatedAt = DateTime.UtcNow;
            newUserVote = value;
        }

        await _db.SaveChangesAsync();
        return ServiceResult<ForumVoteOutcome>.Ok(new ForumVoteOutcome(post.Score, newUserVote));
    }

    public async Task<ServiceResult<ForumComment>> AddCommentAsync(string userId, long postId, string body)
    {
        var cleanBody = body?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cleanBody))
            return ServiceResult<ForumComment>.Fail("Comment cannot be empty.");

        var postExists = await _db.ForumPosts.AnyAsync(p => p.Id == postId);
        if (!postExists)
            return ServiceResult<ForumComment>.Fail("Thread not found.");

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null)
            return ServiceResult<ForumComment>.Fail("User account not found.");

        var comment = new ForumComment
        {
            PostId = postId,
            UserId = userId,
            AuthorUsername = user.Username,
            Body = cleanBody,
            CreatedAt = DateTime.UtcNow
        };

        _db.ForumComments.Add(comment);
        await _db.SaveChangesAsync();
        return ServiceResult<ForumComment>.Ok(comment);
    }

    public async Task<ServiceResult> DeletePostAsync(string userId, long postId, bool isAdmin)
    {
        var post = await _db.ForumPosts.FirstOrDefaultAsync(p => p.Id == postId);
        if (post is null) return ServiceResult.Fail("Thread not found.");
        if (!isAdmin && post.UserId != userId)
            return ServiceResult.Fail("You can only delete your own threads.");

        var img = post.ImageUrl;
        _db.ForumPosts.Remove(post);
        await _db.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(img))
            await _mediaUpload.DeleteImageIfLocalAsync(img);

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> DeleteCommentAsync(string userId, long commentId, bool isAdmin)
    {
        var comment = await _db.ForumComments.FirstOrDefaultAsync(c => c.Id == commentId);
        if (comment is null) return ServiceResult.Fail("Comment not found.");
        if (!isAdmin && comment.UserId != userId)
            return ServiceResult.Fail("You can only delete your own comments.");

        _db.ForumComments.Remove(comment);
        await _db.SaveChangesAsync();
        return ServiceResult.Ok();
    }
}
