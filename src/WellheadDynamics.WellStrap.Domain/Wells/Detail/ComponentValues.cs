using System;
using Volo.Abp;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>What is recorded about one row of a string. Length is the total for the row, in feet.</summary>
public record ComponentValues(
    Guid ComponentTypeId,
    int Quantity,
    decimal Length,
    decimal? OutsideDiameter = null,
    decimal? InsideDiameter = null,
    decimal? Weight = null,
    string? Grade = null,
    string? Connection = null,
    string? Coating = null,
    string? Manufacturer = null,
    string? Model = null,
    string? SerialNumber = null,
    string? Comments = null)
{
    internal void Validate()
    {
        if (Quantity < 1)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.InvalidQuantity);
        }

        if (Length is < 0 or > DetailRules.MaxDepth)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.InvalidLength);
        }

        DetailRules.Diameter(OutsideDiameter);
        DetailRules.Diameter(InsideDiameter);
        if (InsideDiameter != null && OutsideDiameter != null && InsideDiameter >= OutsideDiameter)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.InsideDiameterNotSmaller);
        }

        if (Weight < 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.InvalidWeight);
        }
    }
}

/// <summary>Where a component sits, worked out from the string's top depth and the lengths above it.</summary>
public record ComponentDepth(Guid ComponentId, decimal Top, decimal Bottom);
