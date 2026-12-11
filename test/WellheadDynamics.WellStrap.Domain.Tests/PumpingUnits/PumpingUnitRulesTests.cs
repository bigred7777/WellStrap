using System;
using System.Linq;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.PumpingUnits;

public class PumpingUnitRulesTests
{
    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    private static PartGrade[] Grades(params (PumpingUnitPart Part, PartGrade Grade)[] set)
    {
        var grades = Enumerable.Repeat(PartGrade.NotChecked, PumpingUnitConsts.PartCount).ToArray();
        foreach (var (part, grade) in set)
        {
            grades[(int)part] = grade;
        }

        return grades;
    }

    [Theory]
    [InlineData("C-228D-213-86", 228, 213, 86)]
    [InlineData("M-320D-256-120", 320, 256, 120)]
    [InlineData(" c-114d-143-64 ", 114, 143, 64)]
    public void A_designation_with_the_usual_three_numbers_gives_the_ratings(string designation, int torque, int structure, int stroke) =>
        PumpingUnitRules.Ratings(designation).ShouldBe((torque, structure, stroke));

    [Theory]
    [InlineData("C-228-213")]
    [InlineData("Mark II")]
    [InlineData("228-213-86-12")]
    [InlineData("C-0D-213-86")]
    [InlineData("")]
    [InlineData(null)]
    public void Any_other_designation_gives_nothing(string? designation) => PumpingUnitRules.Ratings(designation).ShouldBeNull();

    [Fact]
    public void Expected_speed_is_motor_speed_through_the_sheaves_and_the_gear_ratio()
    {
        // 1,170 rpm × 7.5 in ÷ (36 in × 28.9) = 8.43
        PumpingUnitRules.ExpectedSpm(1170, 7.5m, 36, 28.9m).ShouldBe(8.4m);
        PumpingUnitRules.ExpectedSpm(null, 7.5m, 36, 28.9m).ShouldBeNull();
        PumpingUnitRules.ExpectedSpm(1170, 0, 36, 28.9m).ShouldBeNull();
        PumpingUnitRules.ExpectedSpm(1170, 7.5m, null, 28.9m).ShouldBeNull();
        PumpingUnitRules.ExpectedSpm(1170, 7.5m, 36, 0).ShouldBeNull();
    }

    [Fact]
    public void Strokes_are_kept_ascending_without_repeats() =>
        PumpingUnitRules.Strokes(new[] { 86m, 54m, 64m, 54m }).ShouldBe(new[] { 54m, 64m, 86m });

    [Fact]
    public void Two_units_share_a_day_when_their_days_overlap()
    {
        PumpingUnitRules.SharesADay(D(2019, 1, 1), D(2019, 3, 3), D(2019, 3, 3), null).ShouldBeTrue();
        PumpingUnitRules.SharesADay(D(2019, 1, 1), D(2019, 3, 3), D(2019, 3, 4), null).ShouldBeFalse();
        PumpingUnitRules.SharesADay(D(2019, 3, 4), null, D(2019, 1, 1), D(2019, 3, 3)).ShouldBeFalse();
        PumpingUnitRules.SharesADay(D(2019, 1, 1), null, D(2024, 1, 1), null).ShouldBeTrue();
        PumpingUnitRules.SharesADay(D(2019, 1, 1), null, D(2010, 1, 1), D(2018, 12, 31)).ShouldBeFalse();
    }

    [Fact]
    public void A_unit_stood_from_the_day_it_was_set_to_the_day_it_was_taken_off()
    {
        PumpingUnitRules.Stood(D(2019, 3, 4), null, D(2019, 3, 4)).ShouldBeTrue();
        PumpingUnitRules.Stood(D(2019, 3, 4), null, D(2019, 3, 3)).ShouldBeFalse();
        PumpingUnitRules.Stood(D(2019, 3, 4), D(2020, 1, 1), D(2020, 1, 1)).ShouldBeTrue();
        PumpingUnitRules.Stood(D(2019, 3, 4), D(2020, 1, 1), D(2020, 1, 2)).ShouldBeFalse();
    }

    [Fact]
    public void The_worst_grade_is_poor_then_fair_then_good_and_nothing_when_nothing_was_graded()
    {
        PumpingUnitRules.Worst(Grades()).ShouldBeNull();
        PumpingUnitRules.Worst(Grades((PumpingUnitPart.Brake, PartGrade.Good))).ShouldBe(PartGrade.Good);
        PumpingUnitRules.Worst(Grades((PumpingUnitPart.Brake, PartGrade.Good), (PumpingUnitPart.Belts, PartGrade.Fair))).ShouldBe(PartGrade.Fair);
        PumpingUnitRules.Worst(Grades((PumpingUnitPart.Brake, PartGrade.Fair), (PumpingUnitPart.Guards, PartGrade.Poor))).ShouldBe(PartGrade.Poor);
    }

    [Fact]
    public void A_unit_is_due_the_interval_after_its_last_inspection_or_after_it_was_set()
    {
        PumpingUnitRules.Due(D(2019, 3, 4), null, D(2026, 1, 18), 12).ShouldBe(D(2027, 1, 18));
        PumpingUnitRules.Due(D(2019, 3, 4), null, null, 12).ShouldBe(D(2020, 3, 4));
        PumpingUnitRules.Due(D(2019, 3, 4), null, D(2026, 1, 31), 1).ShouldBe(D(2026, 2, 28));
        PumpingUnitRules.Due(D(2019, 3, 4), null, D(2026, 1, 18), 6).ShouldBe(D(2026, 7, 18));
        // One that has been taken off is never due.
        PumpingUnitRules.Due(D(2019, 3, 4), D(2026, 6, 1), D(2026, 1, 18), 12).ShouldBeNull();
    }

    [Fact]
    public void Days_overdue_start_the_day_after_the_due_date()
    {
        PumpingUnitRules.DaysOverdue(D(2026, 12, 10), D(2026, 12, 11)).ShouldBe(1);
        PumpingUnitRules.DaysOverdue(D(2026, 12, 11), D(2026, 12, 11)).ShouldBeNull();
        PumpingUnitRules.DaysOverdue(D(2027, 1, 1), D(2026, 12, 11)).ShouldBeNull();
        PumpingUnitRules.DaysOverdue(null, D(2026, 12, 11)).ShouldBeNull();
    }

    [Fact]
    public void What_was_found_names_the_poor_parts_then_the_fair_ones()
    {
        var grades = Enumerable.Repeat(PartGrade.Good, PumpingUnitConsts.PartCount).ToArray();
        PumpingUnitRules.Found(grades).ShouldBe("");
        grades[(int)PumpingUnitPart.Brake] = PartGrade.Fair;
        grades[(int)PumpingUnitPart.TailBearing] = PartGrade.Poor;
        grades[(int)PumpingUnitPart.Belts] = PartGrade.Fair;
        PumpingUnitRules.Found(grades).ShouldBe("Tail bearing (Poor) · Brake (Fair) · Belts and sheaves (Fair)");
    }

    [Fact]
    public void The_twelve_parts_have_their_names_in_order() =>
        Enum.GetValues<PumpingUnitPart>().Select(PumpingUnitConsts.PartName).ShouldBe(new[]
        {
            "Brake", "Base and tie-downs", "Structure and bolts", "Alignment and level", "Bridle and polished rod", "Saddle bearing", "Tail bearing", "Wrist pins",
            "Gearbox seals", "Gearbox oil", "Belts and sheaves", "Guards and ladder"
        });
}
