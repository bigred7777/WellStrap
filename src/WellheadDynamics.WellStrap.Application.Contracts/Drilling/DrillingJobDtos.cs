using System;
using System.ComponentModel.DataAnnotations;

namespace WellheadDynamics.WellStrap.Drilling;

/// <summary>What a Drilling event is saved with beyond an event's own fields.</summary>
public class SaveDrillingJobDto
{
    public Guid WellboreId { get; set; }

    [StringLength(DrillingConsts.MaxRigLength)]
    public string? Rig { get; set; }

    [StringLength(DrillingConsts.MaxSupervisorLength)]
    public string? Supervisor { get; set; }

    public decimal? ProposedDepth { get; set; }
}

public class DrillingJobDto
{
    public Guid WellboreId { get; set; }
    public string WellboreName { get; set; } = null!;
    public string? Rig { get; set; }
    public string? Supervisor { get; set; }
    public decimal? ProposedDepth { get; set; }

    /// <summary>The wellbore's own dates, shown with the job.</summary>
    public DateOnly? SpudDate { get; set; }
    public DateOnly? TotalDepthDate { get; set; }
}
