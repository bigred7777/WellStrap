using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Lists;

/// <summary>
/// Gives every tenant its starting statuses, classes and lift types.
/// An entry is added only when its code is absent, so a tenant's own changes are never overwritten.
/// </summary>
public class DefaultListsDataSeedContributor : IDataSeedContributor, ITransientDependency
{
    private readonly IRepository<CompletionStatus, Guid> _statuses;
    private readonly IRepository<CompletionClass, Guid> _classes;
    private readonly IRepository<LiftType, Guid> _liftTypes;
    private readonly IGuidGenerator _guids;
    private readonly ICurrentTenant _currentTenant;

    public DefaultListsDataSeedContributor(
        IRepository<CompletionStatus, Guid> statuses,
        IRepository<CompletionClass, Guid> classes,
        IRepository<LiftType, Guid> liftTypes,
        IGuidGenerator guids,
        ICurrentTenant currentTenant)
    {
        _statuses = statuses;
        _classes = classes;
        _liftTypes = liftTypes;
        _guids = guids;
        _currentTenant = currentTenant;
    }

    public async Task SeedAsync(DataSeedContext context)
    {
        if (context.TenantId == null)
        {
            return;
        }

        using (_currentTenant.Change(context.TenantId))
        {
            var statusCodes = (await _statuses.GetListAsync()).Select(x => x.Code).ToHashSet();
            var order = 0;
            foreach (var (code, name, producing) in new[]
                     {
                         ("A", "Active", true),
                         ("SI", "Shut-in", false),
                         ("TA", "Temporarily abandoned", false),
                         ("PA", "Plugged and abandoned", false),
                         ("SOLD", "Sold", false)
                     })
            {
                order += 10;
                if (statusCodes.Contains(code))
                {
                    continue;
                }

                await _statuses.InsertAsync(new CompletionStatus(_guids.Create(), code, name, context.TenantId)
                {
                    IsProducing = producing,
                    IncludeInAllocation = producing,
                    SortOrder = order
                });
            }

            var classCodes = (await _classes.GetListAsync()).Select(x => x.Code).ToHashSet();
            order = 0;
            foreach (var (code, name, producing, injection) in new[]
                     {
                         ("OIL", "Oil", true, false),
                         ("GAS", "Gas", true, false),
                         ("WIW", "Water injection", false, true),
                         ("WDW", "Water disposal", false, true),
                         ("WSW", "Water supply", false, false)
                     })
            {
                order += 10;
                if (classCodes.Contains(code))
                {
                    continue;
                }

                await _classes.InsertAsync(new CompletionClass(_guids.Create(), code, name, context.TenantId)
                {
                    IsProducing = producing,
                    IsInjection = injection,
                    SortOrder = order
                });
            }

            var liftCodes = (await _liftTypes.GetListAsync()).Select(x => x.Code).ToHashSet();
            order = 0;
            foreach (var (code, name) in new[]
                     {
                         ("FLOW", "Flowing"),
                         ("ROD", "Rod pump"),
                         ("ESP", "ESP"),
                         ("GL", "Gas lift"),
                         ("PL", "Plunger lift"),
                         ("PCP", "Progressing cavity pump")
                     })
            {
                order += 10;
                if (liftCodes.Contains(code))
                {
                    continue;
                }

                await _liftTypes.InsertAsync(new LiftType(_guids.Create(), code, name, context.TenantId)
                {
                    SortOrder = order
                });
            }
        }
    }
}
