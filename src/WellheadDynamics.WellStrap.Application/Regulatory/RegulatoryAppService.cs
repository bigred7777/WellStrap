using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Content;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Regulatory;

[Authorize(WellStrapPermissions.Reports)]
[Authorize(WellStrapPermissions.Production.Default)]
public class RegulatoryAppService : WellStrapAppService, IRegulatoryAppService
{
    private readonly RegulatoryStatement _statement;
    private readonly AccessScope _scope;
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<Completion, Guid> _completions;

    public RegulatoryAppService(RegulatoryStatement statement, AccessScope scope, IRepository<Battery, Guid> batteries, IRepository<Completion, Guid> completions)
    {
        _statement = statement;
        _scope = scope;
        _batteries = batteries;
        _completions = completions;
    }

    /// <summary>
    /// Every battery of the operator is read, seen or not: a well the user can see may flow to a battery
    /// they cannot. What comes back is held to the wells and batteries they can see.
    /// </summary>
    public async Task<RegulatoryMonthDto> GetMonthAsync(GetRegulatoryMonthDto input)
    {
        var batteries = (await _batteries.GetListAsync(x => input.OperatorId == null || x.OperatorId == input.OperatorId)).Select(x => x.Id).ToList();
        var wells = await _scope.VisibleWellIdsAsync();
        var completions = wells == null
            ? null
            : (await AsyncExecuter.ToListAsync((await _completions.GetQueryableAsync()).Where(x => wells.Contains(x.WellId)).Select(x => x.Id))).ToHashSet();
        return await _statement.BuildAsync(input.Year, input.Month, batteries, completions, await _scope.VisibleBatteryIdsAsync());
    }

    public async Task<IRemoteStreamContent> GetFileAsync(GetRegulatoryMonthDto input)
    {
        var month = await GetMonthAsync(input);
        var bytes = new UTF8Encoding(false).GetBytes(RegulatoryStatement.File(month));
        return new RemoteStreamContent(new MemoryStream(bytes), $"regulatory-{input.Year:0000}-{input.Month:00}.csv", "text/csv");
    }
}
