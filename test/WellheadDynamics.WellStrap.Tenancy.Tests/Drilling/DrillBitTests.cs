using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Drilling;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Drilling;

public class DrillBitTests : DrillingTestBase
{
    [Fact]
    public async Task A_bit_is_kept_with_a_number_unique_in_its_job()
    {
        var tenant = await NewTenantAsync("drl-bit");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            var page = await Drilling.AddBitAsync(r.EventId, new SaveBitDto
            {
                Number = 2, Size = 7.875m, Make = " Caprock Bits ", Type = "PDC", SerialNumber = "A-1182", DepthIn = 1850, DepthOut = 7390, Comments = " Ran well. "
            });
            var bit = page.Bits.Single();
            (bit.Number, bit.Size, bit.Make, bit.Type, bit.SerialNumber, bit.DepthIn, bit.DepthOut, bit.Comments).ShouldBe((2, 7.875m, "Caprock Bits", "PDC", "A-1182", 1850m, 7390m, "Ran well."));
            (bit.Hours, bit.Feet, bit.FeetPerHour, bit.RunCount).ShouldBe((0m, 0m, null, 0));

            await RefusedAsync("DuplicateBitNumber", () => Drilling.AddBitAsync(r.EventId, Bit(2)));
            page = await Drilling.AddBitAsync(r.EventId, Bit(1, 0, 1850, 12.25m));
            page.Bits.Select(x => x.Number).ShouldBe(new[] { 1, 2 });
            await RefusedAsync("DuplicateBitNumber", () => Drilling.UpdateBitAsync(r.EventId, bit.Id, Bit(1)));
            (await Drilling.UpdateBitAsync(r.EventId, bit.Id, Bit(2, 1850, 7400))).Bits[1].DepthOut.ShouldBe(7400m);

            // Another job may number its bits the same.
            var other = await DrillingEventAsync((await AddWellAsync(r.B, "10")).well, 2);
            (await Drilling.AddBitAsync(other, Bit(1))).Bits.Single().Number.ShouldBe(1);
        });
    }

    [Fact]
    public async Task A_bits_figures_are_checked()
    {
        var tenant = await NewTenantAsync("drl-bit-check");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            await RefusedAsync("OutBeforeIn", () => Drilling.AddBitAsync(r.EventId, Bit(1, 1850, 1800)));
            await RefusedAsync("OutOfRange", () => Drilling.AddBitAsync(r.EventId, Bit(0)));
            await RefusedAsync("OutOfRange", () => Drilling.AddBitAsync(r.EventId, Bit(100)));
            await RefusedAsync("OutOfRange", () => Drilling.AddBitAsync(r.EventId, Bit(1, size: 40.5m)));
            await RefusedAsync("TooFine", () => Drilling.AddBitAsync(r.EventId, Bit(1, size: 7.8755m)));
            (await Drilling.GetAsync(r.EventId)).Bits.ShouldBeEmpty();

            var bit = (await Drilling.AddBitAsync(r.EventId, Bit(1))).Bits.Single().Id;
            Task Run(Action<SaveBitRunDto> change)
            {
                var dto = new SaveBitRunDto { BitId = bit };
                change(dto);
                return Drilling.AddRunAsync(r.EventId, r.Days[0], dto);
            }

            await RefusedAsync("OutOfRange", () => Run(x => x.Hours = 24.5m));
            await RefusedAsync("TooFine", () => Run(x => x.Hours = 8.25m));
            await RefusedAsync("OutOfRange", () => Run(x => x.Feet = 10001));
            await RefusedAsync("OutOfRange", () => Run(x => x.WeightOnBit = 201));
            await RefusedAsync("OutOfRange", () => Run(x => x.RotaryRpm = 1001));
            await RefusedAsync("OutOfRange", () => Run(x => x.MotorRpm = -1));
            await RefusedAsync("UnknownBit", () => Run(x => x.BitId = Guid.NewGuid()));
        });
    }

    [Fact]
    public async Task Totals_and_to_date_figures_sum_runs_in_date_order_and_a_bit_runs_once_a_day()
    {
        var tenant = await NewTenantAsync("drl-bit-runs");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            var bit = (await Drilling.AddBitAsync(r.EventId, Bit(2, 1850, 5120))).Bits.Single().Id;
            // Entered latest day first: to-date figures still go by date.
            await Drilling.AddRunAsync(r.EventId, r.Days[2], new SaveBitRunDto { BitId = bit, Hours = 22.5m, Feet = 1660, WeightOnBit = 28, RotaryRpm = 65, MotorRpm = 120 });
            var first = await Drilling.AddRunAsync(r.EventId, r.Days[1], new SaveBitRunDto { BitId = bit, Hours = 21, Feet = 1610, WeightOnBit = 26, RotaryRpm = 70 });
            var run = first.Runs.Single();
            (run.BitNumber, run.Hours, run.Feet, run.WeightOnBit, run.RotaryRpm, run.MotorRpm, run.HoursToDate, run.FeetToDate).ShouldBe((2, 21m, 1610m, 26m, 70, null, 21m, 1610m));
            first.Bits.Single().Label.ShouldBe("2 · 7.875 in PDC");

            var later = (await Drilling.GetDayAsync(r.EventId, r.Days[2])).Runs.Single();
            (later.HoursToDate, later.FeetToDate).ShouldBe((43.5m, 3270m));

            var record = (await Drilling.GetAsync(r.EventId)).Bits.Single();
            (record.Hours, record.Feet, record.FeetPerHour, record.RunCount, record.Mismatch).ShouldBe((43.5m, 3270m, 75.2m, 2, null));

            await RefusedAsync("BitAlreadyRanThatDay", () => Drilling.AddRunAsync(r.EventId, r.Days[1], new SaveBitRunDto { BitId = bit, Hours = 1 }));

            var changed = await Drilling.UpdateRunAsync(r.EventId, run.Id, new SaveBitRunDto { BitId = bit, Hours = 20, Feet = 1600 });
            (changed.Runs.Single().Hours, changed.Runs.Single().WeightOnBit).ShouldBe((20m, null));
            // Its feet no longer reach from depth in to depth out, which is said and not refused.
            (await Drilling.GetAsync(r.EventId)).Bits.Single().Mismatch.ShouldBe(10m);

            (await Drilling.DeleteRunAsync(r.EventId, run.Id)).Runs.ShouldBeEmpty();
            (await Drilling.GetAsync(r.EventId)).Bits.Single().RunCount.ShouldBe(1);
        });
    }

    [Fact]
    public async Task Deleting_a_bit_removes_its_runs()
    {
        var tenant = await NewTenantAsync("drl-bit-delete");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            var bit = (await Drilling.AddBitAsync(r.EventId, Bit(1))).Bits.Single().Id;
            await Drilling.AddRunAsync(r.EventId, r.Days[0], new SaveBitRunDto { BitId = bit, Hours = 8, Feet = 420 });

            (await Drilling.DeleteBitAsync(r.EventId, bit)).Bits.ShouldBeEmpty();
            (await StoredAsync<BitRun>(x => true)).ShouldBeEmpty();
            (await Drilling.GetDayAsync(r.EventId, r.Days[0])).Runs.ShouldBeEmpty();
        });
    }
}
