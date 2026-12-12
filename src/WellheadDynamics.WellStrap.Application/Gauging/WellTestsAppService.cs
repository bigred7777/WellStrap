using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Gauging;

[Authorize(WellStrapPermissions.Gauging.Default)]
public class WellTestsAppService : WellStrapAppService, IWellTestsAppService
{
    /// <summary>A well tested within this many days counts as tested recently.</summary>
    public const int RecentDays = 35;

    private readonly IRepository<WellTest, Guid> _tests;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly IRepository<LiftType, Guid> _liftTypes;
    private readonly WellTestManager _manager;
    private readonly EntryDay _day;
    private readonly EntryCompletions _entryCompletions;
    private readonly IPermissionChecker _permissions;

    public WellTestsAppService(
        IRepository<WellTest, Guid> tests,
        IRepository<Completion, Guid> completions,
        IRepository<Well, Guid> wells,
        IRepository<Battery, Guid> batteries,
        IRepository<ListItem, Guid> items,
        IRepository<LiftType, Guid> liftTypes,
        WellTestManager manager,
        EntryDay day,
        EntryCompletions entryCompletions,
        IPermissionChecker permissions)
    {
        _tests = tests;
        _completions = completions;
        _wells = wells;
        _batteries = batteries;
        _items = items;
        _liftTypes = liftTypes;
        _manager = manager;
        _day = day;
        _entryCompletions = entryCompletions;
        _permissions = permissions;
    }

    private DateOnly Today => TenantClock.Today;

    /// <summary>A test is what a well's share of its battery rests on: saving one has the days it touches allocated again.</summary>
    private AllocationTriggers Triggers => LazyServiceProvider.GetRequiredService<AllocationTriggers>();

    [Authorize(WellStrapPermissions.Wells.Default)]
    public async Task<WellTestsDto> GetForWellAsync(Guid id)
    {
        await Scope.WellAsync(id);
        var completions = await _entryCompletions.OfWellAsync(id);
        var names = await _entryCompletions.NamesAsync(completions);
        var producing = await _entryCompletions.ClassIdsAsync(injection: false);
        var ids = completions.Select(x => x.Id).ToList();
        var tests = await _tests.GetListAsync(x => ids.Contains(x.CompletionId));
        var access = await AccessAsync();
        var byId = completions.ToDictionary(x => x.Id);
        var result = new WellTestsDto
        {
            CanEnter = access.MayEnter,
            Completions = completions.OrderBy(x => x.Number).Select(x => new EntryCompletionDto
            {
                CompletionId = x.Id,
                WellId = x.WellId,
                Name = names[x.Id],
                IsOffered = x.Current.ClassId != null && producing.Contains(x.Current.ClassId.Value)
            }).ToList()
        };
        foreach (var test in tests.OrderByDescending(x => x.Date).ThenBy(x => byId[x.CompletionId].Number))
        {
            result.Tests.Add(Map(test, names[test.CompletionId], await CanChangeAsync(access, byId[test.CompletionId], test.Date)));
        }

        return result;
    }

    [Authorize(WellStrapPermissions.Gauging.Enter)]
    public async Task<WellTestDto> SaveAsync(Guid id, SaveWellTestDto input)
    {
        var completion = await _completions.GetAsync(id);
        await Scope.WellAsync(completion.WellId);
        var access = await AccessAsync();
        var test = await _manager.SetAsync(completion, input.Date, Values(input), access.MayChangeClosed);
        await Triggers.TestChangedAsync(completion, input.Date);
        var names = await _entryCompletions.NamesAsync(new[] { completion });
        return Map(test, names[id], true);
    }

    [Authorize(WellStrapPermissions.Gauging.Enter)]
    public async Task DeleteAsync(Guid id, DeleteEntryInput input)
    {
        var completion = await _completions.GetAsync(id);
        await Scope.WellAsync(completion.WellId);
        await _manager.RemoveAsync(completion, input.Date, (await AccessAsync()).MayChangeClosed);
        await Triggers.TestChangedAsync(completion, input.Date);
    }

