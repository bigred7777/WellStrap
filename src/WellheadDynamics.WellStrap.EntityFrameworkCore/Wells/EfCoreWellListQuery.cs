using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using WellheadDynamics.WellStrap.EntityFrameworkCore;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>
/// Reads the well list. A completion's current assignment is the one whose effective date equals
/// the latest date for that completion; this is written as a correlated maximum because SQL Server
/// and SQLite both run it, which is not true of "order by date, take the first".
/// </summary>
public class EfCoreWellListQuery : IWellListQuery, ITransientDependency
{
    private const string Escape = "\\";

    private readonly IDbContextProvider<WellStrapDbContext> _dbContextProvider;

    public EfCoreWellListQuery(IDbContextProvider<WellStrapDbContext> dbContextProvider)
    {
        _dbContextProvider = dbContextProvider;
    }

    public async Task<(long total, List<WellListRow> rows)> GetAsync(
        WellListFilter filter, WellListSort sort, bool descending, int skip, int take)
    {
        var db = await _dbContextProvider.GetDbContextAsync();

        var current =
            from a in db.CompletionAssignments
            where a.EffectiveDate == db.CompletionAssignments
                .Where(x => x.CompletionId == a.CompletionId)
                .Max(x => x.EffectiveDate)
            select a;

        var query =
            from w in db.Wells
            join l in db.Leases on w.LeaseId equals l.Id
            join o in db.Operators on l.OperatorId equals o.Id
            select new { w, l, o };

        if (filter.OnlyWellIds != null)
        {
            var only = filter.OnlyWellIds;
            query = query.Where(x => only.Contains(x.w.Id));
        }

        if (filter.OperatorId != null)
        {
            query = query.Where(x => x.l.OperatorId == filter.OperatorId);
        }

        if (filter.LeaseId != null)
        {
            query = query.Where(x => x.w.LeaseId == filter.LeaseId);
        }

        if (!string.IsNullOrWhiteSpace(filter.State))
        {
            var state = filter.State.Trim().ToUpperInvariant();
            query = query.Where(x => x.w.State == state);
        }

        if (!string.IsNullOrWhiteSpace(filter.Text))
        {
            var text = filter.Text.Trim();
            var pattern = "%" + EscapeLike(text) + "%";
            var digits = new string(text.Where(char.IsAsciiDigit).ToArray());
            var apiPattern = digits.Length >= 3 ? "%" + digits + "%" : null;
            query = query.Where(x =>
                EF.Functions.Like(x.l.Name, pattern, Escape) ||
                EF.Functions.Like(x.w.WellNumber, pattern, Escape) ||
                (apiPattern != null && x.w.ApiNumber != null && EF.Functions.Like(x.w.ApiNumber, apiPattern)));
        }

        if (filter.StatusId != null || filter.ClassId != null || filter.LiftTypeId != null ||
            filter.RouteId != null || filter.ForemanId != null)
        {
            // One completion has to meet every completion filter.
            var matching =
                from c in db.Completions
                join a in current on c.Id equals a.CompletionId
                where (filter.StatusId == null || a.StatusId == filter.StatusId)
                      && (filter.ClassId == null || a.ClassId == filter.ClassId)
                      && (filter.LiftTypeId == null || a.LiftTypeId == filter.LiftTypeId)
                      && (filter.RouteId == null || a.RouteId == filter.RouteId)
                      && (filter.ForemanId == null || a.ForemanId == filter.ForemanId)
                select c.WellId;
            query = query.Where(x => matching.Contains(x.w.Id));
        }

        var total = await query.LongCountAsync();

        var keyed = query.Select(x => new
        {
            x.w.Id,
            LeaseName = x.l.Name,
            x.w.WellNumber,
            OperatorName = x.o.Name,
            x.w.ApiNumber,
            x.w.County,
            x.w.State,
            StatusName = sort != WellListSort.StatusName
                ? null
                : (from c in db.Completions
                    join b in db.Wellbores on c.WellboreId equals b.Id
                    join a in current on c.Id equals a.CompletionId
                    join s in db.CompletionStatuses on a.StatusId equals s.Id
                    where c.WellId == x.w.Id
                    orderby b.Number, c.Number
                    select s.Name).FirstOrDefault()
        });

        var ordered = sort switch
        {
            WellListSort.WellNumber => descending ? keyed.OrderByDescending(x => x.WellNumber) : keyed.OrderBy(x => x.WellNumber),
            WellListSort.OperatorName => descending ? keyed.OrderByDescending(x => x.OperatorName) : keyed.OrderBy(x => x.OperatorName),
            WellListSort.ApiNumber => descending ? keyed.OrderByDescending(x => x.ApiNumber) : keyed.OrderBy(x => x.ApiNumber),
            WellListSort.County => descending ? keyed.OrderByDescending(x => x.County) : keyed.OrderBy(x => x.County),
            WellListSort.State => descending ? keyed.OrderByDescending(x => x.State) : keyed.OrderBy(x => x.State),
            WellListSort.StatusName => descending ? keyed.OrderByDescending(x => x.StatusName) : keyed.OrderBy(x => x.StatusName),
            _ => descending ? keyed.OrderByDescending(x => x.LeaseName) : keyed.OrderBy(x => x.LeaseName)
        };

        // The same tail on every sort keeps pages stable when the sorted column has ties.
        var page = await ordered
            .ThenBy(x => x.LeaseName).ThenBy(x => x.WellNumber).ThenBy(x => x.Id)
            .Skip(skip).Take(take)
            .ToListAsync();

        var ids = page.Select(x => x.Id).ToList();
        var details = await (
            from c in db.Completions
            join b in db.Wellbores on c.WellboreId equals b.Id
            join a in current on c.Id equals a.CompletionId
            join s in db.CompletionStatuses on a.StatusId equals s.Id
            join cl in db.CompletionClasses on a.ClassId equals cl.Id into classes
            from cl in classes.DefaultIfEmpty()
            join lt in db.LiftTypes on a.LiftTypeId equals lt.Id into lifts
            from lt in lifts.DefaultIfEmpty()
            join bt in db.Batteries on a.BatteryId equals bt.Id into batteries
            from bt in batteries.DefaultIfEmpty()
            join r in db.ListItems on a.RouteId equals r.Id into routes
            from r in routes.DefaultIfEmpty()
            join f in db.ListItems on a.ForemanId equals f.Id into foremen
            from f in foremen.DefaultIfEmpty()
            where ids.Contains(c.WellId)
            select new
            {
                c.WellId,
                WellboreNumber = b.Number,
                c.Number,
                StatusName = s.Name,
                StatusCode = s.Code,
                ClassName = cl != null ? cl.Name : null,
                LiftTypeName = lt != null ? lt.Name : null,
                BatteryName = bt != null ? bt.Name : null,
                RouteName = r != null ? r.Name : null,
                ForemanName = f != null ? f.Name : null
            }).ToListAsync();

        var byWell = details
            .GroupBy(x => x.WellId)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.WellboreNumber).ThenBy(x => x.Number).ToList());

        var rows = page.Select(x =>
        {
            byWell.TryGetValue(x.Id, out var completions);
            var first = completions?.FirstOrDefault();
            return new WellListRow
            {
                Id = x.Id,
                LeaseName = x.LeaseName,
                WellNumber = x.WellNumber,
                OperatorName = x.OperatorName,
                ApiNumber = x.ApiNumber,
                County = x.County,
                State = x.State,
                CompletionCount = completions?.Count ?? 0,
                StatusName = first?.StatusName,
                StatusCode = first?.StatusCode,
                ClassName = first?.ClassName,
                LiftTypeName = first?.LiftTypeName,
                BatteryName = first?.BatteryName,
                RouteName = first?.RouteName,
                ForemanName = first?.ForemanName
            };
        }).ToList();

        return (total, rows);
    }

    private static string EscapeLike(string text)
    {
        return text.Replace(Escape, Escape + Escape)
            .Replace("%", Escape + "%")
            .Replace("_", Escape + "_")
            .Replace("[", Escape + "[");
    }
}
