using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Wells.Surveys;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>
/// Removes the records that hang off a well, a wellbore or a completion when it is deleted, so
/// nothing unreachable is left behind holding list entries "in use".
/// </summary>
public class WellDetailCleaner : DomainService
{
    private readonly IRepository<TubularString, Guid> _strings;
    private readonly IRepository<HoleSection, Guid> _holeSections;
    private readonly IRepository<CementJob, Guid> _cementJobs;
    private readonly IRepository<Perforation, Guid> _perforations;
    private readonly IRepository<Plug, Guid> _plugs;
    private readonly IRepository<FormationTop, Guid> _formationTops;
    private readonly IRepository<FluidLevel, Guid> _fluidLevels;
    private readonly IRepository<WellheadDynamics.WellStrap.PumpingUnits.PumpingUnit, Guid> _pumpingUnits;
    private readonly IRepository<WellheadDynamics.WellStrap.PumpingUnits.PumpingUnitInspection, Guid> _unitInspections;
    private readonly IRepository<WellEvent, Guid> _events;
    private readonly WellheadDynamics.WellStrap.Drilling.DrillingRecords _drilling;
    private readonly IRepository<WellheadDynamics.WellStrap.JobCosts.EventCost, Guid> _eventCosts;
    private readonly IRepository<WellheadDynamics.WellStrap.Partners.WellPartner, Guid> _wellPartners;
    private readonly IRepository<WellheadDynamics.WellStrap.Production.ProductionTarget, Guid> _targets;
    private readonly IRepository<CompletionAssignment, Guid> _assignments;
    private readonly IRepository<WellTest, Guid> _tests;
    private readonly IRepository<InjectionReading, Guid> _injectionReadings;
    private readonly IRepository<InjectionDailyVolume, Guid> _injectionVolumes;
    private readonly IRepository<Survey, Guid> _surveys;
    private readonly IRepository<SurveyStation, Guid> _surveyStations;

    public WellDetailCleaner(
        IRepository<TubularString, Guid> strings,
        IRepository<HoleSection, Guid> holeSections,
        IRepository<CementJob, Guid> cementJobs,
        IRepository<Perforation, Guid> perforations,
        IRepository<Plug, Guid> plugs,
        IRepository<FormationTop, Guid> formationTops,
        IRepository<FluidLevel, Guid> fluidLevels,
        IRepository<WellheadDynamics.WellStrap.PumpingUnits.PumpingUnit, Guid> pumpingUnits,
        IRepository<WellheadDynamics.WellStrap.PumpingUnits.PumpingUnitInspection, Guid> unitInspections,
        IRepository<CompletionAssignment, Guid> assignments,
        IRepository<WellTest, Guid> tests,
        IRepository<InjectionReading, Guid> injectionReadings,
        IRepository<InjectionDailyVolume, Guid> injectionVolumes,
        IRepository<Survey, Guid> surveys,
        IRepository<SurveyStation, Guid> surveyStations,
        IRepository<WellEvent, Guid> events,
        IRepository<WellheadDynamics.WellStrap.JobCosts.EventCost, Guid> eventCosts,
        IRepository<WellheadDynamics.WellStrap.Partners.WellPartner, Guid> wellPartners,
        IRepository<WellheadDynamics.WellStrap.Production.ProductionTarget, Guid> targets,
        WellheadDynamics.WellStrap.Drilling.DrillingRecords drilling)
    {
        _drilling = drilling;
        _strings = strings;
        _holeSections = holeSections;
        _cementJobs = cementJobs;
        _perforations = perforations;
        _plugs = plugs;
        _formationTops = formationTops;
        _fluidLevels = fluidLevels;
        _pumpingUnits = pumpingUnits;
        _unitInspections = unitInspections;
        _assignments = assignments;
        _tests = tests;
        _injectionReadings = injectionReadings;
        _injectionVolumes = injectionVolumes;
        _surveys = surveys;
        _surveyStations = surveyStations;
        _events = events;
        _eventCosts = eventCosts;
        _wellPartners = wellPartners;
        _targets = targets;
    }

    public async Task DeleteForWellAsync(Guid wellId, IEnumerable<Guid> completionIds)
    {
        // Cement jobs go first: they may point at a string.
        await _cementJobs.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _strings.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _holeSections.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _perforations.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _plugs.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _formationTops.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _fluidLevels.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _unitInspections.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _pumpingUnits.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _wellPartners.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _targets.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _drilling.RemoveWellAsync(wellId);
        await _eventCosts.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _events.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await DeleteSurveysAsync(await _surveys.GetListAsync(x => x.WellId == wellId));
        await DeleteAssignmentsAsync(completionIds);
    }

