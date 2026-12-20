using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models.ViewModels;
using PetKoYan.Services.Contracts;

namespace PetKoYan.Controllers;

/// <summary>
/// Powers The Furparent Forum (Reddit-Style Tambayan) (<c>/Forum</c>):
/// joinable sub-forums by breed, local area, or topic; thread creation; upvote/downvote ranking; and comments.
/// </summary>
[Authorize]
public class ForumController : AppControllerBase
{
    private readonly IAuthService _authService;
    private readonly IForumService _forumService;
    private readonly IMediaUploadService _mediaUpload;

    public ForumController(
        IAuthService authService,
        IForumService forumService,
        IMediaUploadService mediaUpload)
    {
        _authService = authService;
        _forumService = forumService;
        _mediaUpload = mediaUpload;
    }

    /// <summary>GET /Forum?sub=all&amp;joined=false&amp;sort=hot&amp;q=</summary>
    [HttpGet]
    public async Task<IActionResult> Index(
        string? sub = "all",
        bool joined = false,
        string sort = "hot",
        string? q = null)
    {
        var user = await PopulateAppShellAsync(_authService, "forum");
        if (user is null) return RedirectToAction("Index", "Auth");

        var activeSlug = string.IsNullOrWhiteSpace(sub) ? "all" : sub.Trim().ToLowerInvariant();
        var activeSort = sort is "top" or "new" ? sort : "hot";

        var subForums = await _forumService.GetSubForumsAsync(CurrentUserId);
        var posts = await _forumService.GetPostsAsync(CurrentUserId, activeSlug, joined, activeSort, q);

        var vm = new ForumIndexViewModel
        {
            SubForums = subForums,
            Posts = posts,
            ActiveSlug = activeSlug,
            JoinedOnly = joined && activeSlug == "all",
            Sort = activeSort,
            SearchQuery = q?.Trim() ?? string.Empty,
            CurrentUserId = CurrentUserId,
            IsAdmin = IsAdmin
        };

        return View(vm);
    }

    /// <summary>GET /Forum/Thread/123 — Opens a single discussion thread and all comments.</summary>
    [HttpGet]
    public async Task<IActionResult> Thread(long id)
    {
        var user = await PopulateAppShellAsync(_authService, "forum");
        if (user is null) return RedirectToAction("Index", "Auth");

        var thread = await _forumService.GetPostDetailAsync(CurrentUserId, id);
        if (thread is null)
        {
            SetToast("error", "That Pawrent Board thread could not be found.");
            return RedirectToAction(nameof(Index));
        }

        var subForums = await _forumService.GetSubForumsAsync(CurrentUserId);
        var vm = new ForumThreadViewModel
        {
            Thread = thread,
            SubForums = subForums,
            CurrentUserId = CurrentUserId,
            IsAdmin = IsAdmin
        };

        return View(vm);
    }

    /// <summary>POST /Forum/ToggleJoin — Joins or leaves a sub-forum community.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleJoin(long subForumId, string? returnSub = "all")
    {
        var result = await _forumService.ToggleMembershipAsync(CurrentUserId, subForumId);
        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not update community membership.");
        }
        else
        {
            SetToast("info", result.Data ? "Joined sub-forum!" : "Left sub-forum.");
        }

        return RedirectToAction(nameof(Index), new { sub = returnSub });
    }

    /// <summary>POST /Forum/CreatePost — Creates a new thread with optional photo upload.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePost(
        long subForumId,
        string? title,
        string? body,
        IFormFile? photo)
    {
        string? uploadedUrl = null;
        if (photo is not null && photo.Length > 0)
        {
            var upload = await _mediaUpload.SaveImageAsync(photo);
            if (!upload.Succeeded)
            {
                SetToast("error", upload.ErrorMessage ?? "Image upload failed.");
                return RedirectToAction(nameof(Index));
            }
            uploadedUrl = upload.Data;
        }

        var result = await _forumService.CreatePostAsync(CurrentUserId, subForumId, title ?? string.Empty, body ?? string.Empty, uploadedUrl);
        if (!result.Succeeded || result.Data is null)
        {
            if (uploadedUrl is not null) await _mediaUpload.DeleteImageIfLocalAsync(uploadedUrl);
            SetToast("error", result.ErrorMessage ?? "Could not publish thread.");
            return RedirectToAction(nameof(Index));
        }

        SetToast("success", "Thread posted to Pawrent Board!");
        return RedirectToAction(nameof(Thread), new { id = result.Data.Id });
    }

    /// <summary>POST /Forum/Vote — Upvotes (+1) or downvotes (-1) a thread (supports AJAX or standard POST).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Vote(long postId, int value, string? returnUrl = null)
    {
        var isAjax = string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
        var result = await _forumService.VotePostAsync(CurrentUserId, postId, value);

        if (!result.Succeeded || result.Data is null)
        {
            if (isAjax) return BadRequest(new { ok = false, error = result.ErrorMessage ?? "Vote failed." });
            SetToast("error", result.ErrorMessage ?? "Vote failed.");
            return RedirectToAction(nameof(Index));
        }

        if (isAjax)
        {
            return Ok(new { ok = true, score = result.Data.NewScore, userVote = result.Data.UserVote });
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }

    /// <summary>POST /Forum/AddComment — Adds a comment reply to a thread.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(long postId, string? body)
    {
        var result = await _forumService.AddCommentAsync(CurrentUserId, postId, body ?? string.Empty);
        if (!result.Succeeded)
        {
            SetToast("error", result.ErrorMessage ?? "Could not add comment.");
        }
        else
        {
            SetToast("success", "Reply posted!");
        }

        return RedirectToAction(nameof(Thread), new { id = postId });
    }

    /// <summary>POST /Forum/DeletePost — Deletes a thread owned by the user (or by Admin).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePost(long postId)
    {
        var result = await _forumService.DeletePostAsync(CurrentUserId, postId, IsAdmin);
        SetToast(result.Succeeded ? "info" : "error", result.Succeeded ? "Thread deleted." : (result.ErrorMessage ?? "Could not delete thread."));
        return RedirectToAction(nameof(Index));
    }

    /// <summary>POST /Forum/DeleteComment — Deletes a comment owned by the user (or by Admin).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(long commentId, long postId)
    {
        var result = await _forumService.DeleteCommentAsync(CurrentUserId, commentId, IsAdmin);
        SetToast(result.Succeeded ? "info" : "error", result.Succeeded ? "Comment deleted." : (result.ErrorMessage ?? "Could not delete comment."));
        return RedirectToAction(nameof(Thread), new { id = postId });
    }
}
