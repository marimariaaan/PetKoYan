using PetKoYan.Models;
using PetKoYan.Models.Dtos;

namespace PetKoYan.Services.Contracts;

public sealed record SubForumSummary(
    ForumSubForum SubForum,
    int MemberCount,
    int PostCount,
    bool IsJoined);

public sealed record ForumPostCard(
    ForumPost Post,
    string SubForumSlug,
    string SubForumName,
    string SubForumEmoji,
    int CommentCount,
    int CurrentUserVote);

public sealed record ForumVoteOutcome(int NewScore, int UserVote);

public interface IForumService
{
    Task<List<SubForumSummary>> GetSubForumsAsync(string userId);
    Task<ServiceResult<bool>> ToggleMembershipAsync(string userId, long subForumId);

    Task<List<ForumPostCard>> GetPostsAsync(
        string userId,
        string? subForumSlug = null,
        bool joinedOnly = false,
        string sort = "hot",
        string? searchQuery = null);

    Task<ForumPostCard?> GetPostDetailAsync(string userId, long postId);

    Task<ServiceResult<ForumPost>> CreatePostAsync(
        string userId,
        long subForumId,
        string title,
        string body,
        string? imageUrl = null);

    Task<ServiceResult<ForumVoteOutcome>> VotePostAsync(string userId, long postId, int value);
    Task<ServiceResult<ForumComment>> AddCommentAsync(string userId, long postId, string body);
    Task<ServiceResult> DeletePostAsync(string userId, long postId, bool isAdmin);
    Task<ServiceResult> DeleteCommentAsync(string userId, long commentId, bool isAdmin);
}