    public async Task DeleteForWellboreAsync(Guid wellboreId, IEnumerable<Guid> completionIds)
    {
        var ids = completionIds.ToList();
        await _cementJobs.DeleteAsync(x => x.WellboreId == wellboreId, autoSave: true);
        await _strings.DeleteAsync(x => x.WellboreId == wellboreId, autoSave: true);
        await _holeSections.DeleteAsync(x => x.WellboreId == wellboreId, autoSave: true);
        await _perforations.DeleteAsync(x => x.WellboreId == wellboreId, autoSave: true);
        await _plugs.DeleteAsync(x => x.WellboreId == wellboreId, autoSave: true);
        await _formationTops.DeleteAsync(x => x.WellboreId == wellboreId, autoSave: true);
        await _fluidLevels.DeleteAsync(x => ids.Contains(x.CompletionId), autoSave: true);
        await DeletePumpingUnitsAsync(ids);
        await _targets.DeleteAsync(x => ids.Contains(x.CompletionId), autoSave: true);
        await DeleteSurveysAsync(await _surveys.GetListAsync(x => x.WellboreId == wellboreId));
        await DeleteDrillingJobsAsync(wellboreId);
        await DeleteAssignmentsAsync(ids);
    }

    public async Task DeleteForCompletionAsync(Guid completionId)
    {
        await _strings.DeleteAsync(x => x.CompletionId == completionId, autoSave: true);
        await _perforations.DeleteAsync(x => x.CompletionId == completionId, autoSave: true);
        await _fluidLevels.DeleteAsync(x => x.CompletionId == completionId, autoSave: true);
        await DeletePumpingUnitsAsync(new List<Guid> { completionId });
        await _targets.DeleteAsync(x => x.CompletionId == completionId, autoSave: true);
        await DeleteAssignmentsAsync(new[] { completionId });
    }

    /// <summary>
    /// A deleted completion's history can no longer be reached, so it goes too: its assignments, its
    /// well tests, and its injection readings with the volumes worked out from them.
    /// </summary>
    /// <summary>A drilling job is the drilling of one wellbore, so the job's event, log and costs go with the wellbore.</summary>
    private async Task DeleteDrillingJobsAsync(Guid wellboreId)
    {
        var eventIds = await _drilling.EventsOfWellboreAsync(wellboreId);
        if (eventIds.Count == 0)
        {
            return;
        }

        await _eventCosts.DeleteAsync(x => eventIds.Contains(x.WellEventId), autoSave: true);
        await _drilling.RemoveEventsAsync(eventIds);
        await _events.DeleteAsync(x => eventIds.Contains(x.Id), autoSave: true);
    }

    /// <summary>A completion's pumping units go with it, and their inspections first.</summary>
    private async Task DeletePumpingUnitsAsync(List<Guid> completionIds)
    {
        var unitIds = (await _pumpingUnits.GetListAsync(x => completionIds.Contains(x.CompletionId))).Select(x => x.Id).ToList();
        if (unitIds.Count == 0)
        {
            return;
        }

        await _unitInspections.DeleteAsync(x => unitIds.Contains(x.UnitId), autoSave: true);
        await _pumpingUnits.DeleteAsync(x => unitIds.Contains(x.Id), autoSave: true);
    }

    private async Task DeleteAssignmentsAsync(IEnumerable<Guid> completionIds)
    {
        var ids = completionIds.ToList();
        if (ids.Count > 0)
        {
            await _assignments.DeleteAsync(x => ids.Contains(x.CompletionId), autoSave: true);
            await _tests.DeleteAsync(x => ids.Contains(x.CompletionId), autoSave: true);
            await _injectionReadings.DeleteAsync(x => ids.Contains(x.CompletionId), autoSave: true);
            await _injectionVolumes.DeleteAsync(x => ids.Contains(x.CompletionId), autoSave: true);
        }
    }

    private async Task DeleteSurveysAsync(List<Survey> surveys)
    {
        var ids = surveys.Select(x => x.Id).ToList();
        await _surveyStations.DeleteAsync(x => ids.Contains(x.SurveyId), autoSave: true);
        await _surveys.DeleteManyAsync(surveys, autoSave: true);
    }
}
