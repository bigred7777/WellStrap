using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Security.Claims;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Tenancy.Production;

namespace WellheadDynamics.WellStrap.Tenancy.Access;

/// <summary>Helpers for tests of access restrictions: users who are limited, and calls made as them.</summary>
public abstract class AccessTestBase : ProductionTestBase
{
    protected AccessScope Scope => GetRequiredService<AccessScope>();

    /// <summary>Makes the user limited to exactly these assignments. Called inside a tenant.</summary>
    protected async Task LimitAsync(Guid userId, params (AccessKind Kind, Guid Id)[] assigned)
    {
        var users = GetRequiredService<IRepository<UserAccess, Guid>>();
        var rows = GetRequiredService<IRepository<UserAccessAssignment, Guid>>();
        var guids = GetRequiredService<IGuidGenerator>();
        var access = await users.FirstOrDefaultAsync(x => x.UserId == userId);
        if (access == null)
        {
            await users.InsertAsync(new UserAccess(guids.Create(), userId, CurrentTenant.Id) { IsLimited = true }, autoSave: true);
        }
        else
        {
            access.IsLimited = true;
            await users.UpdateAsync(access, autoSave: true);
        }

        await rows.DeleteAsync(x => x.UserId == userId, autoSave: true);
        await rows.InsertManyAsync(
            assigned.Select(x => new UserAccessAssignment(guids.Create(), userId, x.Kind, x.Id, CurrentTenant.Id)).ToList(), autoSave: true);
    }

    /// <summary>Runs the call as the user: the current user is them for its duration.</summary>
    protected async Task<T> AsUserAsync<T>(Guid userId, Func<Task<T>> call)
    {
        var claims = new List<Claim> { new(AbpClaimTypes.UserId, userId.ToString()), new(AbpClaimTypes.UserName, "limited") };
        if (CurrentTenant.Id != null)
        {
            claims.Add(new Claim(AbpClaimTypes.TenantId, CurrentTenant.Id.Value.ToString()));
        }

        using (GetRequiredService<ICurrentPrincipalAccessor>().Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))))
        {
            return await call();
        }
    }

    protected Task AsUserAsync(Guid userId, Func<Task> call) => AsUserAsync(userId, async () =>
    {
        await call();
        return true;
    });
}
