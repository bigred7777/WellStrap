using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.DemoData;

public class DemoDataStatusDto
{
    /// <summary>True while the tenant has no wells.</summary>
    public bool CanLoad { get; set; }

    public long WellCount { get; set; }

    /// <summary>True when the tenant has demo wells and none of them has a string or a hole section yet.</summary>
    public bool CanAddDetail { get; set; }

    /// <summary>True when the tenant has demo batteries and none of them has a tank, a meter or a direct entry yet.</summary>
    public bool CanAddGauging { get; set; }

    /// <summary>True when the tenant has demo wells and none of them has a well test or an injection reading yet.</summary>
    public bool CanAddTests { get; set; }

    /// <summary>True when batteries have production figures and none of it has been shared among wells yet.</summary>
    public bool CanAddAllocations { get; set; }

    /// <summary>True when there are demo wells and none of them has a directional survey yet.</summary>
    public bool CanAddSurveys { get; set; }

    /// <summary>True when there are demo wells and none of them has a well event yet.</summary>
    public bool CanAddEvents { get; set; }
}

public interface IDemoDataAppService : IApplicationService
{
    Task<DemoDataStatusDto> GetStatusAsync();

    /// <summary>Fills an empty tenant with a fictional operator's records. Refused once the tenant has a well.</summary>
    Task LoadAsync();

    /// <summary>Adds downhole records to demo wells loaded before well detail existed. Refused once they have any.</summary>
    Task AddDetailAsync();

    /// <summary>Adds tanks, meters and ninety days of gauging to demo batteries loaded before gauging existed. Refused once they have any.</summary>
    Task AddGaugingAsync();

    /// <summary>Adds a year of well tests and ninety days of injection readings to demo wells loaded before those existed. Refused once they have any.</summary>
    Task AddTestsAsync();

    /// <summary>
    /// Shares out among the wells what batteries were gauged to have made before allocation existed.
    /// Refused when there is nothing gauged, or once anything has been allocated.
    /// </summary>
    Task AddAllocationsAsync();

    /// <summary>Adds directional surveys to a handful of the demo wells. Refused when any demo well already has one.</summary>
    Task AddSurveysAsync();

    /// <summary>
    /// Adds two years of well events to the demo wells: outages, rig jobs, and six wells down now. The open
    /// days their downtime covers are allocated again. Refused when any demo well already has an event.
    /// </summary>
    Task AddEventsAsync();
}
