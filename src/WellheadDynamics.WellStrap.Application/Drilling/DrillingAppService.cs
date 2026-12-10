using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Drilling;

/// <summary>
/// Daily drilling reports. Everything is inside the caller's access: a job on a well they cannot see is
/// "not found". No amount leaves here unless the caller may see job costs.
/// </summary>
[Authorize(WellStrapPermissions.Wells.Default)]
public class DrillingAppService : WellStrapAppService, IDrillingAppService
{
    private readonly IRepository<WellEvent, Guid> _events;
    private readonly IRepository<ExpenseItem, Guid> _items;
    private readonly IRepository<ServiceCompany, Guid> _companies;
    private readonly DrillingManager _manager;
    private readonly DrillingReader _reader;
    private readonly JobCostManager _costs;
    private readonly IPermissionChecker _permissions;

    public DrillingAppService(
        IRepository<WellEvent, Guid> events, IRepository<ExpenseItem, Guid> items, IRepository<ServiceCompany, Guid> companies,
        DrillingManager manager, DrillingReader reader, JobCostManager costs, IPermissionChecker permissions)
    {
        _events = events;
        _items = items;
        _companies = companies;
        _manager = manager;
        _reader = reader;
        _costs = costs;
        _permissions = permissions;
    }

    public async Task<DrillingJobPageDto> GetAsync(Guid id) => await JobPageAsync(await JobAsync(id));

