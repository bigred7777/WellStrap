using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WellheadDynamics.WellStrap.Pages.Account;

/// <summary>
/// Replaces ABP's registration page. WellStrap users are created by their
/// tenant's administrator, so the page does not exist.
/// </summary>
public class RegisterDisabledModel : PageModel
{
    public IActionResult OnGet() => NotFound();

    public IActionResult OnPost() => NotFound();
}
