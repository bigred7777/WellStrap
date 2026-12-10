using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Partners;

/// <summary>
/// The tenant's list of partners (names anyone with Wells may read, for pickers; Setup to change) and
/// the partners in each well, which follow the caller's access to the well.
/// </summary>
[Authorize(WellStrapPermissions.Wells.Default)]
public class PartnersAppService : WellStrapAppService, IPartnersAppService
{
    private readonly IRepository<Partner, Guid> _partners;
    private readonly IRepository<WellPartner, Guid> _inWells;

    public PartnersAppService(IRepository<Partner, Guid> partners, IRepository<WellPartner, Guid> inWells)
    {
        _partners = partners;
        _inWells = inWells;
    }

    public async Task<ListResultDto<PartnerDto>> GetListAsync(bool includeInactive = false)
    {
        var partners = await _partners.GetListAsync(x => includeInactive || x.IsActive);
        var counts = await WellCountsAsync();
        return new ListResultDto<PartnerDto>(
            partners.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(x => Map(x, counts.GetValueOrDefault(x.Id))).ToList());
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<PartnerDto> CreateAsync(SavePartnerDto input)
    {
        await CheckNameAsync(input.Name, null);
        var partner = new Partner(GuidGenerator.Create(), input.Name, CurrentTenant.Id) { IsActive = input.IsActive };
        partner.Set(input.Name, input.Contact, input.Phone, input.Email, input.Address, input.Notes);
        await _partners.InsertAsync(partner, autoSave: true);
        return Map(partner, 0);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<PartnerDto> UpdateAsync(Guid id, SavePartnerDto input)
    {
        var partner = await _partners.GetAsync(id);
        await CheckNameAsync(input.Name, id);
        partner.Set(input.Name, input.Contact, input.Phone, input.Email, input.Address, input.Notes);
        partner.IsActive = input.IsActive;
        await _partners.UpdateAsync(partner, autoSave: true);
        return Map(partner, (await WellCountsAsync()).GetValueOrDefault(id));
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteAsync(Guid id)
    {
        var partner = await _partners.GetAsync(id);

        // In any well of the tenant, whether or not the caller may see it.
        if (await _inWells.AnyAsync(x => x.PartnerId == id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Partners.InUse);
        }

        await _partners.DeleteAsync(partner, autoSave: true);
    }

    public async Task<WellPartnersDto> GetForWellAsync(Guid id) => await OfWellAsync((await Scope.WellAsync(id)).Id);

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellPartnersDto> AddToWellAsync(Guid id, SaveWellPartnerDto input)
    {
        var well = await Scope.WellAsync(id);
        var partner = await _partners.FindAsync(input.PartnerId) ?? throw new BusinessException(WellStrapDomainErrorCodes.Partners.UnknownPartner);
        if (!partner.IsActive)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Partners.InactivePartner);
        }

        if (await _inWells.AnyAsync(x => x.WellId == well.Id && x.PartnerId == partner.Id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Partners.AlreadyInWell).WithData("Partner", partner.Name);
        }

        await _inWells.InsertAsync(new WellPartner(GuidGenerator.Create(), well.Id, partner.Id, input.WorkingInterest, input.Comment, CurrentTenant.Id), autoSave: true);
        return await OfWellAsync(well.Id);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellPartnersDto> UpdateInWellAsync(Guid id, Guid wellPartnerId, SaveWellPartnerDto input)
    {
        var well = await Scope.WellAsync(id);
        var row = await RowAsync(well.Id, wellPartnerId);
        if (input.PartnerId != row.PartnerId)
        {
            // A row is one partner's place in the well. Another partner is another row.
            var name = (await _partners.FindAsync(row.PartnerId))?.Name;
            throw new BusinessException(WellStrapDomainErrorCodes.Partners.AlreadyInWell).WithData("Partner", name ?? "");
        }

        row.Set(input.WorkingInterest, input.Comment);
        await _inWells.UpdateAsync(row, autoSave: true);
        return await OfWellAsync(well.Id);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellPartnersDto> RemoveFromWellAsync(Guid id, Guid wellPartnerId)
    {
        var well = await Scope.WellAsync(id);
        await _inWells.DeleteAsync(await RowAsync(well.Id, wellPartnerId), autoSave: true);
        return await OfWellAsync(well.Id);
    }

    /// <summary>A row of this well. A row of any other well is not found, whatever id was sent.</summary>
    private async Task<WellPartner> RowAsync(Guid wellId, Guid wellPartnerId)
    {
        var row = await _inWells.FindAsync(wellPartnerId);
        if (row == null || row.WellId != wellId)
        {
            throw new EntityNotFoundException(typeof(WellPartner), wellPartnerId);
        }

        return row;
    }

    private async Task<WellPartnersDto> OfWellAsync(Guid wellId)
    {
        var rows = await _inWells.GetListAsync(x => x.WellId == wellId);
        var ids = rows.Select(x => x.PartnerId).ToList();
        var partners = (await _partners.GetListAsync(x => ids.Contains(x.Id))).ToDictionary(x => x.Id);
        var entered = rows.Where(x => x.WorkingInterest != null).Select(x => x.WorkingInterest!.Value).ToList();
        var total = entered.Count == 0 ? (decimal?)null : entered.Sum();
        return new WellPartnersDto
        {
            Items = rows
                .OrderByDescending(x => x.WorkingInterest ?? -1).ThenBy(x => partners[x.PartnerId].Name, StringComparer.OrdinalIgnoreCase)
                .Select(x => new WellPartnerDto
                {
                    Id = x.Id, PartnerId = x.PartnerId, PartnerName = partners[x.PartnerId].Name, PartnerIsActive = partners[x.PartnerId].IsActive,
                    WorkingInterest = x.WorkingInterest, Comment = x.Comment
                }).ToList(),
            TotalWorkingInterest = total,
            IsOver = total > 1
        };
    }

    /// <summary>How many wells each partner is in, counting only wells the caller may see.</summary>
    private async Task<Dictionary<Guid, int>> WellCountsAsync()
    {
        var visible = await Scope.VisibleWellIdsAsync();
        var query = (await _inWells.GetQueryableAsync()).Where(x => visible == null || visible.Contains(x.WellId)).Select(x => x.PartnerId);
        return (await AsyncExecuter.ToListAsync(query)).GroupBy(x => x).ToDictionary(x => x.Key, x => x.Count());
    }

    /// <summary>Names are unique in the tenant without regard to case. The list is short, so it is read.</summary>
    private async Task CheckNameAsync(string name, Guid? except)
    {
        var trimmed = name.Trim();
        if ((await _partners.GetListAsync()).Any(x => x.Id != except && string.Equals(x.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Partners.DuplicateName).WithData("Name", trimmed);
        }
    }

    private static PartnerDto Map(Partner x, int wellCount) => new()
    {
        Id = x.Id, Name = x.Name, Contact = x.Contact, Phone = x.Phone, Email = x.Email, Address = x.Address, Notes = x.Notes, IsActive = x.IsActive,
        WellCount = wellCount
    };
}
