using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using System.Threading.Tasks;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>A completion as entry screens name it.</summary>
public class EntryCompletionDto
{
    public Guid CompletionId { get; set; }
    public Guid WellId { get; set; }

    /// <summary>Lease and well number, with the completion's number when the well has more than one.</summary>
    public string Name { get; set; } = null!;

    /// <summary>Whether the completion's class today suits the entry: producing for tests, injection for injection.</summary>
    public bool IsOffered { get; set; }
}

public class WellTestDto : EntityDto<Guid>
{
    public Guid CompletionId { get; set; }
    public string CompletionName { get; set; } = null!;
    public DateOnly Date { get; set; }

    /// <summary>Set when the test was entered as volumes over hours; the rates are then worked out.</summary>
    public decimal? TestHours { get; set; }

    public decimal? OilVolume { get; set; }
    public decimal? WaterVolume { get; set; }
    public decimal? GasVolume { get; set; }
    public decimal? GasInjected { get; set; }
    public decimal OilRate { get; set; }
    public decimal WaterRate { get; set; }
    public decimal GasRate { get; set; }
    public bool UseForAllocation { get; set; }
    public int? TubingPressure { get; set; }
    public int? CasingPressure { get; set; }
    public int? LinePressure { get; set; }
    public string? Choke { get; set; }
    public decimal? StrokesPerMinute { get; set; }
    public decimal? StrokeLength { get; set; }
    public string? Comments { get; set; }

    /// <summary>False when the day is closed and this user may not change closed days, or may not enter at all.</summary>
    public bool CanChange { get; set; }
}

public class WellTestsDto
{
    public List<EntryCompletionDto> Completions { get; set; } = new();

    /// <summary>Newest first.</summary>
    public List<WellTestDto> Tests { get; set; } = new();

    public bool CanEnter { get; set; }
}

/// <summary>A test as typed. With TestHours, Oil, Water and Gas are what was measured; without, the daily rates.</summary>
public class SaveWellTestDto
{
    public DateOnly Date { get; set; }
    public decimal? TestHours { get; set; }
    public decimal? Oil { get; set; }
    public decimal? Water { get; set; }
    public decimal? Gas { get; set; }
    public decimal? GasInjected { get; set; }
    public bool UseForAllocation { get; set; } = true;
    public int? TubingPressure { get; set; }
    public int? CasingPressure { get; set; }
    public int? LinePressure { get; set; }

    [StringLength(GaugingConsts.MaxChokeLength)]
    public string? Choke { get; set; }

    public decimal? StrokesPerMinute { get; set; }
    public decimal? StrokeLength { get; set; }

    [StringLength(GaugingConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class DeleteEntryInput
{
    public DateOnly Date { get; set; }
}

/// <summary>A battery on the well tests view.</summary>
public class TestBatteryDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public string? RouteName { get; set; }

    /// <summary>Active producing completions flowing to the battery today.</summary>
    public int WellCount { get; set; }

    /// <summary>How many of them have a test in the last 35 days.</summary>
    public int TestedRecently { get; set; }

    public DateOnly? LatestTest { get; set; }
}

public class TestSheetDto
{
    public Guid BatteryId { get; set; }
    public string BatteryName { get; set; } = null!;
    public string? RouteName { get; set; }
    public DateOnly Date { get; set; }
    public bool IsClosed { get; set; }
    public DateOnly? ClosedThrough { get; set; }
    public bool CanChange { get; set; }
    public string Version { get; set; } = null!;
    public List<TestSheetRowDto> Rows { get; set; } = new();
}

public class TestSheetRowDto
{
    public Guid CompletionId { get; set; }
    public Guid? WellId { get; set; }
    public string Name { get; set; } = null!;
    public string? LiftTypeName { get; set; }

    /// <summary>The latest test before the day.</summary>
    public DateOnly? LastDate { get; set; }

    public decimal? LastOilRate { get; set; }
    public decimal? LastWaterRate { get; set; }
    public decimal? LastGasRate { get; set; }

    /// <summary>The day's test, when there is one.</summary>
    public WellTestDto? Test { get; set; }
}

public class SaveTestSheetDto
{
    public DateOnly Date { get; set; }

    [Required]
    public string Version { get; set; } = null!;

    /// <summary>Only the rows that changed.</summary>
    public List<SaveTestRowDto> Rows { get; set; } = new();
}

public class SaveTestRowDto : SaveWellTestDto
{
    public Guid CompletionId { get; set; }

    /// <summary>Take the day's test of this completion away.</summary>
    public bool Remove { get; set; }
}

/// <summary>Well tests: a well's history, and a sheet for testing a battery's wells on a day.</summary>
public interface IWellTestsAppService : IApplicationService
{
    Task<WellTestsDto> GetForWellAsync(Guid id);

    /// <summary>Adds the completion's test for the date, or changes the one it has.</summary>
    Task<WellTestDto> SaveAsync(Guid id, SaveWellTestDto input);

    Task DeleteAsync(Guid id, DeleteEntryInput input);

    Task<ListResultDto<TestBatteryDto>> GetBatteriesAsync();

    Task<TestSheetDto> GetSheetAsync(Guid id, GetSheetInput input);

    /// <summary>Saves every changed row of a sheet, or none.</summary>
    Task<TestSheetDto> SaveSheetAsync(Guid id, SaveTestSheetDto input);
}
