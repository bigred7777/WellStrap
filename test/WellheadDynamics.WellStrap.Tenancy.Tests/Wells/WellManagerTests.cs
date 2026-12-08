using System;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells;

public class WellManagerTests : WellsTestBase
{
    private WellManager Manager => GetRequiredService<WellManager>();
    private IRepository<Well, Guid> Wells => GetRequiredService<IRepository<Well, Guid>>();
    private IOperatorsAppService Operators => GetRequiredService<IOperatorsAppService>();
    private ILeasesAppService Leases => GetRequiredService<ILeasesAppService>();

    private async Task<(Guid a, Guid b)> TwoLeasesAsync()
    {
        var op = await Operators.CreateAsync(new SaveOperatorDto { Name = "One" });
        var a = await Leases.CreateAsync(new SaveLeaseDto { OperatorId = op.Id, Name = "A" });
        var b = await Leases.CreateAsync(new SaveLeaseDto { OperatorId = op.Id, Name = "B" });
        return (a.Id, b.Id);
    }

    private async Task AddAsync(Guid leaseId, string number, string? api)
    {
        await Wells.InsertAsync(await Manager.CreateAsync(leaseId, number, api), autoSave: true);
    }

    [Fact]
    public async Task Duplicate_well_number_on_the_same_lease_is_refused()
    {
        var tenant = await NewTenantAsync("wm-dup");
        await InTenantAsync(tenant, async () =>
        {
            var (a, _) = await TwoLeasesAsync();
            await AddAsync(a, "12h", null);
            var ex = await Should.ThrowAsync<BusinessException>(() => Manager.CreateAsync(a, "12H", null));
            ex.Code.ShouldBe("WellStrap:Wells:DuplicateWellNumber");
        });
    }

    [Fact]
    public async Task Same_well_number_on_another_lease_is_allowed()
    {
        var tenant = await NewTenantAsync("wm-other");
        await InTenantAsync(tenant, async () =>
        {
            var (a, b) = await TwoLeasesAsync();
            await AddAsync(a, "1", null);
            await AddAsync(b, "1", null);
            (await Wells.GetCountAsync()).ShouldBe(2);
        });
    }

    [Fact]
    public async Task Api_numbers_that_share_their_first_ten_digits_are_the_same_well()
    {
        var tenant = await NewTenantAsync("wm-api");
        await InTenantAsync(tenant, async () =>
        {
            var (a, b) = await TwoLeasesAsync();
            await AddAsync(a, "1", "42-501-12345");
            var ex = await Should.ThrowAsync<BusinessException>(() => Manager.CreateAsync(b, "7", "425011234500"));
            ex.Code.ShouldBe("WellStrap:Wells:DuplicateApiNumber");
        });
    }

    [Fact]
    public async Task Two_wells_without_an_api_number_are_allowed()
    {
        var tenant = await NewTenantAsync("wm-noapi");
        await InTenantAsync(tenant, async () =>
        {
            var (a, _) = await TwoLeasesAsync();
            await AddAsync(a, "1", null);
            await AddAsync(a, "2", "");
            (await Wells.GetCountAsync()).ShouldBe(2);
        });
    }

    [Fact]
    public async Task Lease_with_a_well_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("wm-lease");
        await InTenantAsync(tenant, async () =>
        {
            var (a, b) = await TwoLeasesAsync();
            await AddAsync(a, "1", null);
            var ex = await Should.ThrowAsync<BusinessException>(() => Leases.DeleteAsync(a));
            ex.Code.ShouldBe("WellStrap:Leases:HasWells");
            await Leases.DeleteAsync(b);
            (await Leases.GetAsync(a)).WellCount.ShouldBe(1);
        });
    }

    [Fact]
    public async Task Well_on_an_unknown_lease_is_refused()
    {
        var tenant = await NewTenantAsync("wm-nolease");
        await InTenantAsync(tenant, async () =>
        {
            var ex = await Should.ThrowAsync<BusinessException>(() => Manager.CreateAsync(Guid.NewGuid(), "1", null));
            ex.Code.ShouldBe("WellStrap:Wells:LeaseNotFound");
        });
    }
}
