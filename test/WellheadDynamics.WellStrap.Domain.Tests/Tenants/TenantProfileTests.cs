using System;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenants;

public class TenantProfileTests
{
    [Fact]
    public void New_profile_is_active_and_can_be_deactivated()
    {
        var p = new TenantProfile(Guid.NewGuid(), TenantTier.Dedicated);
        p.IsActive.ShouldBeTrue();
        p.Deactivate();
        p.IsActive.ShouldBeFalse();
        p.Tier.ShouldBe(TenantTier.Dedicated);
    }

    [Fact]
    public void Profile_id_is_the_tenant_id()
    {
        var tenantId = Guid.NewGuid();
        new TenantProfile(tenantId, TenantTier.Shared).Id.ShouldBe(tenantId);
    }

    [Fact]
    public void Deactivated_profile_can_be_reactivated()
    {
        var p = new TenantProfile(Guid.NewGuid(), TenantTier.Shared);
        p.Deactivate();
        p.Activate();
        p.IsActive.ShouldBeTrue();
    }
}
