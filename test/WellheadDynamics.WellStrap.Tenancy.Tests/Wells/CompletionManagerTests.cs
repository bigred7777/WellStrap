using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells;

public class CompletionManagerTests : WellsTestBase
{
    private CompletionManager Manager => GetRequiredService<CompletionManager>();
    private IRepository<Completion, Guid> Completions => GetRequiredService<IRepository<Completion, Guid>>();
    private IListsAppService Lists => GetRequiredService<IListsAppService>();
    private IBatteriesAppService Batteries => GetRequiredService<IBatteriesAppService>();

    [Fact]
    public async Task New_completion_takes_the_next_number_in_its_wellbore()
    {
        var tenant = await NewTenantAsync("cm-number");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, first) = await AddWellAsync(b, "1");
            first.Number.ShouldBe(1);

            var second = await Manager.CreateAsync(well, first.WellboreId, "Upper", new DateOnly(2025, 1, 1), b.ActiveValues);
            second.Number.ShouldBe(2);
            second.Name.ShouldBe("Upper");
            second.Assignments.Single().StatusId.ShouldBe(b.Active);
        });
    }

    [Fact]
    public async Task Foreman_id_given_as_route_is_refused()
    {
        var tenant = await NewTenantAsync("cm-kind");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (_, completion) = await AddWellAsync(b, "1");
            var ex = await Should.ThrowAsync<BusinessException>(() => Manager.RecordChangeAsync(
                completion, new DateOnly(2025, 1, 1), new AssignmentValues(b.Active, RouteId: b.ForemanId)));
            ex.Code.ShouldBe("WellStrap:Completions:WrongListKind");
        });
    }

    [Fact]
    public async Task Unknown_status_is_refused()
    {
        var tenant = await NewTenantAsync("cm-unknown");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (_, completion) = await AddWellAsync(b, "1");
            var ex = await Should.ThrowAsync<BusinessException>(() => Manager.RecordChangeAsync(
                completion, new DateOnly(2025, 1, 1), new AssignmentValues(Guid.NewGuid())));
            ex.Code.ShouldBe("WellStrap:Completions:UnknownReference");
        });
    }

    [Fact]
    public async Task Inactive_status_is_refused_for_a_new_change()
    {
        var tenant = await NewTenantAsync("cm-inactive");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (_, completion) = await AddWellAsync(b, "1");
            await Lists.UpdateStatusAsync(b.ShutIn, new SaveCompletionStatusDto { Code = "SI", Name = "Shut-in", IsActive = false });

            var ex = await Should.ThrowAsync<BusinessException>(() => Manager.RecordChangeAsync(
                completion, new DateOnly(2025, 1, 1), new AssignmentValues(b.ShutIn)));
            ex.Code.ShouldBe("WellStrap:Completions:InactiveReference");
        });
    }

    [Fact]
    public async Task Correction_may_keep_an_entry_that_became_inactive()
    {
        var tenant = await NewTenantAsync("cm-correct");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (_, completion) = await AddWellAsync(b, "1");
            await Lists.UpdateItemAsync(b.ForemanId, new SaveListItemDto { Kind = ListKind.Foreman, Name = "Dana Ortiz", IsActive = false });

            var entry = completion.Assignments.Single();
            await Manager.CorrectAsync(completion, entry.Id, entry.EffectiveDate, b.ActiveValues with { Comments = "typo fixed" });
            entry.ForemanId.ShouldBe(b.ForemanId);
            entry.Comments.ShouldBe("typo fixed");
        });
    }

    [Fact]
    public async Task Status_in_use_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("cm-statususe");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            (await Should.ThrowAsync<BusinessException>(() => Lists.DeleteStatusAsync(b.Active)))
                .Code.ShouldBe("WellStrap:Lists:InUse");
            (await Should.ThrowAsync<BusinessException>(() => Lists.DeleteItemAsync(b.ForemanId)))
                .Code.ShouldBe("WellStrap:Lists:InUse");
            await Lists.DeleteStatusAsync(b.ShutIn);
            await Lists.DeleteItemAsync(b.Foreman2Id);
        });
    }

    [Fact]
    public async Task Battery_in_use_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("cm-batuse");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            (await Should.ThrowAsync<BusinessException>(() => Batteries.DeleteAsync(b.BatteryId)))
                .Code.ShouldBe("WellStrap:Batteries:InUse");
            await Batteries.DeleteAsync(b.Battery2Id);
        });
    }

    [Fact]
    public async Task The_only_completion_of_a_wellbore_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("cm-last");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, first) = await AddWellAsync(b, "1");
            (await Should.ThrowAsync<BusinessException>(() => Manager.DeleteAsync(first)))
                .Code.ShouldBe("WellStrap:Completions:LastCompletion");

            var second = await Manager.CreateAsync(well, first.WellboreId, null, new DateOnly(2025, 1, 1), b.ActiveValues);
            await Completions.InsertAsync(second, autoSave: true);
            await Manager.DeleteAsync(first);
        });
    }
}
