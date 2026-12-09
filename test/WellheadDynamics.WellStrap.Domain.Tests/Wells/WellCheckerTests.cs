using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Domain.Wells;

public class WellCheckerTests
{
    private static readonly Guid Bore = Guid.NewGuid();

    private static ComponentSnapshot Pipe(decimal top, decimal bottom, decimal? od, decimal? id = null, bool main = true, string name = "Casing") =>
        new(Guid.NewGuid(), name, main, top, bottom, od, id);

    private static StringSnapshot Casing(string type, int order, decimal top, decimal bottom, decimal? od, decimal? id = null,
        bool inHole = true, StringKind kind = StringKind.Casing) =>
        new(Guid.NewGuid(), type, kind, order, inHole, top, bottom, new[] { Pipe(top, bottom, od, id) });

    private static IReadOnlyList<WellCheck> Check(
        decimal? totalDepth = 9000,
        IReadOnlyList<StringSnapshot>? strings = null,
        IReadOnlyList<HoleSnapshot>? holes = null,
        IReadOnlyList<CementSnapshot>? cement = null,
        IReadOnlyList<PerforationSnapshot>? perforations = null,
        IReadOnlyList<PlugSnapshot>? plugs = null)
    {
        return WellChecker.Check(new WellSnapshot(new[]
        {
            new WellboreSnapshot(Bore, totalDepth,
                strings ?? Array.Empty<StringSnapshot>(),
                holes ?? Array.Empty<HoleSnapshot>(),
                cement ?? Array.Empty<CementSnapshot>(),
                perforations ?? Array.Empty<PerforationSnapshot>(),
                plugs ?? Array.Empty<PlugSnapshot>())
        }));
    }

    private static IReadOnlyList<WellCheck> CheckSurvey(SurveySnapshot survey, decimal? totalDepth = 9000) =>
        WellChecker.Check(new WellSnapshot(new[]
        {
            new WellboreSnapshot(Bore, totalDepth, Array.Empty<StringSnapshot>(), Array.Empty<HoleSnapshot>(), Array.Empty<CementSnapshot>(),
                Array.Empty<PerforationSnapshot>(), Array.Empty<PlugSnapshot>(), survey)
        }));

    [Fact]
    public void A_survey_station_below_total_depth_is_reported()
    {
        var id = Guid.NewGuid();
        var warning = CheckSurvey(new SurveySnapshot(id, 9120.5m, false)).Single();
        warning.Kind.ShouldBe(WellCheckKind.StationBelowTotalDepth);
        warning.RecordType.ShouldBe("survey");
        warning.RecordId.ShouldBe(id);
        warning.Message.ShouldBe("The definitive survey has a station at 9,120.5 ft, below the wellbore's total depth of 9,000 ft.");

        CheckSurvey(new SurveySnapshot(id, 9000, false)).ShouldBeEmpty();
        CheckSurvey(new SurveySnapshot(id, 9120, false), totalDepth: null).ShouldBeEmpty();
        CheckSurvey(new SurveySnapshot(id, null, false)).ShouldBeEmpty();
    }

    [Fact]
    public void A_sidetrack_worked_out_from_the_wellhead_is_reported()
    {
        var id = Guid.NewGuid();
        var warning = CheckSurvey(new SurveySnapshot(id, 8000, true)).Single();
        warning.Kind.ShouldBe(WellCheckKind.SidetrackTiedInAtSurface);
        warning.RecordId.ShouldBe(id);
        warning.Message.ShouldBe(
            "This sidetrack's path is worked out from the wellhead, not from its parent: it needs a kick-off point, and its parent a definitive survey with azimuths.");
    }

    [Fact]
    public void A_well_with_no_records_has_no_warnings()
    {
        Check().ShouldBeEmpty();
        WellChecker.Check(new WellSnapshot(Array.Empty<WellboreSnapshot>())).ShouldBeEmpty();
    }

