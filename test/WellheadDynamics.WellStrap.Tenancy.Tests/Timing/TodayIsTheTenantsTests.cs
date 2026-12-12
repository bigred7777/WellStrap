using System;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.SettingManagement;
using Volo.Abp.Timing;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Tenancy.Gauging;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Timing;

/// <summary>
/// "Not after today" asks the tenant's clock. Each test stops the clock at a moment when the tenant's
/// date is not UTC's, so a rule that asked the server would give the other answer.
/// </summary>
public class TodayIsTheTenantsTests : GaugingTestBase
{
    private static readonly DateOnly Dec11 = new(2026, 12, 11);
    private static readonly DateOnly Dec12 = new(2026, 12, 12);

    private async Task<Guid> TenantInAsync(string name, string zone)
    {
        var tenant = await NewTenantAsync(name);
        await GetRequiredService<ISettingManager>().SetForTenantAsync(tenant, TimingSettingNames.TimeZone, zone);
        return tenant;
    }

    private async Task<string?> CodeAsync(Func<Task> action) => (await Should.ThrowAsync<BusinessException>(action)).Code;

    [Fact]
    public async Task West_of_utc_tomorrow_is_refused_though_it_is_already_tomorrow_in_utc()
    {
        // 02:30 UTC on the 12th is 8:30 PM on the 11th in Chicago.
        var tenant = await TenantInAsync("today-west", "America/Chicago");
        using (TestClock.At(new DateTime(2026, 12, 12, 2, 30, 0, DateTimeKind.Utc)))
        {
            await InTenantAsync(tenant, async () =>
            {
                var b = await SeedBasicsAsync();
                var (well, completion) = await AddWellAsync(b, "1");

                // A well test.
                await Tests.SetAsync(completion, Dec11, new WellTestValues(Oil: 5m), true);
                (await CodeAsync(() => Tests.SetAsync(completion, Dec12, new WellTestValues(Oil: 5m), true))).ShouldBe(WellStrapDomainErrorCodes.Gauging.FutureDate);

                // A fluid level.
                var downhole = GetRequiredService<DownholeManager>();
                await downhole.AddFluidLevelAsync(well, completion.Id, new FluidLevelValues(Dec11, 3900m, FluidLevelKind.Producing, true, null));
                (await CodeAsync(() => downhole.AddFluidLevelAsync(well, completion.Id, new FluidLevelValues(Dec12, 3900m, FluidLevelKind.Producing, true, null))))
                    .ShouldBe(WellStrapDomainErrorCodes.Detail.FutureDate);

                // A report with no dates given runs to the tenant's today.
                var run = await GetRequiredService<IReportsAppService>().RunAsync(new RunReportDto { Key = "daily-production" });
                run.To.ShouldBe(Dec11);
            });
        }
    }

    [Fact]
    public async Task East_of_utc_today_is_accepted_though_it_is_still_yesterday_in_utc()
    {
        // 20:00 UTC on the 11th is 9:00 AM on the 12th in Auckland.
        var tenant = await TenantInAsync("today-east", "Pacific/Auckland");
        using (TestClock.At(new DateTime(2026, 12, 11, 20, 0, 0, DateTimeKind.Utc)))
        {
            await InTenantAsync(tenant, async () =>
            {
                var b = await SeedBasicsAsync();
                var (_, completion) = await AddWellAsync(b, "1");

                await Tests.SetAsync(completion, Dec12, new WellTestValues(Oil: 5m), true);
                (await CodeAsync(() => Tests.SetAsync(completion, Dec12.AddDays(1), new WellTestValues(Oil: 5m), true))).ShouldBe(WellStrapDomainErrorCodes.Gauging.FutureDate);
            });
        }
    }
}
