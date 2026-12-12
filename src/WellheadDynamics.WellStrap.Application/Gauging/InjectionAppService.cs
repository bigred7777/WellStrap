using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Gauging;

[Authorize(WellStrapPermissions.Gauging.Default)]
public class InjectionAppService : WellStrapAppService, IInjectionAppService
{
    /// <summary>The most days of a well's injection sent to its tab.</summary>
    public const int MaxWellDays = 400;

    private readonly IRepository<InjectionReading, Guid> _readings;
    private readonly IRepository<InjectionDailyVolume, Guid> _volumes;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly InjectionManager _manager;
    private readonly InjectionCalculator _calculator;
    private readonly EntryDay _day;
    private readonly EntryCompletions _entryCompletions;
    private readonly IPermissionChecker _permissions;

    public InjectionAppService(
        IRepository<InjectionReading, Guid> readings,
        IRepository<InjectionDailyVolume, Guid> volumes,
        IRepository<Completion, Guid> completions,
        IRepository<Well, Guid> wells,
        IRepository<ListItem, Guid> items,
        InjectionManager manager,
        InjectionCalculator calculator,
        EntryDay day,
        EntryCompletions entryCompletions,
        IPermissionChecker permissions)
    {
        _readings = readings;
        _volumes = volumes;
        _completions = completions;
        _wells = wells;
        _items = items;
        _manager = manager;
        _calculator = calculator;
        _day = day;
        _entryCompletions = entryCompletions;
        _permissions = permissions;
    }

    private DateOnly Today => TenantClock.Today;

    [Authorize(WellStrapPermissions.Wells.Default)]
    public async Task<WellInjectionDto> GetForWellAsync(Guid id)
    {
        await Scope.WellAsync(id);
        var completions = await _entryCompletions.OfWellAsync(id);
        var names = await _entryCompletions.NamesAsync(completions);
        var injecting = await _entryCompletions.ClassIdsAsync(injection: true);
        var ids = completions.Select(x => x.Id).ToList();
        var byId = completions.ToDictionary(x => x.Id);
        var latest = (await _volumes.GetQueryableAsync())
            .Where(x => ids.Contains(x.CompletionId)).OrderByDescending(x => x.Date).Take(MaxWellDays);
        var volumes = (await AsyncExecuter.ToListAsync(latest))
            .OrderByDescending(x => x.Date).ThenBy(x => byId[x.CompletionId].Number).ThenBy(x => x.Product).ToList();
        var from = volumes.Count == 0 ? DateOnly.MinValue : volumes[^1].Date;
        var readings = (await _readings.GetListAsync(x => ids.Contains(x.CompletionId) && x.Date >= from))
            .ToDictionary(x => (x.CompletionId, x.Product, x.Date));
        var access = await AccessAsync();

        var result = new WellInjectionDto
        {
            CanEnter = access.MayEnter,
            Completions = completions.OrderBy(x => x.Number).Select(x => new EntryCompletionDto
            {
                CompletionId = x.Id,
                WellId = x.WellId,
                Name = names[x.Id],
                IsOffered = x.Current.ClassId != null && injecting.Contains(x.Current.ClassId.Value)
            }).ToList()
        };
        foreach (var volume in volumes)
        {
            readings.TryGetValue((volume.CompletionId, volume.Product, volume.Date), out var reading);
            result.Days.Add(Map(
                volume.CompletionId, names[volume.CompletionId], volume.Product, volume.Date, reading, volume,
                await CanChangeAsync(access, byId[volume.CompletionId], volume.Date)));
        }

        return result;
    }

    [Authorize(WellStrapPermissions.Gauging.Enter)]
    public async Task<InjectionDayDto> SaveAsync(Guid id, SaveInjectionReadingDto input)
    {
        var completion = await _completions.GetAsync(id);
        await Scope.WellAsync(completion.WellId);
        var reading = await _manager.SetAsync(completion, input.Product, input.Date, Values(input), (await AccessAsync()).MayChangeClosed);
        await _calculator.ChangedAsync(id, input.Product, input.Date);
        var volume = await _volumes.FirstOrDefaultAsync(x =>
            x.CompletionId == id && x.Product == input.Product && x.Date == input.Date);
        var names = await _entryCompletions.NamesAsync(new[] { completion });
        return Map(id, names[id], input.Product, input.Date, reading, volume, true);
    }

