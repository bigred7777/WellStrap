using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.TenantManagement;
using WellheadDynamics.WellStrap.Tenants;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy;

public class TenantAdminAppServiceTests : WellStrapTenancyTestBase
{
    private ITenantAdminAppService Service => GetRequiredService<ITenantAdminAppService>();
    private IIdentityUserRepository Users => GetRequiredService<IIdentityUserRepository>();
    private ITenantRepository TenantRepository => GetRequiredService<ITenantRepository>();
    private ITenantProfileRepository Profiles => GetRequiredService<ITenantProfileRepository>();
    private ITenantStore TenantStore => GetRequiredService<ITenantStore>();

    [Fact]
    public async Task Creating_a_shared_tenant_seeds_its_admin_in_the_host_database()
    {
        var dto = await Service.CreateAsync(new CreateTenantDto {
            Name = "shared1", Tier = TenantTier.Shared,
            AdminEmailAddress = "admin@shared1.test", AdminPassword = "1q2w3E*" });

        dto.Tier.ShouldBe(TenantTier.Shared);
        dto.IsActive.ShouldBeTrue();
        dto.MaskedConnectionString.ShouldBe("");
        using (CurrentTenant.Change(dto.Id))
        {
            (await Users.FindByNormalizedEmailAsync("ADMIN@SHARED1.TEST")).ShouldNotBeNull();
        }
    }

    [Fact]
    public async Task Creating_a_dedicated_tenant_creates_and_seeds_its_own_database()
    {
        var cs = Databases.NewTenantConnectionString("ded1");
        var dto = await Service.CreateAsync(new CreateTenantDto {
            Name = "ded1", Tier = TenantTier.Dedicated, ConnectionString = cs,
            AdminEmailAddress = "admin@ded1.test", AdminPassword = "1q2w3E*" });

        dto.Tier.ShouldBe(TenantTier.Dedicated);
        Databases.FileExists("ded1").ShouldBeTrue();
        using (CurrentTenant.Change(dto.Id))
        {
            (await Users.FindByNormalizedEmailAsync("ADMIN@DED1.TEST")).ShouldNotBeNull();
        }
    }

    [Fact]
    public async Task Dedicated_without_a_connection_string_is_rejected()
        => (await Should.ThrowAsync<BusinessException>(() => Service.CreateAsync(new CreateTenantDto {
               Name = "x", Tier = TenantTier.Dedicated,
               AdminEmailAddress = "a@x.test", AdminPassword = "1q2w3E*" })))
           .Code.ShouldBe("WellStrap:Tenant:ConnectionStringRequired");

    [Fact]
    public async Task Shared_with_a_connection_string_is_rejected()
        => (await Should.ThrowAsync<BusinessException>(() => Service.CreateAsync(new CreateTenantDto {
               Name = "y", Tier = TenantTier.Shared, ConnectionString = Databases.NewTenantConnectionString("y"),
               AdminEmailAddress = "a@y.test", AdminPassword = "1q2w3E*" })))
           .Code.ShouldBe("WellStrap:Tenant:ConnectionStringNotAllowed");

    [Fact] // Review Focus 1
    public async Task Unreachable_connection_string_fails_and_leaves_no_tenant()
    {
        var ex = await Should.ThrowAsync<BusinessException>(() => Service.CreateAsync(new CreateTenantDto {
            Name = "ghost", Tier = TenantTier.Dedicated, ConnectionString = Databases.UnreachableConnectionString,
            AdminEmailAddress = "a@ghost.test", AdminPassword = "1q2w3E*" }));

        ex.Code.ShouldBe("WellStrap:Tenant:ConnectionFailed");
        (await TenantRepository.FindByNameAsync("GHOST")).ShouldBeNull();
    }

    [Fact] // Review Focus 1
    public async Task Provisioning_failure_removes_the_tenant_and_profile()
    {
        FailNextMigration();
        var ex = await Should.ThrowAsync<BusinessException>(() => Service.CreateAsync(new CreateTenantDto {
            Name = "half", Tier = TenantTier.Dedicated, ConnectionString = Databases.NewTenantConnectionString("half"),
            AdminEmailAddress = "a@half.test", AdminPassword = "1q2w3E*" }));

        ex.Code.ShouldBe("WellStrap:Tenant:ProvisioningFailed");
        (await TenantRepository.FindByNameAsync("HALF")).ShouldBeNull();
        (await Profiles.GetCountAsync()).ShouldBe(await TenantRepository.GetCountAsync());
    }

