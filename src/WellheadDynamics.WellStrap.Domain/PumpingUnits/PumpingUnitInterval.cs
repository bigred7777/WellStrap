using System;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.MultiTenancy;
using Volo.Abp.SettingManagement;
using WellheadDynamics.WellStrap.Settings;

namespace WellheadDynamics.WellStrap.PumpingUnits;

/// <summary>How many months the tenant lets a pumping unit go between inspections before it is due.</summary>
public class PumpingUnitInterval : ITransientDependency
{
    private readonly ISettingManager _settings;
    private readonly ICurrentTenant _tenant;

    public PumpingUnitInterval(ISettingManager settings, ICurrentTenant tenant)
    {
        _settings = settings;
        _tenant = tenant;
    }

    public async Task<int> GetAsync()
    {
        var stored = _tenant.Id == null ? null : await _settings.GetOrNullForTenantAsync(WellStrapSettings.PumpingUnitIntervalMonths, _tenant.Id.Value, fallback: false);
        return int.TryParse(stored, out var months) && months is >= PumpingUnitConsts.MinIntervalMonths and <= PumpingUnitConsts.MaxIntervalMonths
            ? months
            : PumpingUnitConsts.DefaultIntervalMonths;
    }

    public async Task SetAsync(int months)
    {
        if (months is < PumpingUnitConsts.MinIntervalMonths or > PumpingUnitConsts.MaxIntervalMonths)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.IntervalOutOfRange);
        }

        await _settings.SetForTenantAsync(_tenant.Id ?? throw new InvalidOperationException("The interval is a tenant's."), WellStrapSettings.PumpingUnitIntervalMonths, months.ToString());
    }
}
