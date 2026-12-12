using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.SettingManagement;
using Volo.Abp.Timing;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Tenancy.Wells.Events;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Timing;

/// <summary>
/// A Chicago tenant with the clock stopped at 03:12 UTC on December 12, 2026: 9:12 PM on the 11th there.
/// </summary>
public class HoursDownInTheZoneTests : WellEventTestBase
{
    private static readonly DateTime Moment = new(2026, 12, 12, 3, 12, 0, DateTimeKind.Utc);

    private IWellEventsAppService App => GetRequiredService<IWellEventsAppService>();

    private async Task<Guid> ChicagoAsync(string name)
    {
        var tenant = await NewTenantAsync(name);
        await GetRequiredService<ISettingManager>().SetForTenantAsync(tenant, TimingSettingNames.TimeZone, "America/Chicago");
        return tenant;
    }

    [Fact]
    public async Task A_well_still_down_is_counted_to_the_tenants_now()
    {
        var tenant = await ChicagoAsync("hours-now");
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                var b = await SeedBasicsAsync();
                var (well, _) = await AddWellAsync(b, "1");

                // 6:30 PM to 9:12 PM is 2.7 hours. The server's own clock, on UTC, would have said 8.7.
                var marked = await App.MarkDownAsync(well.Id, new MarkDownDto { DownFrom = new DateTime(2026, 12, 11, 18, 30, 0) });
                marked.HoursDown.ShouldBe(2.7m);
                (await App.GetAsync(marked.Id)).HoursDown.ShouldBe(2.7m);
            });
        }
    }

    [Fact]
    public async Task A_time_is_in_the_future_by_the_tenants_clock()
    {
        var tenant = await ChicagoAsync("hours-future");
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                var b = await SeedBasicsAsync();
                var (one, _) = await AddWellAsync(b, "1");
                var (two, _) = await AddWellAsync(b, "2");

                // 11:45 PM has not come in Chicago, though it is long past in UTC.
                var refused = await Should.ThrowAsync<BusinessException>(() => App.MarkDownAsync(one.Id, new MarkDownDto { DownFrom = new DateTime(2026, 12, 11, 23, 45, 0) }));
                refused.Code.ShouldBe(WellStrapDomainErrorCodes.WellEvents.TimeInFuture);
                (refused.Data["Now"], refused.Data["Zone"]).ShouldBe(("9:12 PM", "CST"));

                // 9:10 PM has, though 03:10 on the 12th is what a UTC clock would call it.
                await App.MarkDownAsync(two.Id, new MarkDownDto { DownFrom = new DateTime(2026, 12, 11, 21, 10, 0) });
            });
        }
    }

    [Fact]
    public async Task A_night_the_clocks_change_is_counted_in_real_hours()
    {
        var tenant = await ChicagoAsync("hours-spring");
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                var b = await SeedBasicsAsync();
                var (well, _) = await AddWellAsync(b, "1", effective: new DateOnly(2026, 1, 1));

                var marked = await App.MarkDownAsync(well.Id, new MarkDownDto { DownFrom = new DateTime(2026, 3, 7, 23, 0, 0) });
                var closed = await App.MarkBackOnAsync(marked.Id, new MarkBackOnDto { BackOn = new DateTime(2026, 3, 8, 4, 0, 0) });
                closed.HoursDown.ShouldBe(4m);

                // The downtime report counts three of them on the 8th.
                var report = await GetRequiredService<IReportsAppService>().RunAsync(new RunReportDto { Key = "downtime", From = new DateOnly(2026, 3, 8), To = new DateOnly(2026, 3, 8) });
                var row = report.Groups.SelectMany(x => x.Rows).Single();
                // Hours down, and the share of the day: three hours of a 23-hour day.
                (Convert.ToDecimal(row.Cells[2]), Convert.ToDecimal(row.Cells[3])).ShouldBe((3m, 13.04m));
            });
        }
    }

    [Fact]
    public async Task A_time_in_the_skipped_hour_never_makes_negative_hours()
    {
        var tenant = await ChicagoAsync("hours-skipped");
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                var b = await SeedBasicsAsync();
                var (well, _) = await AddWellAsync(b, "1", effective: new DateOnly(2026, 1, 1));

                // 2:30 AM did not happen on March 8; it is read as 3:30. Back on at 3:15 is then before going down.
                var marked = await App.MarkDownAsync(well.Id, new MarkDownDto { DownFrom = new DateTime(2026, 3, 8, 2, 30, 0) });
                var refused = await Should.ThrowAsync<BusinessException>(() => App.MarkBackOnAsync(marked.Id, new MarkBackOnDto { BackOn = new DateTime(2026, 3, 8, 3, 15, 0) }));
                refused.Code.ShouldBe(WellStrapDomainErrorCodes.WellEvents.BackOnBeforeDown);

                var closed = await App.MarkBackOnAsync(marked.Id, new MarkBackOnDto { BackOn = new DateTime(2026, 3, 8, 4, 0, 0) });
                closed.HoursDown.ShouldBe(0.5m);
            });
        }
    }
}
