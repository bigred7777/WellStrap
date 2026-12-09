using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Wells.Surveys;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>Writes the planned demo surveys onto the tenant's demo wells, through the same rules as a survey entered by hand.</summary>
public class DemoSurveyLoader : DomainService
{
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Survey, Guid> _surveys;
    private readonly SurveyManager _manager;

    public DemoSurveyLoader(IRepository<Well, Guid> wells, IRepository<Lease, Guid> leases, IRepository<Survey, Guid> surveys, SurveyManager manager)
    {
        _wells = wells;
        _leases = leases;
        _surveys = surveys;
        _manager = manager;
    }

    /// <summary>True when any of these wells already has a survey.</summary>
    public Task<bool> AnySurveysAsync(List<Guid> wellIds) => _surveys.AnyAsync(x => wellIds.Contains(x.WellId));

    public async Task LoadAsync(DemoSurveyPlan plan, List<Guid> demoWellIds)
    {
        var leases = (await _leases.GetListAsync()).ToDictionary(x => x.Id, x => x.Name);
        var wells = (await _wells.GetListAsync(x => demoWellIds.Contains(x.Id), includeDetails: true))
            .ToLookup(x => (leases.GetValueOrDefault(x.LeaseId, ""), x.WellNumber));
        foreach (var planned in plan.Surveys)
        {
            // A well that was renamed or deleted since the demo was loaded simply gets no survey.
            var well = wells[(planned.LeaseName, planned.WellNumber)].FirstOrDefault();
            var bore = well?.Wellbores.FirstOrDefault(x => x.Number == planned.WellboreNumber);
            if (well == null || bore == null)
            {
                continue;
            }

            var survey = await _manager.CreateAsync(
                well, bore.Id,
                new SurveyValues(planned.SurveyDate, planned.Type, planned.Company, AzimuthReference.TrueNorth, planned.VerticalSectionAzimuth, null),
                planned.IsDefinitive);
            await _manager.SetStationsAsync(survey, planned.Stations);
        }
    }
}
