using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Application.Dtos;

namespace WellheadDynamics.WellStrap.Wells;

public partial class WellsAppService
{
    public async Task<PagedResultDto<WellListItemDto>> GetListAsync(WellListInput input)
    {
        var (sort, descending) = ParseSorting(input.Sorting);
        var filter = new WellListFilter(
            input.Filter, input.OperatorId, input.LeaseId, input.StatusId, input.ClassId,
            input.LiftTypeId, input.RouteId, input.ForemanId, input.State, await Scope.VisibleWellIdsAsync());

        var query = LazyServiceProvider.GetRequiredService<IWellListQuery>();
        var (total, rows) = await query.GetAsync(filter, sort, descending, input.SkipCount, input.MaxResultCount);

        return new PagedResultDto<WellListItemDto>(total, rows.Select(x => new WellListItemDto
        {
            Id = x.Id,
            LeaseName = x.LeaseName,
            WellNumber = x.WellNumber,
            OperatorName = x.OperatorName,
            ApiNumber = x.ApiNumber,
            County = x.County,
            State = x.State,
            CompletionCount = x.CompletionCount,
            StatusName = x.StatusName,
            StatusCode = x.StatusCode,
            ClassName = x.ClassName,
            LiftTypeName = x.LiftTypeName,
            BatteryName = x.BatteryName,
            RouteName = x.RouteName,
            ForemanName = x.ForemanName
        }).ToList());
    }

    private static (WellListSort sort, bool descending) ParseSorting(string? sorting)
    {
        if (string.IsNullOrWhiteSpace(sorting))
        {
            return (WellListSort.LeaseName, false);
        }

        var parts = sorting.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var descending = parts.Length == 2 && parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase);
        var validTail = parts.Length == 1 || descending || parts[1].Equals("asc", StringComparison.OrdinalIgnoreCase);

        if (parts.Length > 2 || !validTail || !Enum.TryParse<WellListSort>(parts[0], ignoreCase: true, out var sort) ||
            !Enum.IsDefined(sort) || int.TryParse(parts[0], out _))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wells.UnknownSortField).WithData("Field", sorting);
        }

        return (sort, descending);
    }
}