    [Fact] // Review Focus 4
    public async Task List_never_returns_a_password()
    {
        var dto = await Service.CreateAsync(new CreateTenantDto {
            Name = "ded2", Tier = TenantTier.Dedicated,
            ConnectionString = Databases.NewTenantConnectionString("ded2"),
            AdminEmailAddress = "a@ded2.test", AdminPassword = "1q2w3E*" });
        await Service.UpdateConnectionStringAsync(dto.Id, new UpdateConnectionStringDto {
            ConnectionString = "Server=db1;Database=ded2;User Id=ws;Password=s3cret" });

        var row = (await Service.GetListAsync()).Items.Single(t => t.Name == "ded2");
        row.MaskedConnectionString.ShouldNotContain("s3cret");
        row.MaskedConnectionString.ShouldContain("****");
        row.MaskedConnectionString.ShouldContain("db1");
    }

    [Fact]
    public async Task Deactivate_then_activate_round_trips()
    {
        var dto = await Service.CreateAsync(new CreateTenantDto { Name = "onoff", Tier = TenantTier.Shared,
            AdminEmailAddress = "a@onoff.test", AdminPassword = "1q2w3E*" });

        await Service.DeactivateAsync(dto.Id);
        (await TenantStore.FindAsync(dto.Id))!.IsActive.ShouldBeFalse();
        (await Service.GetListAsync()).Items.Single(t => t.Id == dto.Id).IsActive.ShouldBeFalse();

        await Service.ActivateAsync(dto.Id);
        (await TenantStore.FindAsync(dto.Id))!.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Update_connection_string_tests_it_first()
    {
        var dto = await Service.CreateAsync(new CreateTenantDto { Name = "rot", Tier = TenantTier.Dedicated,
            ConnectionString = Databases.NewTenantConnectionString("rot"),
            AdminEmailAddress = "a@rot.test", AdminPassword = "1q2w3E*" });

        (await Should.ThrowAsync<BusinessException>(() => Service.UpdateConnectionStringAsync(dto.Id,
            new UpdateConnectionStringDto { ConnectionString = Databases.UnreachableConnectionString })))
            .Code.ShouldBe("WellStrap:Tenant:ConnectionFailed");
    }

    [Fact]
    public async Task Update_connection_string_is_refused_for_a_shared_tenant()
    {
        var dto = await Service.CreateAsync(new CreateTenantDto { Name = "nocs", Tier = TenantTier.Shared,
            AdminEmailAddress = "a@nocs.test", AdminPassword = "1q2w3E*" });

        (await Should.ThrowAsync<BusinessException>(() => Service.UpdateConnectionStringAsync(dto.Id,
            new UpdateConnectionStringDto { ConnectionString = Databases.NewTenantConnectionString("nocs") })))
            .Code.ShouldBe("WellStrap:Tenant:ConnectionStringNotAllowed");
    }

    [Fact]
    public async Task Test_connection_reports_failure_without_throwing()
    {
        var result = await Service.TestConnectionAsync(new TestConnectionDto {
            ConnectionString = Databases.UnreachableConnectionString });

        result.Succeeded.ShouldBeFalse();
        result.Error.ShouldBe("cannot open");
    }

    [Fact]
    public async Task Duplicate_tenant_name_is_rejected_and_leaves_one_tenant()
    {
        await Service.CreateAsync(new CreateTenantDto { Name = "dup", Tier = TenantTier.Shared,
            AdminEmailAddress = "a@dup.test", AdminPassword = "1q2w3E*" });

        await Should.ThrowAsync<BusinessException>(() => Service.CreateAsync(new CreateTenantDto {
            Name = "dup", Tier = TenantTier.Shared,
            AdminEmailAddress = "b@dup.test", AdminPassword = "1q2w3E*" }));

        (await Service.GetListAsync()).Items.Count(t => t.Name == "dup").ShouldBe(1);
    }

    [Theory]
    [InlineData("Acme Oil")]
    [InlineData("UPPER")]
    [InlineData("-lead")]
    [InlineData("dot.name")]
    public async Task Tenant_name_must_be_usable_as_a_subdomain(string name)
    {
        await Should.ThrowAsync<Volo.Abp.Validation.AbpValidationException>(() => Service.CreateAsync(
            new CreateTenantDto { Name = name, Tier = TenantTier.Shared,
                AdminEmailAddress = "a@b.test", AdminPassword = "1q2w3E*" }));

        (await Service.GetListAsync()).Items.ShouldBeEmpty();
    }
}
