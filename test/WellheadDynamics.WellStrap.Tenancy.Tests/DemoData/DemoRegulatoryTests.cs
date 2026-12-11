using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Regulatory;
using WellheadDynamics.WellStrap.Tenancy.Production;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

public class DemoRegulatoryTests : ProductionTestBase
{
    private IDemoDataAppService Demo => GetRequiredService<IDemoDataAppService>();
    private IRegulatoryAppService Regulatory => GetRequiredService<IRegulatoryAppService>();
    private static DateOnly LastMonth => new DateOnly(Today.Year, Today.Month, 1).AddMonths(-1);

    private async Task<string> SnapshotAsync()
    {
        var leases = (await StoredAsync<Lease>(x => true)).OrderBy(x => x.Name).Select(x => $"{x.Name}:{x.RegulatoryId}:{x.RegulatoryDistrict}");
        var batteries = (await StoredAsync<Battery>(x => true)).OrderBy(x => x.Name).Select(x => $"{x.Name}:{x.ComminglePermit}");
        var items = (await StoredAsync<ListItem>(x => x.Kind == ListKind.MeterType || x.Kind == ListKind.RunTicketDisposition))
            .OrderBy(x => x.Kind).ThenBy(x => x.Name).Select(x => $"{x.Name}:{x.OilDispositionCodeId}:{x.GasDispositionCodeId}");
        return string.Join("|", leases.Concat(batteries).Concat(items));
    }

    private System.Threading.Tasks.Task<System.Collections.Generic.List<T>> StoredAsync<T>(System.Linq.Expressions.Expression<Func<T, bool>> where)
        where T : class, Volo.Abp.Domain.Entities.IEntity<Guid> => GetRequiredService<IRepository<T, Guid>>().GetListAsync(where);

    [Fact]
    public async Task A_demo_load_is_ready_for_the_monthly_statement_and_a_second_press_keeps_what_is_set()
    {
        var tenant = await NewTenantAsync("demo-regulatory");
        await InTenantAsync(tenant, () => Demo.LoadAsync());
        var before = "";
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddRegulatory.ShouldBeFalse();
            var codes = (await StoredAsync<DispositionCode>(x => true)).ToDictionary(x => x.Id, x => $"{x.Product} {x.Name}");
            string? Code(Guid? id) => id == null ? null : codes[id.Value];

            // Every demo lease has a made-up ID and district, and a battery taking more than one lease a permit.
            var leases = await StoredAsync<Lease>(x => true);
            leases.ShouldNotBeEmpty();
            leases.ShouldAllBe(x => x.RegulatoryId != null && x.RegulatoryId.Length == 5 && x.RegulatoryDistrict != null && x.RegulatoryDistrict.Length == 2);
            leases.Select(x => x.RegulatoryId).ShouldBeUnique();
            (await StoredAsync<Battery>(x => x.ComminglePermit != null)).ShouldNotBeEmpty();

            // The demo meter types are sales points; "Other" is left without a code on purpose.
            var types = await StoredAsync<ListItem>(x => x.Kind == ListKind.MeterType);
            types.ShouldNotBeEmpty();
            types.Select(x => (Code(x.OilDispositionCodeId), Code(x.GasDispositionCodeId))).Distinct().ShouldBe(new[] { ((string?)"Oil Pipeline", (string?)"Gas Transmission line") });
            var dispositions = (await StoredAsync<ListItem>(x => x.Kind == ListKind.RunTicketDisposition)).ToDictionary(x => x.Name, x => Code(x.OilDispositionCodeId));
            (dispositions["Sale"], dispositions["Skim"], dispositions["Disposal"], dispositions["Other"]).ShouldBe(("Oil Truck", "Oil Skim", "Oil Tank cleaning", null));
            
            // Last month's statement: a line for every lease that was allocated anything, each balancing, nothing loose.
            var month = await Regulatory.GetMonthAsync(new GetRegulatoryMonthDto { Year = LastMonth.Year, Month = LastMonth.Month });
            month.Lines.ShouldNotBeEmpty();
            // The demo leaves some days of one battery unallocated on purpose; what those days made and moved is that battery's own line.
            var allocatedLines = month.Lines.Where(x => x.Kind != LineKind.NotAllocated).ToList();
            allocatedLines.ShouldNotBeEmpty();
            allocatedLines.ShouldAllBe(x => x.Kind == LineKind.Id && x.District != null);
            month.Lines.Where(x => x.Kind == LineKind.NotAllocated).Select(x => x.BatteryName).ShouldBe(month.Checks.DaysNotAllocated.Select(x => x.BatteryName));
            month.Lines.ShouldAllBe(x => Math.Abs(x.OilOpening + x.OilProduction - x.OilDispositions - x.OilNoCode - x.OilClosing) <= 2);
            month.Checks.NoCode.ShouldBeEmpty();
            month.Checks.NoId.ShouldBeEmpty();
            month.Totals.OilProduction.ShouldBeGreaterThan(0);
            Math.Abs(month.Totals.GasDispositions - month.Totals.GasProduction).ShouldBeLessThanOrEqualTo(2);

            var end = LastMonth.AddMonths(1).AddDays(-1);
            var allocated = (await StoredAsync<WellDailyAllocation>(x => x.Date >= LastMonth && x.Date <= end && (x.Oil > 0 || x.Gas > 0))).Select(x => x.CompletionId).Distinct().ToList();
            var wells = (await StoredAsync<Completion>(x => allocated.Contains(x.Id))).Select(x => x.WellId).Distinct().ToList();
            var producing = (await StoredAsync<Well>(x => wells.Contains(x.Id))).Select(x => x.LeaseId).Distinct().ToList();
            allocatedLines.Select(x => x.RegulatoryId).Distinct().OrderBy(x => x)
                .ShouldBe(leases.Where(x => producing.Contains(x.Id)).Select(x => x.RegulatoryId).OrderBy(x => x));

            // The tenant then makes one type its own, and one lease loses its district.
            var flared = codes.Single(x => x.Value == "Gas Flared").Key;
            var type = types.OrderBy(x => x.Name).First();
            type.GasDispositionCodeId = flared;
            await GetRequiredService<IRepository<ListItem, Guid>>().UpdateAsync(type, autoSave: true);
            var lease = leases.OrderBy(x => x.Name).First();
            lease.RegulatoryDistrict = null;
            await GetRequiredService<IRepository<Lease, Guid>>().UpdateAsync(lease, autoSave: true);
            before = await SnapshotAsync();
        });

        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddRegulatory.ShouldBeTrue();
            await Demo.AddRegulatoryAsync();
        });

        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddRegulatory.ShouldBeFalse();
            var after = await SnapshotAsync();
            // Only the district that was missing came back; the type kept the tenant's code.
            var changed = before.Split('|').Zip(after.Split('|')).Where(x => x.First != x.Second).ToList();
            changed.Count.ShouldBe(1);
            changed[0].First.ShouldEndWith(":");
            changed[0].Second.ShouldStartWith(changed[0].First);

            await Demo.AddRegulatoryAsync();
            (await SnapshotAsync()).ShouldBe(after);
        });
    }

    [Fact]
    public async Task With_no_demo_wells_nothing_is_written()
    {
        var tenant = await NewTenantAsync("demo-regulatory-none");
        await InTenantAsync(tenant, async () =>
        {
            var before = await SnapshotAsync();
            (await Demo.GetStatusAsync()).CanAddRegulatory.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddRegulatoryAsync())).Code.ShouldBe("WellStrap:DemoData:NoDemoWells");
            (await SnapshotAsync()).ShouldBe(before);
        });
    }
}
