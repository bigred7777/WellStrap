using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Validation;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells;

public class WellListTests : WellsTestBase
{
    private IWellsAppService Wells => GetRequiredService<IWellsAppService>();
    private CompletionManager Completions => GetRequiredService<CompletionManager>();
    private IRepository<Completion, Guid> CompletionRepository => GetRequiredService<IRepository<Completion, Guid>>();

    private async Task<List<WellListItemDto>> ListAsync(WellListInput? input = null)
    {
        return (await Wells.GetListAsync(input ?? new WellListInput())).Items.ToList();
    }

    [Fact]
    public async Task One_row_per_well_even_with_two_completions()
    {
        var tenant = await NewTenantAsync("wl-two");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, first) = await AddWellAsync(b, "1");
            var second = await Completions.CreateAsync(well, first.WellboreId, "Upper", new DateOnly(2025, 1, 1),
                new AssignmentValues(b.ShutIn, RouteId: b.Route2Id));
            await CompletionRepository.InsertAsync(second, autoSave: true);

            var row = (await ListAsync()).Single();
            row.CompletionCount.ShouldBe(2);
            row.StatusCode.ShouldBe("A");
            row.RouteName.ShouldBe("Route A");
            row.LeaseName.ShouldBe("Arroyo State");
            row.OperatorName.ShouldBe("Juniper Basin Oil");
            row.BatteryName.ShouldBe("Arroyo Central");
            row.ForemanName.ShouldBe("Dana Ortiz");
            row.LiftTypeName.ShouldBe("Rod pump");
            row.ClassName.ShouldBe("Oil");
        });
    }

    [Fact]
    public async Task Row_shows_the_current_assignment_not_an_older_one()
    {
        var tenant = await NewTenantAsync("wl-current");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (_, completion) = await AddWellAsync(b, "1");
            await Completions.RecordChangeAsync(completion, new DateOnly(2025, 6, 1), new AssignmentValues(b.ShutIn));
            await Completions.RecordChangeAsync(completion, new DateOnly(2024, 6, 1), new AssignmentValues(b.Active, b.Injection));
            await CompletionRepository.UpdateAsync(completion, autoSave: true);

            var row = (await ListAsync()).Single();
            row.StatusName.ShouldBe("Shut-in");
            row.ClassName.ShouldBeNull();
            (await ListAsync(new WellListInput { StatusId = b.Active })).ShouldBeEmpty();
            (await ListAsync(new WellListInput { StatusId = b.ShutIn })).Count.ShouldBe(1);
        });
    }

    [Fact]
    public async Task Filter_matches_lease_well_number_or_api_with_or_without_dashes()
    {
        var tenant = await NewTenantAsync("wl-filter");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "14H", api: "3001591234");
            await AddWellAsync(b, "2", api: "3002588888", leaseId: b.Lease2Id);

            (await ListAsync(new WellListInput { Filter = "arroyo" })).Single().WellNumber.ShouldBe("14H");
            (await ListAsync(new WellListInput { Filter = "14h" })).Single().WellNumber.ShouldBe("14H");
            (await ListAsync(new WellListInput { Filter = "30-015-91234" })).Single().WellNumber.ShouldBe("14H");
            (await ListAsync(new WellListInput { Filter = "3002588888" })).Single().WellNumber.ShouldBe("2");
            (await ListAsync(new WellListInput { Filter = "nothing like this" })).ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Percent_and_underscore_in_the_filter_are_literal()
    {
        var tenant = await NewTenantAsync("wl-literal");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var leases = GetRequiredService<ILeasesAppService>();
            var odd = await leases.CreateAsync(new SaveLeaseDto { OperatorId = b.OperatorId, Name = "50%_Draw [A]" });
            await AddWellAsync(b, "1", leaseId: odd.Id);
            await AddWellAsync(b, "2");

            (await ListAsync(new WellListInput { Filter = "50%_" })).Single().LeaseName.ShouldBe("50%_Draw [A]");
            (await ListAsync(new WellListInput { Filter = "[A]" })).Single().LeaseName.ShouldBe("50%_Draw [A]");
            (await ListAsync(new WellListInput { Filter = "5___Draw" })).ShouldBeEmpty();
            (await ListAsync(new WellListInput { Filter = "%" })).Count.ShouldBe(1);
        });
    }

    [Fact]
    public async Task All_filters_must_be_met_by_the_same_completion()
    {
        var tenant = await NewTenantAsync("wl-same");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, first) = await AddWellAsync(b, "1", new AssignmentValues(b.Active, RouteId: b.RouteId));
            var second = await Completions.CreateAsync(well, first.WellboreId, null, new DateOnly(2025, 1, 1),
                new AssignmentValues(b.ShutIn, RouteId: b.Route2Id));
            await CompletionRepository.InsertAsync(second, autoSave: true);

            (await ListAsync(new WellListInput { StatusId = b.ShutIn, RouteId = b.RouteId })).ShouldBeEmpty();
            (await ListAsync(new WellListInput { StatusId = b.Active, RouteId = b.RouteId })).Count.ShouldBe(1);
        });
    }

    [Fact]
    public async Task A_well_matches_when_its_second_completion_matches()
    {
        var tenant = await NewTenantAsync("wl-second");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, first) = await AddWellAsync(b, "1", new AssignmentValues(b.Active, RouteId: b.RouteId));
            var second = await Completions.CreateAsync(well, first.WellboreId, null, new DateOnly(2025, 1, 1),
                new AssignmentValues(b.ShutIn, RouteId: b.Route2Id));
            await CompletionRepository.InsertAsync(second, autoSave: true);
            await AddWellAsync(b, "2", new AssignmentValues(b.Active, RouteId: b.RouteId));

            var rows = await ListAsync(new WellListInput { StatusId = b.ShutIn, RouteId = b.Route2Id });
            rows.Single().WellNumber.ShouldBe("1");
            rows.Single().StatusCode.ShouldBe("A");
        });
    }

    [Fact]
    public async Task Paging_through_a_sort_with_ties_returns_every_well_exactly_once()
    {
        var tenant = await NewTenantAsync("wl-paging");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            for (var i = 1; i <= 23; i++)
            {
                await AddWellAsync(b, i.ToString("00"), new AssignmentValues(i % 3 == 0 ? b.ShutIn : b.Active),
                    leaseId: i % 2 == 0 ? b.LeaseId : b.Lease2Id);
            }

            foreach (var sorting in new[] { "statusName", "statusName desc", "state", "operatorName desc", null })
            {
                var seen = new List<Guid>();
                for (var skip = 0; skip < 23; skip += 5)
                {
                    var page = await Wells.GetListAsync(new WellListInput { Sorting = sorting, SkipCount = skip, MaxResultCount = 5 });
                    page.TotalCount.ShouldBe(23);
                    seen.AddRange(page.Items.Select(x => x.Id));
                }

                seen.Count.ShouldBe(23);
                seen.Distinct().Count().ShouldBe(23);
            }

            var byStatus = await ListAsync(new WellListInput { Sorting = "statusName", MaxResultCount = 100 });
            byStatus.Select(x => x.StatusName).ShouldBe(byStatus.Select(x => x.StatusName).OrderBy(x => x));
            var descending = await ListAsync(new WellListInput { Sorting = "wellNumber desc", MaxResultCount = 100 });
            descending.First().WellNumber.ShouldBe("23");
        });
    }

    [Fact]
    public async Task Unknown_sort_field_is_refused()
    {
        var tenant = await NewTenantAsync("wl-sort");
        await InTenantAsync(tenant, async () =>
        {
            foreach (var sorting in new[] { "comments", "leaseName; drop", "1", "leaseName sideways" })
            {
                (await Should.ThrowAsync<BusinessException>(() => Wells.GetListAsync(new WellListInput { Sorting = sorting })))
                    .Code.ShouldBe("WellStrap:Wells:UnknownSortField");
            }
        });
    }

    [Fact]
    public async Task Page_size_above_100_is_refused()
    {
        var tenant = await NewTenantAsync("wl-size");
        await InTenantAsync(tenant, async () =>
        {
            await Should.ThrowAsync<AbpValidationException>(() => Wells.GetListAsync(new WellListInput { MaxResultCount = 101 }));
        });
    }

    [Fact]
    public async Task A_deleted_completion_is_neither_counted_nor_shown()
    {
        var tenant = await NewTenantAsync("wl-delcomp");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, first) = await AddWellAsync(b, "1", new AssignmentValues(b.ShutIn));
            var second = await Completions.CreateAsync(well, first.WellboreId, null, new DateOnly(2025, 1, 1),
                new AssignmentValues(b.Active));
            await CompletionRepository.InsertAsync(second, autoSave: true);
            await Wells.DeleteCompletionAsync(well.Id, first.Id);

            var row = (await ListAsync()).Single();
            row.CompletionCount.ShouldBe(1);
            row.StatusCode.ShouldBe("A");
            (await ListAsync(new WellListInput { StatusId = b.ShutIn })).ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Deleted_wells_are_not_listed()
    {
        var tenant = await NewTenantAsync("wl-deleted");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, _) = await AddWellAsync(b, "1");
            await AddWellAsync(b, "2");
            await Wells.DeleteAsync(well.Id);

            var page = await Wells.GetListAsync(new WellListInput());
            page.TotalCount.ShouldBe(1);
            page.Items.Single().WellNumber.ShouldBe("2");
        });
    }

    [Fact]
    public async Task First_page_of_5000_wells_with_a_filter_and_a_sort_returns_within_2_seconds()
    {
        var tenant = await NewTenantAsync("wl-5000");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var wells = new List<Well>();
            var completions = new List<Completion>();
            var today = new DateOnly(2026, 12, 7);
            for (var i = 0; i < 5000; i++)
            {
                var well = new Well(Guid.NewGuid(), Guid.NewGuid(), i % 2 == 0 ? b.LeaseId : b.Lease2Id,
                    i.ToString("0000"), null, tenant);
                var completion = new Completion(Guid.NewGuid(), well.Id, well.Wellbores.First().Id, 1, tenant);
                completion.RecordChange(Guid.NewGuid(), new DateOnly(2020, 1, 1), new AssignmentValues(b.Active, RouteId: b.RouteId), today);
                completion.RecordChange(Guid.NewGuid(), new DateOnly(2023, 1, 1),
                    new AssignmentValues(i % 4 == 0 ? b.ShutIn : b.Active, RouteId: i % 3 == 0 ? b.Route2Id : b.RouteId), today);
                wells.Add(well);
                completions.Add(completion);
            }

            await GetRequiredService<IRepository<Well, Guid>>().InsertManyAsync(wells, autoSave: true);
            await CompletionRepository.InsertManyAsync(completions, autoSave: true);

            var input = new WellListInput { StatusId = b.ShutIn, RouteId = b.Route2Id, Filter = "bluff", Sorting = "statusName desc" };
            await Wells.GetListAsync(input);

            var watch = Stopwatch.StartNew();
            var page = await Wells.GetListAsync(input);
            watch.Stop();

            page.TotalCount.ShouldBe(0);
            var broad = new WellListInput { StatusId = b.ShutIn, Filter = "arroyo", Sorting = "statusName desc" };
            await Wells.GetListAsync(broad);
            var second = Stopwatch.StartNew();
            var wide = await Wells.GetListAsync(broad);
            second.Stop();

            wide.TotalCount.ShouldBe(1250);
            wide.Items.Count.ShouldBe(25);
            watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2));
            second.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2));
        });
    }
}
