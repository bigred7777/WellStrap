using System;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.Timing;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Host;

/// <summary>
/// The server's clock is UTC, so ABP marks the times it sends as UTC. A time a person typed is not a
/// moment in UTC: it must cross the API exactly as typed, or a browser would shift it.
/// </summary>
public class EventTimesOverHttpTests : WellStrapHostTestBase
{
    private JsonSerializerOptions Json => GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;

    [Fact]
    public void The_servers_clock_is_utc()
    {
        GetRequiredService<IClock>().Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Fact]
    public void A_typed_time_is_sent_with_no_zone()
    {
        var typed = new DateTime(2026, 12, 11, 18, 30, 0);
        var json = JsonSerializer.Serialize(new WellEventDto { DownFrom = typed, BackOn = typed.AddHours(2) }, Json);

        json.ShouldContain("\"downFrom\":\"2026-12-11T18:30:00\"");
        json.ShouldContain("\"backOn\":\"2026-12-11T20:30:00\"");

        JsonSerializer.Serialize(new WellOverviewDto { DownSince = typed }, Json).ShouldContain("\"downSince\":\"2026-12-11T18:30:00\"");
    }

    [Theory]
    [InlineData("2026-12-11T18:30:00")]
    [InlineData("2026-12-11T18:30")]
    public void A_typed_time_is_read_as_typed(string sent)
    {
        var mark = JsonSerializer.Deserialize<MarkDownDto>($"{{\"downFrom\":\"{sent}\"}}", Json)!;
        mark.DownFrom.ShouldBe(new DateTime(2026, 12, 11, 18, 30, 0));

        var back = JsonSerializer.Deserialize<MarkBackOnDto>($"{{\"backOn\":\"{sent}\"}}", Json)!;
        back.BackOn.ShouldBe(new DateTime(2026, 12, 11, 18, 30, 0));

        var field = JsonSerializer.Deserialize<SaveFieldEventDto>($"{{\"downFrom\":\"{sent}\",\"backOn\":\"{sent}\"}}", Json)!;
        (field.DownFrom, field.BackOn).ShouldBe((new DateTime(2026, 12, 11, 18, 30, 0), new DateTime(2026, 12, 11, 18, 30, 0)));

        var whole = JsonSerializer.Deserialize<SaveWellEventDto>($"{{\"downFrom\":\"{sent}\",\"backOn\":\"{sent}\"}}", Json)!;
        (whole.DownFrom, whole.BackOn).ShouldBe((new DateTime(2026, 12, 11, 18, 30, 0), new DateTime(2026, 12, 11, 18, 30, 0)));
    }

    [Fact]
    public void A_stamp_is_sent_as_the_moment_it_was()
    {
        var json = JsonSerializer.Serialize(new ReportResultDto { RanAt = new DateTime(2026, 12, 12, 3, 12, 0, DateTimeKind.Utc) }, Json);
        json.ShouldContain("\"ranAt\":\"2026-12-12T03:12:00Z\"");
    }
}
