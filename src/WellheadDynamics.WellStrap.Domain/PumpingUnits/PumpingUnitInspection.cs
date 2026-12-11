using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.PumpingUnits;

/// <summary>What was measured and seen at a unit on a day. Grades are twelve, in the order of <see cref="PumpingUnitPart"/>.</summary>
public record InspectionValues(
    DateOnly Date, string? InspectedBy, string? Company, decimal? StrokesPerMinute, decimal? StrokeLength, RunningMode? Running, decimal? RunTimePercent,
    IReadOnlyList<PartGrade> Grades, bool GearOilNeedsChanging, string? Comments);

/// <summary>A visit to a pumping unit. A grade is what a person saw; nothing here is graded by the program.</summary>
public class PumpingUnitInspection : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid UnitId { get; private set; }

    /// <summary>The unit's well, kept here so a well's inspections can be found and removed without their units.</summary>
    public Guid WellId { get; private set; }

    public DateOnly Date { get; private set; }
    public string? InspectedBy { get; private set; }
    public string? Company { get; private set; }
    public decimal? StrokesPerMinute { get; private set; }
    public decimal? StrokeLength { get; private set; }
    public RunningMode? Running { get; private set; }

    /// <summary>Percent of the time it runs, when on a timer or a controller.</summary>
    public decimal? RunTimePercent { get; private set; }

    /// <summary>Twelve digits, a grade for each part in the parts' order.</summary>
    public string GradesText { get; private set; } = new('0', PumpingUnitConsts.PartCount);

    public bool GearOilNeedsChanging { get; private set; }
    public string? Comments { get; private set; }

    public IReadOnlyList<PartGrade> Grades => GradesText.Select(x => (PartGrade)(x - '0')).ToList();

    protected PumpingUnitInspection()
    {
    }

    public PumpingUnitInspection(Guid id, PumpingUnit unit, InspectionValues values, DateOnly today, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        UnitId = unit.Id;
        WellId = unit.WellId;
        Set(unit, values, today);
    }

    public void Set(PumpingUnit unit, InspectionValues v, DateOnly today)
    {
        if (v.Date > today)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.InspectionInFuture);
        }

        if (!PumpingUnitRules.Stood(unit.SetOn, unit.TakenOff, v.Date))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.InspectionOutsideUnit);
        }

        if (v.Grades.Count != PumpingUnitConsts.PartCount || v.Grades.Any(x => !Enum.IsDefined(x)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.WrongGradeCount).WithData("Count", PumpingUnitConsts.PartCount);
        }

        if (v.RunTimePercent is < 0 or > 100)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.PercentOutOfRange);
        }

        var spm = UnitCheck.Figure(v.StrokesPerMinute, "Strokes per minute", 99);
        var stroke = UnitCheck.Figure(v.StrokeLength, "Stroke length", PumpingUnitConsts.MaxStrokeInches);
        var by = UnitCheck.Text(v.InspectedBy, PumpingUnitConsts.MaxNameLength);
        var company = UnitCheck.Text(v.Company, PumpingUnitConsts.MaxNameLength);
        var comments = UnitCheck.Text(v.Comments, PumpingUnitConsts.MaxCommentsLength);

        Date = v.Date;
        InspectedBy = by;
        Company = company;
        StrokesPerMinute = spm;
        StrokeLength = stroke;
        Running = v.Running;
        RunTimePercent = v.RunTimePercent;
        GradesText = string.Concat(v.Grades.Select(x => (int)x));
        GearOilNeedsChanging = v.GearOilNeedsChanging;
        Comments = comments;
    }
}
