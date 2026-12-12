using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>
/// The rules about the day of an entry made against a completion (a well test, an injection reading):
/// not after today, and not on a day its battery has closed.
/// </summary>
public class EntryDay : DomainService
{
    /// <summary>The time in the tenant's zone.</summary>
    private TenantClock TenantClock => LazyServiceProvider.LazyGetRequiredService<TenantClock>();

    private readonly IRepository<Battery, Guid> _batteries;

    public EntryDay(IRepository<Battery, Guid> batteries)
    {
        _batteries = batteries;
    }

    public DateOnly Today => TenantClock.Today;

    /// <summary>How the completion stood on a date: its status, class and battery then. Null before its first assignment.</summary>
    public static CompletionAssignment? AssignmentOn(Completion completion, DateOnly date) =>
        completion.Assignments.Where(x => x.EffectiveDate <= date).OrderByDescending(x => x.EffectiveDate).FirstOrDefault();

    /// <summary>
    /// The date through which entries of this completion on this date are closed, if they are: that of the
    /// battery it flowed to on the date. A completion with no battery then is never closed.
    /// </summary>
    public async Task<DateOnly?> ClosedThroughAsync(Completion completion, DateOnly date)
    {
        var batteryId = AssignmentOn(completion, date)?.BatteryId;
        if (batteryId == null)
        {
            return null;
        }

        var battery = await _batteries.FindAsync(batteryId.Value);
        return battery != null && battery.IsClosedOn(date) ? battery.ClosedThrough : null;
    }

    public async Task CheckAsync(Completion completion, DateOnly date, bool mayChangeClosed)
    {
        if (date > Today)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.FutureDate);
        }

        var closedThrough = mayChangeClosed ? null : await ClosedThroughAsync(completion, date);
        if (closedThrough != null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.PeriodClosed)
                .WithData("Through", closedThrough.Value.ToString("MMM d, yyyy"));
        }
    }
}
