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
    /// <summary>Wells per lease; with <paramref name="onlyWellIds"/>, counting only those wells.</summary>
    Task<Dictionary<Guid, int>> CountAsync(IEnumerable<Guid> leaseIds, IReadOnlyCollection<Guid>? onlyWellIds = null);
}
