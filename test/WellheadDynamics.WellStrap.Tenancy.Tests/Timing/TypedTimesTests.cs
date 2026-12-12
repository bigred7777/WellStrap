using System;
using System.Text.Json;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Tenancy.Wells.Events;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Timing;

/// <summary>
/// The server's clock is UTC, and ABP marks the times it reads from the database as UTC. A time a
/// person typed is not one of those: it is stored and read back as the same wall-clock value, with no zone.
/// </summary>
public class TypedTimesTests : WellEventTestBase
{
    [Fact]
    public async Task A_typed_time_is_stored_and_read_back_as_typed_with_no_zone()
    {
        var tenant = await NewTenantAsync("typed-times");
        var typed = Ago(2, 18, 30);
        var id = Guid.Empty;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, _) = await AddWellAsync(b, "1");
            // However the value arrives, it is kept as a wall-clock time.
            var marked = await Events.MarkDownAsync(well, DateTime.SpecifyKind(typed, DateTimeKind.Utc), null, null);
            await Events.MarkBackOnAsync(marked, DateTime.SpecifyKind(typed.AddHours(3), DateTimeKind.Local), null);
            id = marked.Id;
        });

        await InTenantAsync(tenant, async () =>
        {
            var stored = await GetRequiredService<IRepository<WellEvent, Guid>>().GetAsync(id);
            (stored.DownFrom, stored.BackOn).ShouldBe((typed, typed.AddHours(3)));
            (stored.DownFrom!.Value.Kind, stored.BackOn!.Value.Kind).ShouldBe((DateTimeKind.Unspecified, DateTimeKind.Unspecified));

            var dto = await GetRequiredService<IWellEventsAppService>().GetAsync(id);
            (dto.DownFrom, dto.BackOn, dto.HoursDown).ShouldBe((typed, typed.AddHours(3), 3m));
            JsonSerializer.Serialize(dto.DownFrom).ShouldBe($"\"{typed:yyyy-MM-ddTHH:mm:ss}\"");

            // A stamp, by contrast, is a moment in UTC.
            stored.CreationTime.Kind.ShouldBe(DateTimeKind.Utc);
            (DateTime.UtcNow - stored.CreationTime).Duration().ShouldBeLessThan(TimeSpan.FromMinutes(5));
        });
    }
}
