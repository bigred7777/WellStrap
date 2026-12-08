using System;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Operators;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>Creates wells and changes what identifies them, keeping well numbers and API numbers unique.</summary>
public class WellManager : DomainService
{
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;

    public WellManager(IRepository<Well, Guid> wells, IRepository<Lease, Guid> leases)
    {
        _wells = wells;
        _leases = leases;
    }

    /// <summary>Builds a well with its first wellbore. The caller inserts it.</summary>
    public async Task<Well> CreateAsync(Guid leaseId, string wellNumber, string? apiNumber)
    {
        await CheckLeaseAsync(leaseId);
        var well = new Well(GuidGenerator.Create(), GuidGenerator.Create(), leaseId, wellNumber, apiNumber, CurrentTenant.Id);
        await CheckUniqueAsync(well);
        return well;
    }

    public async Task ChangeIdentityAsync(Well well, string wellNumber, string? apiNumber)
    {
        well.SetWellNumber(wellNumber);
        well.SetApiNumber(apiNumber);
        await CheckUniqueAsync(well);
    }

    public async Task MoveToLeaseAsync(Well well, Guid leaseId)
    {
        if (well.LeaseId == leaseId)
        {
            return;
        }

        await CheckLeaseAsync(leaseId);
        well.MoveTo(leaseId);
        await CheckUniqueAsync(well);
    }

    private async Task CheckLeaseAsync(Guid leaseId)
    {
        if (!await _leases.AnyAsync(x => x.Id == leaseId))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wells.LeaseNotFound);
        }
    }

    private async Task CheckUniqueAsync(Well well)
    {
        var number = well.WellNumber.ToUpper();
        if (await _wells.AnyAsync(x => x.Id != well.Id && x.LeaseId == well.LeaseId && x.WellNumber.ToUpper() == number))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wells.DuplicateWellNumber)
                .WithData("WellNumber", well.WellNumber);
        }

        if (well.ApiWellPart != null &&
            await _wells.AnyAsync(x => x.Id != well.Id && x.ApiWellPart == well.ApiWellPart))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wells.DuplicateApiNumber)
                .WithData("ApiNumber", well.ApiWellPart);
        }
    }
}
