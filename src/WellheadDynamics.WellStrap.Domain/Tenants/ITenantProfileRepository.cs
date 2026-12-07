using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace WellheadDynamics.WellStrap.Tenants;

/// <summary>
/// Reads and writes tenant profiles. Every call uses the central database,
/// whichever tenant is current.
/// </summary>
public interface ITenantProfileRepository
{
    Task<TenantProfile?> FindAsync(Guid tenantId);

    Task<List<TenantProfile>> GetListAsync();

    Task<long> GetCountAsync();

    Task InsertAsync(TenantProfile profile, bool autoSave = false);

    Task UpdateAsync(TenantProfile profile, bool autoSave = false);

    Task DeleteAsync(Guid tenantId, bool autoSave = false);
}
