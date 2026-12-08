using System.Linq;
using Volo.Abp;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>
/// Rules for US API well numbers. A number is stored as digits only: 10 (the well),
/// 12 (with the wellbore) or 14 (with the completion). The first 10 identify the well.
/// </summary>
public static class ApiNumber
{
    /// <summary>Strips punctuation and spaces. Blank input gives null.</summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is not (10 or 12 or 14))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wells.InvalidApiNumber);
        }

        return digits;
    }

    public static string WellPart(string normalized) => normalized[..WellConsts.ApiWellPartLength];
}
