using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>One day of one injection meter: what was read, if it was, and what went in.</summary>
public class InjectionDayDto
{
    public Guid CompletionId { get; set; }
    public string CompletionName { get; set; } = null!;
    public InjectionProduct Product { get; set; }
    public DateOnly Date { get; set; }

    /// <summary>Null on a day that was not read and only carries its share of a gap.</summary>
    public decimal? Reading { get; set; }

    public decimal? Adjustment { get; set; }
    public int? TubingPressure { get; set; }
    public int? CasingPressure { get; set; }
    public string? Comments { get; set; }

    /// <summary>Barrels for water and other, MCF for gas and CO2.</summary>
    public decimal? Volume { get; set; }

    public bool IsEstimated { get; set; }
    public bool CanChange { get; set; }
}

public class WellInjectionDto
{
    public List<EntryCompletionDto> Completions { get; set; } = new();

    /// <summary>Newest first; at most the latest 400 days.</summary>
    public List<InjectionDayDto> Days { get; set; } = new();

    public bool CanEnter { get; set; }
}

public class SaveInjectionReadingDto
{
    public InjectionProduct Product { get; set; } = InjectionProduct.Water;
    public DateOnly Date { get; set; }
    public decimal? Reading { get; set; }
    public decimal Adjustment { get; set; }
    public int? TubingPressure { get; set; }
    public int? CasingPressure { get; set; }

    [StringLength(GaugingConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class DeleteInjectionInput
{
    public InjectionProduct Product { get; set; }
    public DateOnly Date { get; set; }
}

public class GetInjectionSheetInput
{
    public DateOnly Date { get; set; }
}

public class InjectionSheetDto
{
    public DateOnly Date { get; set; }

    /// <summary>Whether this user may enter readings at all.</summary>
    public bool CanEnter { get; set; }

    public string Version { get; set; } = null!;

    /// <summary>By route, then well, then product.</summary>
    public List<InjectionSheetRowDto> Rows { get; set; } = new();
}

public class InjectionSheetRowDto
{
    public Guid CompletionId { get; set; }
    public Guid WellId { get; set; }
    public string Name { get; set; } = null!;
    public InjectionProduct Product { get; set; }
    public Guid? RouteId { get; set; }
    public string? RouteName { get; set; }

    /// <summary>Set when the row's day is closed by the battery the completion flows to.</summary>
    public DateOnly? ClosedThrough { get; set; }

    public bool CanChange { get; set; }

    /// <summary>The latest reading before the day.</summary>
    public DateOnly? LastDate { get; set; }

    public decimal? LastReading { get; set; }
    public decimal? Reading { get; set; }
    public decimal? Adjustment { get; set; }
    public int? TubingPressure { get; set; }
    public int? CasingPressure { get; set; }
    public string? Comments { get; set; }
    public decimal? Volume { get; set; }
    public bool IsEstimated { get; set; }
}

public class SaveInjectionSheetDto
{
    public DateOnly Date { get; set; }

    [Required]
    public string Version { get; set; } = null!;

    /// <summary>Only the rows that changed.</summary>
    public List<SaveInjectionRowDto> Rows { get; set; } = new();
}

public class SaveInjectionRowDto : SaveInjectionReadingDto
{
    public Guid CompletionId { get; set; }

    /// <summary>Take the day's reading of this meter away.</summary>
    public bool Remove { get; set; }
}

/// <summary>Injection readings: a well's days, and a sheet for reading every injection meter on a day.</summary>
public interface IInjectionAppService : IApplicationService
{
    Task<WellInjectionDto> GetForWellAsync(Guid id);

    /// <summary>Adds the reading of the completion's meter for the product and date, or changes the one it has.</summary>
    Task<InjectionDayDto> SaveAsync(Guid id, SaveInjectionReadingDto input);

    Task DeleteAsync(Guid id, DeleteInjectionInput input);

    Task<InjectionSheetDto> GetSheetAsync(GetInjectionSheetInput input);

    /// <summary>Saves every changed row of a sheet, or none.</summary>
    Task<InjectionSheetDto> SaveSheetAsync(SaveInjectionSheetDto input);
}
