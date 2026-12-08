using System;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace WellheadDynamics.WellStrap.Lists;

/// <summary>Nothing refers to list entries yet.</summary>
public class ListUsageChecker : IListUsageChecker, ITransientDependency
{
    public virtual Task<bool> IsInUseAsync(ListKind kind, Guid id) => Task.FromResult(false);

    public virtual Task<bool> IsStatusInUseAsync(Guid id) => Task.FromResult(false);

    public virtual Task<bool> IsClassInUseAsync(Guid id) => Task.FromResult(false);

    public virtual Task<bool> IsLiftTypeInUseAsync(Guid id) => Task.FromResult(false);
}
