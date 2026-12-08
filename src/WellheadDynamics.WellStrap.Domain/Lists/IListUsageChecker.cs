using System;
using System.Threading.Tasks;

namespace WellheadDynamics.WellStrap.Lists;

/// <summary>Answers whether a list entry is referenced by any record, so it cannot be deleted.</summary>
public interface IListUsageChecker
{
    Task<bool> IsInUseAsync(ListKind kind, Guid id);

    Task<bool> IsStatusInUseAsync(Guid id);

    Task<bool> IsClassInUseAsync(Guid id);

    Task<bool> IsLiftTypeInUseAsync(Guid id);

    Task<bool> IsStringTypeInUseAsync(Guid id);

    Task<bool> IsComponentTypeInUseAsync(Guid id);

    Task<bool> IsPlugTypeInUseAsync(Guid id);

    Task<bool> IsCementTopMethodInUseAsync(Guid id);
}