    [Authorize(WellStrapPermissions.Gauging.Enter)]
    public async Task DeleteAsync(Guid id, DeleteInjectionInput input)
    {
        var completion = await _completions.GetAsync(id);
        await Scope.WellAsync(completion.WellId);
        await _manager.RemoveAsync(completion, input.Product, input.Date, (await AccessAsync()).MayChangeClosed);
        await _calculator.ChangedAsync(id, input.Product, input.Date);
    }

    public async Task<InjectionSheetDto> GetSheetAsync(GetInjectionSheetInput input)
    {
        CheckNotFuture(input.Date);
        return await BuildSheetAsync(input.Date);
    }

    [Authorize(WellStrapPermissions.Gauging.Enter)]
    public async Task<InjectionSheetDto> SaveSheetAsync(SaveInjectionSheetDto input)
    {
        var date = input.Date;
        CheckNotFuture(date);
        if (Version(await _readings.GetListAsync(x => x.Date == date)) != input.Version)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.SheetChanged);
        }

        if (input.Rows.Select(x => (x.CompletionId, x.Product)).Distinct().Count() != input.Rows.Count)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.DuplicateRow);
        }

        // Nothing is saved until every row has passed, so one bad row saves nothing.
        var access = await AccessAsync();
        var ids = input.Rows.Select(x => x.CompletionId).Distinct().ToList();
        var completions = (await _entryCompletions.ByIdsAsync(ids)).ToDictionary(x => x.Id);
        var visible = await Scope.VisibleWellIdsAsync();
        foreach (var row in input.Rows)
        {
            var completion = completions.GetValueOrDefault(row.CompletionId)
                             ?? throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(Completion), row.CompletionId);
            if (visible != null && !visible.Contains(completion.WellId))
            {
                throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(Completion), row.CompletionId);
            }

            if (row.Remove)
            {
                await _manager.RemoveAsync(completion, row.Product, date, access.MayChangeClosed, autoSave: false);
            }
            else
            {
                await _manager.SetAsync(completion, row.Product, date, Values(row), access.MayChangeClosed, autoSave: false);
            }
        }

        await CurrentUnitOfWork!.SaveChangesAsync();
        foreach (var row in input.Rows)
        {
            await _calculator.ChangedAsync(row.CompletionId, row.Product, date);
        }

        return await BuildSheetAsync(date);
    }

    private void CheckNotFuture(DateOnly date)
    {
        if (date > Today)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.FutureDate);
        }
    }

    private async Task<InjectionSheetDto> BuildSheetAsync(DateOnly date)
    {
        var today = await _readings.GetListAsync(x => x.Date == date);
        var injecting = await _entryCompletions.ClassIdsAsync(injection: true);

        var waiting = await _entryCompletions.WaitingAsync(injection: true);

        // Active completions that inject on the date, and any other that was read that day anyway.
        var byClass = (await _entryCompletions.EverOfClassAsync(injecting)).Where(x => waiting(EntryDay.AssignmentOn(x, date))).ToList();
        var extraIds = today.Select(x => x.CompletionId).Except(byClass.Select(x => x.Id)).Distinct().ToList();
        // The sheet is by well, not by battery: someone limited sees only their own wells on it.
        var visible = await Scope.VisibleWellIdsAsync();
        var completions = byClass.Concat(await _entryCompletions.ByIdsAsync(extraIds))
            .Where(x => visible == null || visible.Contains(x.WellId)).ToList();
        var ids = completions.Select(x => x.Id).ToList();
        var names = await _entryCompletions.NamesAsync(completions);

        // Each meter's last reading before the day: its date first, then only those readings, however long
        // the history. A completion that has never been read is offered for water.
        var lastQuery = (await _readings.GetQueryableAsync())
            .Where(x => ids.Contains(x.CompletionId) && x.Date < date)
            .GroupBy(x => new { x.CompletionId, x.Product })
            .Select(x => new { x.Key.CompletionId, x.Key.Product, Date = x.Max(r => r.Date) });
        var lastDates = (await AsyncExecuter.ToListAsync(lastQuery)).ToDictionary(x => (x.CompletionId, x.Product), x => x.Date);
        var dates = lastDates.Values.Distinct().ToList();
        var earlier = (await _readings.GetListAsync(x => ids.Contains(x.CompletionId) && dates.Contains(x.Date)))
            .Where(x => lastDates.GetValueOrDefault((x.CompletionId, x.Product)) == x.Date)
            .ToDictionary(x => (x.CompletionId, x.Product));
        var todayByMeter = today.ToDictionary(x => (x.CompletionId, x.Product));
        var volumes = (await _volumes.GetListAsync(x => ids.Contains(x.CompletionId) && x.Date == date))
            .ToDictionary(x => (x.CompletionId, x.Product));
        var meters = earlier.Keys.Concat(todayByMeter.Keys).Concat(volumes.Keys).Distinct().ToLookup(x => x.CompletionId, x => x.Product);

        var routeIds = completions.Select(x => EntryDay.AssignmentOn(x, date)?.RouteId).Where(x => x != null).Distinct().ToList();
        var routes = (await _items.GetListAsync(x => routeIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);
        var access = await AccessAsync();
        var rows = new List<InjectionSheetRowDto>();
        foreach (var completion in completions)
        {
            var routeId = EntryDay.AssignmentOn(completion, date)?.RouteId;
            var closedThrough = await _day.ClosedThroughAsync(completion, date);
            var products = meters[completion.Id].DefaultIfEmpty(InjectionProduct.Water).OrderBy(x => x);
            foreach (var product in products)
            {
                var key = (completion.Id, product);
                earlier.TryGetValue(key, out var last);
                todayByMeter.TryGetValue(key, out var reading);
                volumes.TryGetValue(key, out var volume);
                rows.Add(new InjectionSheetRowDto
                {
                    CompletionId = completion.Id,
                    WellId = completion.WellId,
                    Name = names[completion.Id],
                    Product = product,
                    RouteId = routeId,
                    RouteName = routeId == null ? null : routes.GetValueOrDefault(routeId.Value),
                    ClosedThrough = closedThrough,
                    CanChange = access.MayEnter && (closedThrough == null || access.MayChangeClosed),
                    LastDate = last?.Date,
                    LastReading = last?.Reading,
                    Reading = reading?.Reading,
                    Adjustment = reading?.Adjustment,
                    TubingPressure = reading?.TubingPressure,
                    CasingPressure = reading?.CasingPressure,
                    Comments = reading?.Comments,
                    Volume = volume?.Volume,
                    IsEstimated = volume?.IsEstimated ?? false
                });
            }
        }

        return new InjectionSheetDto
        {
            Date = date,
            CanEnter = access.MayEnter,
            Version = Version(today),
            Rows = rows
                .OrderBy(x => x.RouteName == null).ThenBy(x => x.RouteName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Name, NaturalOrder.Instance).ThenBy(x => x.Product)
                .ToList()
        };
    }

    private record Access(bool MayEnter, bool MayChangeClosed);

    private async Task<Access> AccessAsync() => new(
        await _permissions.IsGrantedAsync(WellStrapPermissions.Gauging.Enter),
        await _permissions.IsGrantedAsync(WellStrapPermissions.Gauging.Close));

    private async Task<bool> CanChangeAsync(Access access, Completion completion, DateOnly date) =>
        access.MayEnter && (access.MayChangeClosed || await _day.ClosedThroughAsync(completion, date) == null);

    private static InjectionValues Values(SaveInjectionReadingDto x) => new(
        x.Reading ?? throw new BusinessException(WellStrapDomainErrorCodes.Gauging.ReadingMissing),
        x.Adjustment, x.TubingPressure, x.CasingPressure, x.Comments);

    /// <summary>Stands for a day's injection readings; it changes when any of them does.</summary>
    private static string Version(IEnumerable<InjectionReading> readings)
    {
        static string N(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture) ?? "";
        var text = new StringBuilder();
        foreach (var x in readings.OrderBy(x => x.CompletionId).ThenBy(x => x.Product))
        {
            text.Append($"{x.CompletionId:N}|{(int)x.Product}|{N(x.Reading)}|{N(x.Adjustment)}|{x.TubingPressure}|{x.CasingPressure}|{x.Comments}\n");
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }

    private static InjectionDayDto Map(
        Guid completionId, string name, InjectionProduct product, DateOnly date, InjectionReading? reading,
        InjectionDailyVolume? volume, bool canChange) => new()
    {
        CompletionId = completionId,
        CompletionName = name,
        Product = product,
        Date = date,
        Reading = reading?.Reading,
        Adjustment = reading?.Adjustment,
        TubingPressure = reading?.TubingPressure,
        CasingPressure = reading?.CasingPressure,
        Comments = reading?.Comments,
        Volume = volume?.Volume,
        IsEstimated = volume?.IsEstimated ?? false,
        CanChange = canChange
    };
}
