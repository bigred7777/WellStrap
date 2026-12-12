using System;
using System.Collections.Generic;
using Volo.Abp.Uow;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Access;

/// <summary>
/// What users can see, kept for the length of one unit of work, which is one request. A request asks
/// for its user's scope many times; it is worked out the first time and handed back after that.
/// Nothing is kept from one request to the next, so a change to someone's access holds from their
/// next request. Within a request, the database context forgets what is kept as soon as it saves a
/// change to anything the scope is worked out from.
/// </summary>
public sealed class ScopeMemo
{
    private const string Key = "WellStrap.Access.ScopeMemo";

    /// <summary>The records the scope is worked out from. Saving a change to any of them empties the memo.</summary>
    public static readonly IReadOnlySet<Type> DependsOn = new HashSet<Type>
    {
        typeof(UserAccess), typeof(UserAccessAssignment), typeof(Well), typeof(Lease), typeof(Battery), typeof(Completion),
        typeof(CompletionAssignment)
    };

    /// <summary>One user's scope on one day.</summary>
    public sealed class Entry
    {
        public AccessSelection? Selection { get; set; }

        public (HashSet<Guid> Wells, HashSet<Guid> Batteries)? Reach { get; set; }
    }

    private readonly Dictionary<(Guid User, Guid? Tenant, DateOnly Today), Entry> _entries = new();

    /// <summary>The place for this user's scope in the unit of work; null when there is no unit of work to keep it in.</summary>
    public static Entry? For(IUnitOfWork? unitOfWork, Guid userId, Guid? tenantId, DateOnly today)
    {
        if (unitOfWork == null)
        {
            return null;
        }

        if (!unitOfWork.Items.TryGetValue(Key, out var found) || found is not ScopeMemo memo)
        {
            memo = new ScopeMemo();
            unitOfWork.Items[Key] = memo;
        }

        if (!memo._entries.TryGetValue((userId, tenantId, today), out var entry))
        {
            entry = new Entry();
            memo._entries[(userId, tenantId, today)] = entry;
        }

        return entry;
    }

    /// <summary>Whether the unit of work has kept anything.</summary>
    public static bool Has(IUnitOfWork? unitOfWork) => unitOfWork != null && unitOfWork.Items.ContainsKey(Key);

    /// <summary>Drops everything kept in the unit of work.</summary>
    public static void Forget(IUnitOfWork? unitOfWork) => unitOfWork?.Items.Remove(Key);
}
