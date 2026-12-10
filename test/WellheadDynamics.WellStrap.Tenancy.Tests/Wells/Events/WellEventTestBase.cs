using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Tenancy.Reports;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Tenancy.Wells.Events;

public abstract class WellEventTestBase : ReportTestBase
{
    protected WellEventManager Events => GetRequiredService<WellEventManager>();
    protected IRepository<WellEvent, Guid> EventRepository => GetRequiredService<IRepository<WellEvent, Guid>>();

    /// <summary>A moment on a day before today, so that it is never in the future. Never ask for 0 days: early in the day that is still to come.</summary>
    protected static DateTime Ago(int days, int hour, int minute = 0) => DateTime.Today.AddDays(-days).AddHours(hour).AddMinutes(minute);

    protected async Task<Guid> ItemAsync(ListKind kind, string name) =>
        (await GetRequiredService<IRepository<ListItem, Guid>>().GetListAsync(x => x.Kind == kind)).Single(x => x.Name == name).Id;

    protected Task<Guid> ReasonAsync(string name = "Rod part") => ItemAsync(ListKind.EventReason, name);

    protected async Task<WellEvent> StoredEventAsync(Guid id) => await EventRepository.GetAsync(id);
}
