using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.PermissionManagement;
using Volo.Abp.SettingManagement;
using Volo.Abp.Uow;
using WellheadDynamics.WellStrap.Settings;

namespace WellheadDynamics.WellStrap.Identity;

/// <summary>
/// Gives a tenant its starter roles, once. A role the tenant already has under the same name, however
/// it is capitalised, is left exactly as it is; and once a tenant has been offered the roles they are
/// never added again, so one it deletes stays deleted.
/// </summary>
public class StarterRolesDataSeedContributor : IDataSeedContributor, ITransientDependency
{
    private const string Offered = "true";

    private readonly IdentityRoleManager _roleManager;
    private readonly IIdentityRoleRepository _roles;
    private readonly IPermissionManager _permissions;
    private readonly ISettingManager _settings;
    private readonly ILookupNormalizer _normalizer;
    private readonly IGuidGenerator _guids;
    private readonly ICurrentTenant _currentTenant;

    public StarterRolesDataSeedContributor(
        IdentityRoleManager roleManager,
        IIdentityRoleRepository roles,
        IPermissionManager permissions,
        ISettingManager settings,
        ILookupNormalizer normalizer,
        IGuidGenerator guids,
        ICurrentTenant currentTenant)
    {
        _roleManager = roleManager;
        _roles = roles;
        _permissions = permissions;
        _settings = settings;
        _normalizer = normalizer;
        _guids = guids;
        _currentTenant = currentTenant;
    }

    [UnitOfWork]
    public virtual async Task SeedAsync(DataSeedContext context)
    {
        // The host has no wells; these are roles for the people of a tenant.
        if (context.TenantId is not { } tenantId)
        {
            return;
        }

        using (_currentTenant.Change(tenantId))
        {
            if (await _settings.GetOrNullForTenantAsync(WellStrapSettings.StarterRolesOffered, tenantId, fallback: false) == Offered)
            {
                return;
            }

            foreach (var starter in StarterRoles.All)
            {
                if (await _roles.FindByNormalizedNameAsync(_normalizer.NormalizeName(starter.Name)) != null)
                {
                    continue;
                }

                var role = new Volo.Abp.Identity.IdentityRole(_guids.Create(), starter.Name, tenantId) { IsPublic = true };
                (await _roleManager.CreateAsync(role)).CheckErrors();
                foreach (var permission in starter.Permissions)
                {
                    await _permissions.SetForRoleAsync(starter.Name, permission, true);
                }
            }

            await _settings.SetForTenantAsync(tenantId, WellStrapSettings.StarterRolesOffered, Offered);
        }
    }
}