    public async Task<ListResultDto<TestBatteryDto>> GetBatteriesAsync()
    {
        var today = Today;
        var visible = await Scope.VisibleBatteryIdsAsync();
        var batteries = (await _batteries.GetListAsync(x => x.IsActive)).Where(x => visible == null || visible.Contains(x.Id)).ToList();
        var routeIds = batteries.Select(x => x.RouteId).Where(x => x != null).Distinct().ToList();
        var routes = (await _items.GetListAsync(x => routeIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);
        var producing = await _entryCompletions.ClassIdsAsync(injection: false);
        var waiting = await _entryCompletions.WaitingAsync(injection: false);

        // Active producing completions by the battery they flow to today.
        var completions = (await _entryCompletions.EverOfClassAsync(producing))
            .Where(x => x.Current.BatteryId != null && waiting(x.Current))
            .ToLookup(x => x.Current.BatteryId!.Value, x => x.Id);
        var ids = completions.SelectMany(x => x).ToList();
        var latest = await LatestDatesAsync(ids, today.AddDays(1));

        var rows = batteries.Select(battery =>
        {
            var dates = completions[battery.Id].Where(latest.ContainsKey).Select(x => latest[x]).ToList();
            return new TestBatteryDto
            {
                Id = battery.Id,
                Name = battery.Name,
                RouteName = battery.RouteId == null ? null : routes.GetValueOrDefault(battery.RouteId.Value),
                WellCount = completions[battery.Id].Count(),
                TestedRecently = dates.Count(x => x >= today.AddDays(-RecentDays)),
                LatestTest = dates.Count == 0 ? null : dates.Max()
            };
        });
        return new ListResultDto<TestBatteryDto>(rows
            .OrderBy(x => x.RouteName == null).ThenBy(x => x.RouteName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList());
    }

    public async Task<TestSheetDto> GetSheetAsync(Guid id, GetSheetInput input)
    {
        var battery = await Scope.BatteryAsync(id);
        CheckNotFuture(input.Date);
        return await BuildSheetAsync(battery, input.Date);
    }

    [Authorize(WellStrapPermissions.Gauging.Enter)]
    public async Task<TestSheetDto> SaveSheetAsync(Guid id, SaveTestSheetDto input)
    {
        var battery = await Scope.BatteryAsync(id);
        var date = input.Date;
        CheckNotFuture(date);
        var onBattery = await OnBatteryAsync(id, date);
        if (Version(await TestsOnAsync(onBattery.Keys.ToList(), date)) != input.Version)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.SheetChanged);
        }

        if (input.Rows.Select(x => x.CompletionId).Distinct().Count() != input.Rows.Count)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.DuplicateRow);
        }

        // Nothing is saved until every row has passed, so one bad row saves nothing.
        var access = await AccessAsync();
        foreach (var row in input.Rows)
        {
            var completion = onBattery.GetValueOrDefault(row.CompletionId)
                             ?? throw new BusinessException(WellStrapDomainErrorCodes.WellTests.NotInThisBattery);
            if (row.Remove)
            {
                await _manager.RemoveAsync(completion, date, access.MayChangeClosed, autoSave: false);
            }
            else
            {
                await _manager.SetAsync(completion, date, Values(row), access.MayChangeClosed, autoSave: false);
            }
        }

        await CurrentUnitOfWork!.SaveChangesAsync();
        foreach (var row in input.Rows)
        {
            await Triggers.TestChangedAsync(onBattery[row.CompletionId], date);
        }

        return await BuildSheetAsync(battery, date);
    }

    private void CheckNotFuture(DateOnly date)
    {
        if (date > Today)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.FutureDate);
        }
    }

    /// <summary>The completions that flowed to the battery on the date, by id.</summary>
    private async Task<Dictionary<Guid, Completion>> OnBatteryAsync(Guid batteryId, DateOnly date) =>
        (await _entryCompletions.EverOnBatteryAsync(batteryId))
        .Where(x => EntryDay.AssignmentOn(x, date)?.BatteryId == batteryId)
        .ToDictionary(x => x.Id);

    private Task<List<WellTest>> TestsOnAsync(IReadOnlyCollection<Guid> completionIds, DateOnly date) =>
        _tests.GetListAsync(x => completionIds.Contains(x.CompletionId) && x.Date == date);

    private async Task<TestSheetDto> BuildSheetAsync(Battery battery, DateOnly date)
    {
        var onBattery = await OnBatteryAsync(battery.Id, date);
        var ids = onBattery.Keys.ToList();
        var today = (await TestsOnAsync(ids, date)).ToDictionary(x => x.CompletionId);
        var waiting = await _entryCompletions.WaitingAsync(injection: false);

        // A row for each active producing completion, and for any other that was tested that day anyway.
        var shown = onBattery.Values.Where(x => today.ContainsKey(x.Id) || waiting(EntryDay.AssignmentOn(x, date))).ToList();
        var shownIds = shown.Select(x => x.Id).ToList();
        var names = await _entryCompletions.NamesAsync(shown);
        // Each well's last test before the day: its date first, then only those tests, however long the history.
        var lastDates = await LatestDatesAsync(shownIds, date);
        var dates = lastDates.Values.Distinct().ToList();
        var earlier = (await _tests.GetListAsync(x => shownIds.Contains(x.CompletionId) && dates.Contains(x.Date)))
            .Where(x => lastDates[x.CompletionId] == x.Date).ToDictionary(x => x.CompletionId);
        var liftTypes = (await _liftTypes.GetListAsync()).ToDictionary(x => x.Id, x => x.Name);
        // The sheet is the battery's, so every well on it is listed; only those the user can open are linked.
        var openable = await Scope.VisibleWellIdsAsync();
        var access = await AccessAsync();
        var isClosed = battery.IsClosedOn(date);
        var canChange = access.MayEnter && (!isClosed || access.MayChangeClosed);

        return new TestSheetDto
        {
            BatteryId = battery.Id,
            BatteryName = battery.Name,
            RouteName = battery.RouteId == null ? null : (await _items.FindAsync(battery.RouteId.Value))?.Name,
            Date = date,
            IsClosed = isClosed,
            ClosedThrough = battery.ClosedThrough,
            CanChange = canChange,
            Version = Version(today.Values),
            Rows = shown.OrderBy(x => names[x.Id], NaturalOrder.Instance).Select(x =>
            {
                earlier.TryGetValue(x.Id, out var last);
                var liftTypeId = EntryDay.AssignmentOn(x, date)!.LiftTypeId;
                return new TestSheetRowDto
                {
                    CompletionId = x.Id,
                    WellId = openable == null || openable.Contains(x.WellId) ? x.WellId : null,
                    Name = names[x.Id],
                    LiftTypeName = liftTypeId == null ? null : liftTypes.GetValueOrDefault(liftTypeId.Value),
                    LastDate = last?.Date,
                    LastOilRate = last?.OilRate,
                    LastWaterRate = last?.WaterRate,
                    LastGasRate = last?.GasRate,
                    Test = today.TryGetValue(x.Id, out var test) ? Map(test, names[x.Id], canChange) : null
                };
            }).ToList()
        };
    }

    /// <summary>The date of each completion's latest test before a day, for those that have one.</summary>
    private async Task<Dictionary<Guid, DateOnly>> LatestDatesAsync(IReadOnlyCollection<Guid> completionIds, DateOnly before)
    {
        var query = (await _tests.GetQueryableAsync())
            .Where(x => completionIds.Contains(x.CompletionId) && x.Date < before)
            .GroupBy(x => x.CompletionId)
            .Select(x => new { CompletionId = x.Key, Date = x.Max(t => t.Date) });
        return (await AsyncExecuter.ToListAsync(query)).ToDictionary(x => x.CompletionId, x => x.Date);
    }

    private record Access(bool MayEnter, bool MayChangeClosed);

    private async Task<Access> AccessAsync() => new(
        await _permissions.IsGrantedAsync(WellStrapPermissions.Gauging.Enter),
        await _permissions.IsGrantedAsync(WellStrapPermissions.Gauging.Close));

    private async Task<bool> CanChangeAsync(Access access, Completion completion, DateOnly date) =>
        access.MayEnter && (access.MayChangeClosed || await _day.ClosedThroughAsync(completion, date) == null);

    private static WellTestValues Values(SaveWellTestDto x) => new(
        x.TestHours, x.Oil, x.Water, x.Gas, x.GasInjected, x.UseForAllocation, x.TubingPressure, x.CasingPressure, x.LinePressure,
        x.Choke, x.StrokesPerMinute, x.StrokeLength, x.Comments);

    /// <summary>Stands for the day's tests of a sheet; it changes when any of them does.</summary>
    private static string Version(IEnumerable<WellTest> tests)
    {
        static string N(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture) ?? "";
        var text = new StringBuilder();
        foreach (var x in tests.OrderBy(x => x.CompletionId))
        {
            text.Append(
                $"{x.CompletionId:N}|{N(x.TestHours)}|{N(x.OilVolume)}|{N(x.WaterVolume)}|{N(x.GasVolume)}|{N(x.GasInjected)}|{N(x.OilRate)}|" +
                $"{N(x.WaterRate)}|{N(x.GasRate)}|{x.UseForAllocation}|{x.TubingPressure}|{x.CasingPressure}|{x.LinePressure}|{x.Choke}|" +
                $"{N(x.StrokesPerMinute)}|{N(x.StrokeLength)}|{x.Comments}\n");
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }

    private static WellTestDto Map(WellTest x, string completionName, bool canChange) => new()
    {
        Id = x.Id,
        CompletionId = x.CompletionId,
        CompletionName = completionName,
        Date = x.Date,
        TestHours = x.TestHours,
        OilVolume = x.OilVolume,
        WaterVolume = x.WaterVolume,
        GasVolume = x.GasVolume,
        GasInjected = x.GasInjected,
        OilRate = x.OilRate,
        WaterRate = x.WaterRate,
        GasRate = x.GasRate,
        UseForAllocation = x.UseForAllocation,
        TubingPressure = x.TubingPressure,
        CasingPressure = x.CasingPressure,
        LinePressure = x.LinePressure,
        Choke = x.Choke,
        StrokesPerMinute = x.StrokesPerMinute,
        StrokeLength = x.StrokeLength,
        Comments = x.Comments,
        CanChange = canChange
    };
}

/// <summary>Orders names so that "Unit 2" comes before "Unit 10".</summary>
public class NaturalOrder : IComparer<string>
{
    public static readonly NaturalOrder Instance = new();

    public int Compare(string? a, string? b)
    {
        a ??= "";
        b ??= "";
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
            {
                int si = i, sj = j;
                while (i < a.Length && char.IsDigit(a[i]))
                {
                    i++;
                }

                while (j < b.Length && char.IsDigit(b[j]))
                {
                    j++;
                }

                var x = a[si..i].TrimStart('0');
                var y = b[sj..j].TrimStart('0');
                var byNumber = x.Length != y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x, y);
                if (byNumber != 0)
                {
                    return byNumber;
                }
            }
            else
            {
                var byLetter = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));
                if (byLetter != 0)
                {
                    return byLetter;
                }

                i++;
                j++;
            }
        }

        return (a.Length - i).CompareTo(b.Length - j);
    }
}