    [Fact]
    public void A_string_below_total_depth_is_reported_and_one_at_total_depth_is_not()
    {
        var deep = Casing("Production casing", 40, 0, 9150, 5.5m);
        var warning = Check(strings: new[] { deep }).Single();
        warning.Kind.ShouldBe(WellCheckKind.DeeperThanTotalDepth);
        warning.RecordType.ShouldBe("string");
        warning.RecordId.ShouldBe(deep.Id);
        warning.WellboreId.ShouldBe(Bore);
        warning.Message.ShouldBe("Production casing reaches 9,150 ft, below the wellbore's total depth of 9,000 ft.");

        Check(strings: new[] { Casing("Production casing", 40, 0, 9000, 5.5m) }).ShouldBeEmpty();
    }

    [Fact]
    public void Cement_perforations_and_plugs_below_total_depth_are_reported()
    {
        var found = Check(
            cement: new[] { new CementSnapshot(Guid.NewGuid(), 9100), new CementSnapshot(Guid.NewGuid(), 8000) },
            perforations: new[] { new PerforationSnapshot(Guid.NewGuid(), true, true, 8990, 9010), new PerforationSnapshot(Guid.NewGuid(), false, true, 8990, 9500) },
            plugs: new[] { new PlugSnapshot(Guid.NewGuid(), "Cement plug", true, 8950, 9050), new PlugSnapshot(Guid.NewGuid(), "Fish", false, 9900, null) });

        found.Select(x => x.RecordType).OrderBy(x => x).ShouldBe(new[] { "cementJob", "perforation", "plug" });
        found.All(x => x.Kind == WellCheckKind.DeeperThanTotalDepth).ShouldBeTrue();
        found.Single(x => x.RecordType == "plug").Message.ShouldBe("Cement plug is at 9,050 ft, below the wellbore's total depth of 9,000 ft.");
    }

    [Fact]
    public void Casing_larger_than_its_hole_is_reported_and_casing_that_fits_is_not()
    {
        var holes = new[] { new HoleSnapshot(0, 450, 12.25m), new HoleSnapshot(450, 9000, 7.875m) };

        var tooBig = Check(strings: new[] { Casing("Production casing", 40, 0, 8900, 8.625m) }, holes: holes).Single();
        tooBig.Kind.ShouldBe(WellCheckKind.LargerThanHole);
        tooBig.RecordType.ShouldBe("component");
        tooBig.Message.ShouldBe("Casing in the production casing string is 8.625 in across, larger than the 7.875 in hole it sits in.");

        Check(strings: new[] { Casing("Production casing", 40, 0, 8900, 5.5m) }, holes: holes).ShouldBeEmpty();
        // Surface casing only passes through the top hole section.
        Check(strings: new[] { Casing("Surface casing", 20, 0, 450, 9.625m) }, holes: holes).ShouldBeEmpty();
    }

    [Fact]
    public void Casing_that_cannot_fit_inside_the_string_around_it_is_reported()
    {
        var surface = Casing("Surface casing", 20, 0, 450, 9.625m, 8.921m);

        var found = Check(strings: new[] { surface, Casing("Production casing", 40, 0, 8900, 9.0m) });
        found.Single().Kind.ShouldBe(WellCheckKind.LargerThanOuterCasing);
        found.Single().Message.ShouldBe(
            "Casing in the production casing string is 9 in across and cannot fit inside the surface casing, which is 8.921 in inside.");

        Check(strings: new[] { surface, Casing("Production casing", 40, 0, 8900, 5.5m, 4.892m) }).ShouldBeEmpty();
        // The outer string is never compared against the one inside it.
        Check(strings: new[] { Casing("Surface casing", 20, 0, 450, 9.625m), Casing("Production casing", 40, 0, 8900, 5.5m, 4.892m) }).ShouldBeEmpty();
    }