    public async Task<DrillingDayPageDto> GetDayAsync(Guid id, Guid dayId) => await DayPageAsync(await JobAsync(id), dayId);

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<DrillingDayPageDto> UpdateDayAsync(Guid id, Guid dayId, SaveDrillingDayDto input)
    {
        var job = await JobAsync(id);
        await _manager.SetDayAsync(job, dayId, new DrillingDayValues(
            input.StartTime, input.Depth, input.TrueVerticalDepth, input.PresentOperations, input.MudType, input.MudWeight, input.Viscosity,
            input.PlasticViscosity, input.YieldPoint, input.WaterLoss, input.Chlorides, input.Solids, input.Comments));
        return await DayPageAsync(job, dayId);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<DrillingDayPageDto> AddLineAsync(Guid id, Guid dayId, SaveTimeLineDto input)
    {
        var job = await JobAsync(id);
        await _manager.SetLineAsync(job, dayId, null, Line(input));
        return await DayPageAsync(job, dayId);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<DrillingDayPageDto> UpdateLineAsync(Guid id, Guid lineId, SaveTimeLineDto input)
    {
        var job = await JobAsync(id);
        var dayId = await _manager.DayOfLineAsync(job, lineId);
        await _manager.SetLineAsync(job, dayId, lineId, Line(input));
        return await DayPageAsync(job, dayId);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<DrillingDayPageDto> DeleteLineAsync(Guid id, Guid lineId)
    {
        var job = await JobAsync(id);
        return await DayPageAsync(job, await _manager.RemoveLineAsync(job, lineId));
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<DrillingJobPageDto> AddBitAsync(Guid id, SaveBitDto input)
    {
        var job = await JobAsync(id);
        await _manager.SetBitAsync(job, null, Bit(input));
        return await JobPageAsync(job);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<DrillingJobPageDto> UpdateBitAsync(Guid id, Guid bitId, SaveBitDto input)
    {
        var job = await JobAsync(id);
        await _manager.SetBitAsync(job, bitId, Bit(input));
        return await JobPageAsync(job);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<DrillingJobPageDto> DeleteBitAsync(Guid id, Guid bitId)
    {
        var job = await JobAsync(id);
        await _manager.RemoveBitAsync(job, bitId);
        return await JobPageAsync(job);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<DrillingDayPageDto> AddRunAsync(Guid id, Guid dayId, SaveBitRunDto input)
    {
        var job = await JobAsync(id);
        await _manager.SetRunAsync(job, dayId, null, Run(input));
        return await DayPageAsync(job, dayId);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<DrillingDayPageDto> UpdateRunAsync(Guid id, Guid runId, SaveBitRunDto input)
    {
        var job = await JobAsync(id);
        var dayId = (await _manager.RunAsync(job, runId)).WellEventDayId;
        await _manager.SetRunAsync(job, dayId, runId, Run(input));
        return await DayPageAsync(job, dayId);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<DrillingDayPageDto> DeleteRunAsync(Guid id, Guid runId)
    {
        var job = await JobAsync(id);
        return await DayPageAsync(job, await _manager.RemoveRunAsync(job, runId));
    }

    private static TimeLineValues Line(SaveTimeLineDto x) => new(x.To, x.OperationId, x.Description, x.Depth);

    private static BitValues Bit(SaveBitDto x) => new(x.Number, x.Size, x.Make, x.Type, x.SerialNumber, x.DepthIn, x.DepthOut, x.Comments);

    private static BitRunValues Run(SaveBitRunDto x) => new(x.BitId, x.Hours, x.Feet, x.WeightOnBit, x.RotaryRpm, x.MotorRpm);

    /// <summary>The event, if it is on a well the caller can see and is a drilling job.</summary>
    private async Task<WellEvent> JobAsync(Guid id)
    {
        var e = await _events.FindAsync(id);
        if (e == null || !await Scope.CanSeeWellAsync(e.WellId))
        {
            throw new EntityNotFoundException(typeof(WellEvent), id);
        }

        DrillingManager.CheckIsJob(e);
        return e;
    }

    private Task<bool> MaySeeCostsAsync() => _permissions.IsGrantedAsync(WellStrapPermissions.JobCosts.Default);

    private async Task<DrillingJobPageDto> JobPageAsync(WellEvent job)
    {
        var data = await _reader.OfEventAsync(job);
        var dto = new DrillingJobPageDto
        {
            EventId = job.Id, WellId = job.WellId, ProposedDepth = data.Job.ProposedDepth,
            Days = data.Days.Select(x => new DrillingDayRowDto
            {
                DayId = x.Day.Id, Number = x.Number, Date = x.Day.WorkDate, DaysFromSpud = x.DaysFromSpud, Depth = x.Figures?.Depth, Made = x.Made,
                PresentOperations = x.Figures?.PresentOperations, MudWeight = x.Figures?.MudWeight, Hours = x.Day.Hours
            }).ToList(),
            Bits = data.Bits.Select(x => Map(x, data)).ToList()
        };

        if (await MaySeeCostsAsync())
        {
            var costs = await _costs.OfEventAsync(job.Id);
            var byDay = costs.ToLookup(x => x.WellEventDayId);
            var toDate = 0m;
            foreach (var row in dto.Days)
            {
                row.Cost = byDay[row.DayId].Sum(x => x.Amount);
                toDate += row.Cost.Value;
                row.CostToDate = toDate;
            }

            var itemIds = costs.Select(x => x.ExpenseItemId).Distinct().ToList();
            var classes = (await _items.GetListAsync(x => itemIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.DrillingClass);
            dto.CostsByClass = costs.GroupBy(x => classes.GetValueOrDefault(x.ExpenseItemId))
                .OrderBy(x => x.Key == null).ThenBy(x => x.Key)
                .Select(x => new CostByClassDto { Class = x.Key, Amount = x.Sum(c => c.Amount) }).ToList();
        }

        return dto;
    }

    private async Task<DrillingDayPageDto> DayPageAsync(WellEvent job, Guid dayId)
    {
        var data = await _reader.OfEventAsync(job);
        var index = data.Days.ToList().FindIndex(x => x.Day.Id == dayId);
        if (index < 0)
        {
            throw new EntityNotFoundException(typeof(WellEventDay), dayId);
        }

        var day = data.Days[index];
        var well = await Scope.WellAsync(job.WellId);
        var start = day.StartTime;
        var previousEnd = 0;
        var dto = new DrillingDayPageDto
        {
            EventId = job.Id, WellId = job.WellId, WellName = await WellNameAsync(well), EventSummary = job.Summary, Contractor = job.Contractor,
            Rig = data.Job.Rig, Supervisor = data.Job.Supervisor,
            DayId = day.Day.Id, Number = day.Number, Date = day.Day.WorkDate,
            PreviousDayId = index > 0 ? data.Days[index - 1].Day.Id : null,
            NextDayId = index < data.Days.Count - 1 ? data.Days[index + 1].Day.Id : null,
            Hours = day.Day.Hours, Summary = day.Day.Narrative, StartTime = start,
            Depth = day.Figures?.Depth, TrueVerticalDepth = day.Figures?.TrueVerticalDepth, Made = day.Made,
            PresentOperations = day.Figures?.PresentOperations, MudType = day.Figures?.MudType, MudWeight = day.Figures?.MudWeight,
            Viscosity = day.Figures?.Viscosity, PlasticViscosity = day.Figures?.PlasticViscosity, YieldPoint = day.Figures?.YieldPoint,
            WaterLoss = day.Figures?.WaterLoss, Chlorides = day.Figures?.Chlorides, Solids = day.Figures?.Solids, Comments = day.Figures?.Comments,
            LogHours = day.LogHours,
            Bits = data.Bits.Select(x => Map(x, data)).ToList()
        };

        for (var i = 0; i < day.Lines.Count; i++)
        {
            var line = day.Lines[i];
            dto.Lines.Add(new TimeLineDto
            {
                Id = line.Id, From = DrillingRules.Clock(start, previousEnd), To = DrillingRules.Clock(start, line.EndMinutes),
                IsNextDay = DrillingRules.IsNextDay(start, line.EndMinutes), Hours = day.LineHours[i], OperationId = line.DrillingOperationId,
                OperationName = data.OperationName(line.DrillingOperationId), Description = line.Description, Depth = line.Depth
            });
            previousEnd = line.EndMinutes;
        }

        var bits = data.Bits.ToDictionary(x => x.Id);
        dto.Runs = day.Runs.Where(x => bits.ContainsKey(x.DrillBitId)).OrderBy(x => bits[x.DrillBitId].Number).Select(x =>
        {
            var toDate = data.ToDate(x.DrillBitId, day);
            return new BitRunDto
            {
                Id = x.Id, BitId = x.DrillBitId, BitNumber = bits[x.DrillBitId].Number, BitLabel = Label(bits[x.DrillBitId]), Hours = x.Hours, Feet = x.Feet,
                WeightOnBit = x.WeightOnBit, RotaryRpm = x.RotaryRpm, MotorRpm = x.MotorRpm, HoursToDate = toDate.Hours, FeetToDate = toDate.Feet
            };
        }).ToList();

        if (await MaySeeCostsAsync())
        {
            var costs = await _costs.OfEventAsync(job.Id);
            var through = data.Days.Take(index + 1).Select(x => x.Day.Id).ToHashSet();
            var today = costs.Where(x => x.WellEventDayId == dayId).ToList();
            var itemIds = today.Select(x => x.ExpenseItemId).Distinct().ToList();
            var companyIds = today.Where(x => x.ServiceCompanyId != null).Select(x => x.ServiceCompanyId!.Value).Distinct().ToList();
            var items = (await _items.GetListAsync(x => itemIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);
            var companies = (await _companies.GetListAsync(x => companyIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);
            dto.CostsToday = today.Select(x => new DayCostDto
            {
                ExpenseItemName = items.GetValueOrDefault(x.ExpenseItemId) ?? "", Amount = x.Amount, Comment = x.Comment,
                ServiceCompanyName = x.ServiceCompanyId == null ? null : companies.GetValueOrDefault(x.ServiceCompanyId.Value)
            }).OrderBy(x => x.ExpenseItemName, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Amount).ToList();
            dto.CostToday = today.Sum(x => x.Amount);
            dto.CostToDate = costs.Where(x => through.Contains(x.WellEventDayId)).Sum(x => x.Amount);
        }

        return dto;
    }

    private async Task<string> WellNameAsync(Well well)
    {
        var lease = await LazyServiceProvider.LazyGetRequiredService<IRepository<Operators.Lease, Guid>>().GetAsync(well.LeaseId);
        return $"{lease.Name} # {well.WellNumber}";
    }

    private static string Label(DrillBit bit)
    {
        var size = bit.Size == null ? null : $"{bit.Size.Value.ToString("0.###", CultureInfo.InvariantCulture)} in";
        var what = string.Join(" ", new[] { size, bit.Type }.Where(x => !string.IsNullOrEmpty(x)));
        return what.Length == 0 ? bit.Number.ToString(CultureInfo.InvariantCulture) : $"{bit.Number} · {what}";
    }

    private static DrillBitDto Map(DrillBit bit, DrillingJobData data)
    {
        var totals = data.TotalsOf(bit);
        return new DrillBitDto
        {
            Id = bit.Id, Number = bit.Number, Size = bit.Size, Make = bit.Make, Type = bit.Type, SerialNumber = bit.SerialNumber, DepthIn = bit.DepthIn,
            DepthOut = bit.DepthOut, Comments = bit.Comments, Label = Label(bit), Hours = totals.Hours, Feet = totals.Feet, FeetPerHour = totals.FeetPerHour,
            RunCount = data.RunsOf(bit.Id).Count(), Mismatch = DrillingRules.Mismatch(bit.DepthIn, bit.DepthOut, totals.Feet)
        };
    }
}
