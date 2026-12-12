using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.PumpingUnits;

/// <summary>
/// Keeps what a single unit or inspection cannot know of itself: that a completion has one unit at a
/// time, that an inspection lies in its unit's days and is the only one of its date. The caller saves
/// what comes back.
/// </summary>
public class PumpingUnitManager : DomainService
{
    /// <summary>The time in the tenant's zone.</summary>
    private TenantClock TenantClock => LazyServiceProvider.LazyGetRequiredService<TenantClock>();

    private readonly IRepository<PumpingUnit, Guid> _units;
    private readonly IRepository<PumpingUnitInspection, Guid> _inspections;
    private readonly IRepository<Completion, Guid> _completions;

    public PumpingUnitManager(IRepository<PumpingUnit, Guid> units, IRepository<PumpingUnitInspection, Guid> inspections, IRepository<Completion, Guid> completions)
    {
        _units = units;
        _inspections = inspections;
        _completions = completions;
    }

    public DateOnly Today => TenantClock.Today;

    public async Task<PumpingUnit> CreateAsync(Well well, Guid completionId, PumpingUnitValues values)
    {
        var completion = await _completions.FindAsync(completionId);
        if (completion == null || completion.WellId != well.Id)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.CompletionNotOfWell);
        }

        var unit = new PumpingUnit(GuidGenerator.Create(), well.Id, completionId, values, Today, CurrentTenant.Id);
        await CheckStandsAloneAsync(unit, values.SetOn, values.TakenOff);
        return unit;
    }

    public async Task ChangeAsync(PumpingUnit unit, PumpingUnitValues values)
    {
        // Asked before the unit is changed, so a refusal leaves it as it was.
        await CheckStandsAloneAsync(unit, values.SetOn, values.TakenOff);
        await CheckInspectionsInsideAsync(unit, values.SetOn, values.TakenOff);
        unit.Set(values, Today);
    }

    public async Task TakeOffAsync(PumpingUnit unit, DateOnly takenOff)
    {
        if (takenOff >= unit.SetOn)
        {
            await CheckInspectionsInsideAsync(unit, unit.SetOn, takenOff);
        }

        unit.TakeOff(takenOff);
    }

    /// <summary>Deletes the unit and the inspections under it.</summary>
    public async Task DeleteAsync(PumpingUnit unit)
    {
        await _inspections.DeleteAsync(x => x.UnitId == unit.Id, autoSave: true);
        await _units.DeleteAsync(unit, autoSave: true);
    }

    public async Task<PumpingUnitInspection> AddInspectionAsync(PumpingUnit unit, InspectionValues values)
    {
        var inspection = new PumpingUnitInspection(GuidGenerator.Create(), unit, values, Today, CurrentTenant.Id);
        await CheckDateFreeAsync(unit, inspection.Id, values.Date);
        return inspection;
    }

    public async Task ChangeInspectionAsync(PumpingUnit unit, PumpingUnitInspection inspection, InspectionValues values)
    {
        await CheckDateFreeAsync(unit, inspection.Id, values.Date);
        inspection.Set(unit, values, Today);
    }

    private async Task CheckStandsAloneAsync(PumpingUnit unit, DateOnly setOn, DateOnly? takenOff)
    {
        if (takenOff < setOn)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.TakenOffBeforeSetOn);
        }

        var inTheWay = (await _units.GetListAsync(x => x.CompletionId == unit.CompletionId && x.Id != unit.Id))
            .Where(x => PumpingUnitRules.SharesADay(setOn, takenOff, x.SetOn, x.TakenOff)).OrderBy(x => x.SetOn).FirstOrDefault();
        if (inTheWay != null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.AnotherUnitStands)
                .WithData("Maker", inTheWay.Maker ?? "A unit").WithData("SetOn", inTheWay.SetOn.ToString("MMM d, yyyy", CultureInfo.InvariantCulture));
        }
    }

    private async Task CheckInspectionsInsideAsync(PumpingUnit unit, DateOnly setOn, DateOnly? takenOff)
    {
        var outside = (await _inspections.GetListAsync(x => x.UnitId == unit.Id)).Count(x => !PumpingUnitRules.Stood(setOn, takenOff, x.Date));
        if (outside > 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.InspectionsOutside).WithData("Count", outside);
        }
    }

    private async Task CheckDateFreeAsync(PumpingUnit unit, Guid inspectionId, DateOnly date)
    {
        if (await _inspections.AnyAsync(x => x.UnitId == unit.Id && x.Date == date && x.Id != inspectionId))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.InspectionDateTaken);
        }
    }
}
