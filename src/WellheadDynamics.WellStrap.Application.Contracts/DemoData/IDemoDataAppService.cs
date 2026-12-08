using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.DemoData;

public class DemoDataStatusDto
{
    /// <summary>True while the tenant has no wells.</summary>
    public bool CanLoad { get; set; }

    public long WellCount { get; set; }
}

public interface IDemoDataAppService : IApplicationService
{
    Task<DemoDataStatusDto> GetStatusAsync();

    /// <summary>Fills an empty tenant with a fictional operator's records. Refused once the tenant has a well.</summary>
    Task LoadAsync();
}
