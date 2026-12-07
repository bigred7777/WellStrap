using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp.Account.Web.Pages.Account;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Validation;

namespace WellheadDynamics.WellStrap.Pages.Account;

/// <summary>
/// ABP's reset-password logic, except that a link for a user who does not
/// exist is reported as an invalid link, exactly like a bad token. The page
/// then neither shows an error screen nor reveals whether the user exists.
/// </summary>
public class WellStrapResetPasswordModel : ResetPasswordModel
{
    public override async Task<IActionResult> OnGetAsync()
    {
        try
        {
            return await base.OnGetAsync();
        }
        catch (EntityNotFoundException)
        {
            return InvalidLink();
        }
        catch (AbpValidationException)
        {
            return InvalidLink();
        }
    }

    public override async Task<IActionResult> OnPostAsync()
    {
        try
        {
            return await base.OnPostAsync();
        }
        catch (EntityNotFoundException)
        {
            return InvalidLink();
        }
    }

    private IActionResult InvalidLink()
    {
        ModelState.Clear();
        InvalidToken = true;
        return Page();
    }
}
