using Microsoft.AspNetCore.Mvc;
using PetKoYan.Models;

namespace PetKoYan.Controllers;

/// <summary>
/// Handles the public landing flow: Cover page (<c>/</c>), Loading transition (<c>/Home/Loading</c>),
/// and the fallback Error page (<c>/Home/Error</c>).
/// </summary>
public class HomeController : AppControllerBase
{
    /// <summary>GET / — Renders the PetKo'Yan! opening cover page.</summary>
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }

    /// <summary>
    /// GET /Home/Loading — Renders the animated loading cloud splash screen,
    /// then redirects to the user's workspace if already logged in, or to <c>/Auth</c>.
    /// </summary>
    [HttpGet]
    public IActionResult Loading()
    {
        string nextUrl;
        if (User.Identity?.IsAuthenticated == true)
        {
            nextUrl = User.IsInRole(nameof(UserRole.Admin))
                ? Url.Action("Index", "Directory") ?? "/Directory"
                : Url.Action("Index", "Dashboard") ?? "/Dashboard";
        }
        else
        {
            nextUrl = Url.Action("Index", "Auth") ?? "/Auth";
        }

        ViewBag.NextUrl = nextUrl;
        return View();
    }

    /// <summary>GET /Home/Error — Friendly fallback error page.</summary>
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View();
    }
}
