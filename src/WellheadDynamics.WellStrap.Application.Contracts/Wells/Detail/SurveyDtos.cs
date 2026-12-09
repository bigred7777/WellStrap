using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WellheadDynamics.WellStrap.Wells;

public class StationDto
{
    public decimal MeasuredDepth { get; set; }
    public decimal Inclination { get; set; }
    public decimal? Azimuth { get; set; }
}

public class SaveSurveyDto
{
    [Required]
    public Guid WellboreId { get; set; }

    [Required]
    public DateOnly SurveyDate { get; set; }

    [EnumDataType(typeof(SurveyType))]
    public SurveyType Type { get; set; } = SurveyType.Mwd;

    [StringLength(SurveyConsts.MaxCompanyLength)]
    public string? Company { get; set; }

    [EnumDataType(typeof(AzimuthReference))]
    public AzimuthReference AzimuthReference { get; set; }

    public decimal? VerticalSectionAzimuth { get; set; }

    /// <summary>Used when adding. Afterwards a survey is made definitive by its own action.</summary>
    public bool IsDefinitive { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }

    /// <summary>Used when adding, to save a survey and its stations together.</summary>
    public List<StationDto>? Stations { get; set; }
}

public class SaveStationsDto
{
    [Required]
    public List<StationDto> Stations { get; set; } = new();
}

public class SurveyDto
{
    public Guid Id { get; set; }
    public Guid WellboreId { get; set; }
    public DateOnly SurveyDate { get; set; }
    public SurveyType Type { get; set; }
    public string? Company { get; set; }
    public AzimuthReference AzimuthReference { get; set; }
    public decimal? VerticalSectionAzimuth { get; set; }
    public bool IsDefinitive { get; set; }
    public string? Comments { get; set; }
    public int StationCount { get; set; }
    public decimal? DeepestStation { get; set; }
}

/// <summary>A station with what was worked out for it. Position fields are empty for a survey without usable azimuths.</summary>
public class PathStationDto
{
    public double MeasuredDepth { get; set; }
    public double Inclination { get; set; }
    public double? Azimuth { get; set; }
    public double CourseLength { get; set; }
    public double Tvd { get; set; }
    public double? North { get; set; }
    public double? East { get; set; }
    public double? VerticalSection { get; set; }
    public double? ClosureDistance { get; set; }
    public double? ClosureDirection { get; set; }
    public double? DoglegSeverity { get; set; }
}

/// <summary>A point on a path, for drawing and for looking up a depth.</summary>
public class PathPointDto
{
    public double MeasuredDepth { get; set; }
    public double Tvd { get; set; }
    public double? North { get; set; }
    public double? East { get; set; }
    public double? VerticalSection { get; set; }
    public double Inclination { get; set; }

    /// <summary>Below the last station, on its direction held straight.</summary>
    public bool IsProjected { get; set; }
}

public class PathSummaryDto
{
    public double DeepestStation { get; set; }
    public double TvdThere { get; set; }
    public double GreatestInclination { get; set; }
    public double GreatestInclinationDepth { get; set; }
    public double? GreatestDogleg { get; set; }
    public double? GreatestDoglegDepth { get; set; }

    /// <summary>The first station past 3 degrees.</summary>
    public double? KicksOffAbout { get; set; }

    /// <summary>The first station at 85 degrees or more.</summary>
    public double? LandsAbout { get; set; }

    public double? LateralLength { get; set; }
}

/// <summary>A wellbore's path from its definitive survey: points from the wellhead to total depth.</summary>
public class WellPathDto
{
    public Guid SurveyId { get; set; }

    /// <summary>False when the survey measured no direction: depths only, nothing to plot.</summary>
    public bool HasPositions { get; set; }

    public bool FromInclinationOnly { get; set; }
    public double VerticalSectionAzimuth { get; set; }
    public double LastStationDepth { get; set; }

    /// <summary>A sidetrack that could not be placed on its parent and was worked out from the wellhead.</summary>
    public bool TiedInAtSurface { get; set; }

    public PathSummaryDto Summary { get; set; } = null!;
    public List<PathPointDto> Points { get; set; } = new();
}

/// <summary>One survey with everything worked out for it, and the paths it is compared with.</summary>
public class SurveyDetailDto
{
    public SurveyDto Survey { get; set; } = null!;
    public double VerticalSectionAzimuth { get; set; }
    public bool VerticalSectionAzimuthWasGiven { get; set; }
    public bool HasPositions { get; set; }
    public bool TiedInAtSurface { get; set; }
    public PathSummaryDto? Summary { get; set; }
    public List<PathStationDto> Stations { get; set; } = new();
    public List<PathPointDto> Points { get; set; } = new();

    /// <summary>The wellbore's plan on this survey's section, when it has one and this is not it.</summary>
    public List<PathPointDto>? PlanPoints { get; set; }

    /// <summary>For a sidetrack, its parent's path on this survey's section.</summary>
    public List<PathPointDto>? ParentPoints { get; set; }
}
