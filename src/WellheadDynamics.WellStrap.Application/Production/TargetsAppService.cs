using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Production;

/// <summary>Targets, inside the caller's access: a target on a well they cannot see is "not found".</summary>
[Authorize(WellStrapPermissions.Wells.Default)]
[Authorize(WellStrapPermissions.Production.Default)]
public class TargetsAppService : WellStrapAppService, ITargetsAppService
{
    private readonly IRepository<ProductionTarget, Guid> _targets;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly EntryCompletions _entryCompletions;
    private readonly TargetManager _manager;

    public TargetsAppService(
        IRepository<ProductionTarget, Guid> targets, IRepository<Completion, Guid> completions, EntryCompletions entryCompletions, TargetManager manager)
    {
        _targets = targets;
        _completions = completions;
        _entryCompletions = entryCompletions;
        _manager = manager;
    }

    public async Task<ListResultDto<TargetDto>> GetForWellAsync(Guid id)
    {
        var well = await Scope.WellAsync(id);
        var completions = await _entryCompletions.OfWellAsync(well.Id);
        var names = await _entryCompletions.NamesAsync(completions);
        var order = completions.ToDictionary(x => x.Id, x => x.Number);
        var targets = await _targets.GetListAsync(x => x.WellId == well.Id);
        return new ListResultDto<TargetDto>(targets
            .Where(x => names.ContainsKey(x.CompletionId))
            .OrderByDescending(x => x.From).ThenBy(x => order[x.CompletionId])
            .Select(x => Map(x, names[x.CompletionId])).ToList());
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<TargetDto> AddToCompletionAsync(Guid id, SaveTargetDto input)
    {
        var completion = await _completions.FindAsync(id) ?? throw new BusinessException(WellStrapDomainErrorCodes.Targets.UnknownCompletion);
        await Scope.WellAsync(completion.WellId);
        var target = await _manager.AddAsync(completion, Values(input));
        return Map(target, await NameAsync(completion));
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<TargetDto> UpdateAsync(Guid id, SaveTargetDto input)
    {
        var target = await TargetAsync(id);
        await _manager.UpdateAsync(target, Values(input));
        return Map(target, await NameAsync(await _completions.GetAsync(target.CompletionId)));
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task DeleteAsync(Guid id) => await _manager.DeleteAsync(await TargetAsync(id));

    /// <summary>The target, if it is on a well the caller can see.</summary>
    private async Task<ProductionTarget> TargetAsync(Guid id)
    {
        var target = await _targets.GetAsync(id);
        await Scope.WellAsync(target.WellId);
        return target;
    }

    private async Task<string> NameAsync(Completion completion) => (await _entryCompletions.NamesAsync(new[] { completion }))[completion.Id];

    private static TargetValues Values(SaveTargetDto x) => new(x.From, x.To, x.Oil, x.Water, x.Gas, x.Comment);

    private static TargetDto Map(ProductionTarget x, string completionName) => new()
    {
        Id = x.Id, CompletionId = x.CompletionId, CompletionName = completionName, From = x.From, To = x.To, Oil = x.Oil, Water = x.Water, Gas = x.Gas,
        Comment = x.Comment
    };
}
