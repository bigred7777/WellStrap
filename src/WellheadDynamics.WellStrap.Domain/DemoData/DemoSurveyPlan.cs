using System;
using System.Collections.Generic;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Wells.Surveys;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>The directional surveys for the demo wells, described by name. Wells are matched by lease name and well number.</summary>
public record DemoSurveyPlan(List<DemoSurvey> Surveys);

public record DemoSurvey(
    string LeaseName, string WellNumber, int WellboreNumber, DateOnly SurveyDate, SurveyType Type, string Company, bool IsDefinitive,
    decimal? VerticalSectionAzimuth, List<StationValues> Stations);
