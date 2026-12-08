using System;
using Volo.Abp;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>Limits every downhole record shares. Depths are feet, diameters inches.</summary>
public static class DetailRules
{
    public const decimal MaxDepth = 60000;
    public const decimal MaxDiameter = 60;

    public static decimal Depth(decimal value)
    {
        if (value is < 0 or > MaxDepth)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Detail.InvalidDepth);
        }

        return value;
    }

    public static decimal? Depth(decimal? value) => value == null ? null : Depth(value.Value);

    public static decimal? Diameter(decimal? value)
    {
        if (value is <= 0 or > MaxDiameter)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Detail.InvalidDiameter);
        }

        return value;
    }

    public static DateOnly NotFuture(DateOnly value, DateOnly today)
    {
        if (value > today)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Detail.FutureDate);
        }

        return value;
    }

    public static DateOnly? NotFuture(DateOnly? value, DateOnly today) => value == null ? null : NotFuture(value.Value, today);

    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
