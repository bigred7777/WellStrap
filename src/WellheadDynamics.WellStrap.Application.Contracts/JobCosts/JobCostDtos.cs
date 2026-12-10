using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.JobCosts;

/// <summary>An event's costs: its AFE, its lines day by day and their totals. Sent only to those who may see job costs.</summary>
public class EventCostsDto
{
    public Guid EventId { get; set; }
    public string? AfeNumber { get; set; }
    public decimal? AfeAmount { get; set; }

    /// <summary>The sum of every line of the event.</summary>
    public decimal Spent { get; set; }

    /// <summary>The AFE amount less what is spent; negative when over. Null without an AFE amount.</summary>
    public decimal? Remaining { get; set; }

    /// <summary>Spent as a percentage of the AFE amount, to one decimal. Null without an AFE amount.</summary>
    public decimal? PercentSpent { get; set; }

    /// <summary>Every day of the event's log, in date order, with or without cost lines.</summary>
    public List<CostDayDto> Days { get; set; } = new();

    /// <summary>The event's spending by expense item, largest first.</summary>
    public List<CostByItemDto> ByExpenseItem { get; set; } = new();

    /// <summary>Set when another event the caller can see carries the same AFE number.</summary>
    public SharedAfeDto? SharedAfe { get; set; }
}

public class CostDayDto
{
    public Guid DayId { get; set; }
    public DateOnly WorkDate { get; set; }
    public decimal? Hours { get; set; }
    public decimal Total { get; set; }

    /// <summary>In the order they were entered.</summary>
    public List<CostLineDto> Lines { get; set; } = new();
}

public class CostLineDto : EntityDto<Guid>
{
    public Guid ExpenseItemId { get; set; }
    public string ExpenseItemName { get; set; } = null!;
    public string? ExpenseItemCode { get; set; }

    /// <summary>Dollars and cents; negative for a credit.</summary>
    public decimal Amount { get; set; }

    public Guid? ServiceCompanyId { get; set; }
    public string? ServiceCompanyName { get; set; }
    public string? Comment { get; set; }
}

public class CostByItemDto
{
    public string Name { get; set; } = null!;
    public string? Code { get; set; }
    public decimal Amount { get; set; }
}

/// <summary>An AFE across the events that carry its number.</summary>
public class SharedAfeDto
{
    /// <summary>How many events the caller can see carry the number, this one included.</summary>
    public int EventCount { get; set; }

    public decimal Spent { get; set; }

    /// <summary>The largest AFE amount among those events: one budget, however many times it was typed.</summary>
    public decimal? Budget { get; set; }

    /// <summary>True when the caller's access is limited, so these are the events they can see and perhaps not all.</summary>
    public bool OfVisibleOnly { get; set; }
}

/// <summary>What one event has cost, for the list of a well's events.</summary>
public class EventCostTotalDto
{
    public Guid EventId { get; set; }
    public decimal Total { get; set; }
    public int LineCount { get; set; }
}

public class SaveCostDto
{
    public Guid ExpenseItemId { get; set; }

    /// <summary>Dollars and cents, never zero; negative for a credit.</summary>
    [Range(-(double)JobCostConsts.MaxAmount, (double)JobCostConsts.MaxAmount)]
    public decimal Amount { get; set; }

    public Guid? ServiceCompanyId { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comment { get; set; }
}

public class SetAfeDto
{
    /// <summary>Empty takes the AFE off the event, amount and all.</summary>
    [StringLength(JobCostConsts.MaxAfeNumberLength)]
    public string? AfeNumber { get; set; }

    public decimal? AfeAmount { get; set; }
}

/// <summary>Job costs. Every id is the event's unless said otherwise.</summary>
public interface IJobCostsAppService : IApplicationService
{
    Task<EventCostsDto> GetAsync(Guid id);

    /// <summary>The total of each event of a well that has cost lines. The id is the well's.</summary>
    Task<ListResultDto<EventCostTotalDto>> GetForWellAsync(Guid id);

    Task<EventCostsDto> AddCostAsync(Guid id, Guid dayId, SaveCostDto input);
    Task<EventCostsDto> UpdateCostAsync(Guid id, Guid costId, SaveCostDto input);
    Task<EventCostsDto> DeleteCostAsync(Guid id, Guid costId);

    /// <summary>Copies the lines of one day of the event onto another of its days that has none.</summary>
    Task<EventCostsDto> CopyDayAsync(Guid id, Guid dayId, Guid fromDayId);

    Task<EventCostsDto> SetAfeAsync(Guid id, SetAfeDto input);
}