    [Fact]
    public void A_liner_inside_production_casing_is_compared_over_the_overlap_only()
    {
        var production = Casing("Production casing", 40, 0, 8300, 7m, 6.276m);

        // The liner overlaps the casing from 8,100 to 8,300 ft and hangs in open hole below.
        Check(strings: new[] { production, Casing("Production liner", 50, 8100, 8950, 4.5m, 4m, kind: StringKind.Liner) }).ShouldBeEmpty();
        Check(strings: new[] { production, Casing("Production liner", 50, 8100, 8950, 6.5m, kind: StringKind.Liner) })
            .Single().Kind.ShouldBe(WellCheckKind.LargerThanOuterCasing);
        // A liner hung entirely below the casing shoe has nothing around it.
        Check(strings: new[] { production, Casing("Production liner", 50, 8300, 8950, 6.5m, kind: StringKind.Liner) }).ShouldBeEmpty();
    }

    [Fact]
    public void An_open_perforation_outside_all_casing_is_reported_unless_it_is_open_hole()
    {
        var casing = new[] { Casing("Production casing", 40, 0, 8700, 5.5m) };

        var found = Check(strings: casing, perforations: new[] { new PerforationSnapshot(Guid.NewGuid(), true, false, 8650, 8750) });
        found.Single().Kind.ShouldBe(WellCheckKind.PerforationOutsideCasing);
        found.Single().Message.ShouldBe(
            "The perforation at 8,650 ft to 8,750 ft is not inside any casing or liner string and is not marked open hole.");

        Check(strings: casing, perforations: new[] { new PerforationSnapshot(Guid.NewGuid(), true, false, 8650, 8700) }).ShouldBeEmpty();
        Check(strings: casing, perforations: new[] { new PerforationSnapshot(Guid.NewGuid(), true, true, 8700, 8900) }).ShouldBeEmpty();
        Check(strings: casing, perforations: new[] { new PerforationSnapshot(Guid.NewGuid(), false, false, 8650, 8750) }).ShouldBeEmpty();
    }

    [Fact]
    public void Main_pipe_without_a_diameter_is_reported_and_accessories_are_not()
    {
        var s = new StringSnapshot(Guid.NewGuid(), "Tubing", StringKind.Tubing, 60, true, 0, 8700, new[]
        {
            Pipe(0, 8690, null, name: "Tubing"),
            Pipe(8690, 8700, null, main: false, name: "Seating nipple")
        });

        var found = Check(strings: new[] { s });
        found.Single().Kind.ShouldBe(WellCheckKind.MainPipeWithoutDiameter);
        found.Single().RecordId.ShouldBe(s.Components[0].Id);
        found.Single().Message.ShouldBe("Tubing in the tubing string has no outside diameter, so it cannot be drawn to scale.");

        Check(strings: new[] { Casing("Tubing", 60, 0, 8700, 2.875m, kind: StringKind.Tubing) }).ShouldBeEmpty();
    }

    [Fact]
    public void A_pulled_string_is_not_checked()
    {
        Check(strings: new[] { Casing("Production casing", 40, 0, 9500, null, inHole: false) }).ShouldBeEmpty();
    }

    [Fact]
    public void Missing_total_depth_or_missing_diameters_suppress_the_checks_that_need_them()
    {
        Check(totalDepth: null, strings: new[] { Casing("Production casing", 40, 0, 20000, 5.5m) }).ShouldBeEmpty();

        // No inside diameter on the outer string, and no hole sections: nothing to compare a size against.
        Check(strings: new[] { Casing("Surface casing", 20, 0, 450, 9.625m), Casing("Production casing", 40, 0, 8900, 9.7m) }).ShouldBeEmpty();

        // No casing recorded at all: a perforation is not reported as uncased.
        Check(perforations: new[] { new PerforationSnapshot(Guid.NewGuid(), true, false, 8650, 8700) }).ShouldBeEmpty();
    }

    [Fact]
    public void Each_warning_names_its_record_and_reads_as_a_sentence()
    {
        var found = Check(
            strings: new[] { Casing("Production casing", 40, 0, 9150, null) },
            perforations: new[] { new PerforationSnapshot(Guid.NewGuid(), true, false, 9200, 9250) });

        found.Count.ShouldBe(4);
        foreach (var warning in found)
        {
            warning.RecordId.ShouldNotBe(Guid.Empty);
            warning.Message.ShouldEndWith(".");
            char.IsUpper(warning.Message[0]).ShouldBeTrue();
        }
    }
}
