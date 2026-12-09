using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Wells.Surveys;

/// <summary>What a survey's header says.</summary>
public record SurveyValues(
    DateOnly SurveyDate, SurveyType Type, string? Company, AzimuthReference AzimuthReference, decimal? VerticalSectionAzimuth, string? Comments);

/// <summary>A station as entered: depth along the hole, angle from vertical, and compass direction where it was measured.</summary>
public record StationValues(decimal MeasuredDepth, decimal Inclination, decimal? Azimuth);

/// <summary>
/// A directional survey of a wellbore: who ran it and when, and its stations. A wellbore may have
/// several; the one marked definitive is the wellbore's path. A plan is kept for comparison and is never
/// the path.
/// </summary>
public class Survey : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellboreId { get; private set; }
    public DateOnly SurveyDate { get; private set; }
    public SurveyType Type { get; private set; }
    public string? Company { get; private set; }
    public AzimuthReference AzimuthReference { get; private set; }

    /// <summary>The direction the section view looks along. When empty it is taken from where the path ends.</summary>
    public decimal? VerticalSectionAzimuth { get; private set; }

    public bool IsDefinitive { get; internal set; }
    public string? Comments { get; private set; }

    protected Survey()
    {
    }

    internal Survey(Guid id, Guid wellId, Guid wellboreId, SurveyValues values, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellboreId = wellboreId;
        Set(values);
    }

    internal void Set(SurveyValues values)
    {
        SurveyDate = values.SurveyDate;
        Type = values.Type;
        Company = string.IsNullOrWhiteSpace(values.Company) ? null : values.Company.Trim();
        AzimuthReference = values.AzimuthReference;
        VerticalSectionAzimuth = values.VerticalSectionAzimuth == null ? null : SurveyStation.Compass(values.VerticalSectionAzimuth.Value);
        Comments = string.IsNullOrWhiteSpace(values.Comments) ? null : values.Comments.Trim();
    }
}

/// <summary>One station of a survey.</summary>
public class SurveyStation : CreationAuditedAggregateRoot<Guid>, IMultiTenant
{
    public const decimal MaxInclination = 180;

    public Guid? TenantId { get; private set; }
    public Guid SurveyId { get; private set; }
    public decimal MeasuredDepth { get; private set; }
    public decimal Inclination { get; private set; }
    public decimal? Azimuth { get; private set; }

    protected SurveyStation()
    {
    }

    internal SurveyStation(Guid id, Guid surveyId, StationValues values, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        SurveyId = surveyId;
        MeasuredDepth = values.MeasuredDepth;
        Inclination = values.Inclination;
        Azimuth = values.Azimuth == null ? null : Compass(values.Azimuth.Value);
    }

    /// <summary>An azimuth from 0 up to, not including, 360: 360 itself is north.</summary>
    internal static decimal Compass(decimal azimuth) => azimuth == 360 ? 0 : azimuth;
}
