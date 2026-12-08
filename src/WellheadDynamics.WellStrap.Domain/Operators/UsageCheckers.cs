using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace WellheadDynamics.WellStrap.Operators;

/// <summary>Answers whether any completion assignment points at a battery.</summary>
public interface IBatteryUsageChecker
{
    Task<bool> IsInUseAsync(Guid batteryId);
}

/// <summary>Counts the wells on each of the given leases. Leases without wells are absent from the result.</summary>
public interface ILeaseWellCounter
{
    Task<Dictionary<Guid, int>> CountAsync(IEnumerable<Guid> leaseIds);
}

/// <summary>Nothing refers to batteries yet.</summary>
public class BatteryUsageChecker : IBatteryUsageChecker, ITransientDependency
{
    public virtual Task<bool> IsInUseAsync(Guid batteryId) => Task.FromResult(false);
}

/// <summary>There are no wells yet.</summary>
public class LeaseWellCounter : ILeaseWellCounter, ITransientDependency
{
    public virtual Task<Dictionary<Guid, int>> CountAsync(IEnumerable<Guid> leaseIds) =>
        Task.FromResult(new Dictionary<Guid, int>());
}
