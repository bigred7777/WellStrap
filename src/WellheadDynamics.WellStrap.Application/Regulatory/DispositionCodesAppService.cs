using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Regulatory;

[Authorize(WellStrapPermissions.Wells.Default)]
public class DispositionCodesAppService : WellStrapAppService, IDispositionCodesAppService
{
    private readonly IRepository<DispositionCode, Guid> _codes;
    private readonly IRepository<ListItem, Guid> _items;

    public DispositionCodesAppService(IRepository<DispositionCode, Guid> codes, IRepository<ListItem, Guid> items)
    {
        _codes = codes;
        _items = items;
    }

    public async Task<ListResultDto<DispositionCodeDto>> GetListAsync()
    {
        var used = await UsedAsync();
        return new ListResultDto<DispositionCodeDto>((await _codes.GetListAsync())
            .OrderBy(x => x.Product).ThenBy(x => x.SortOrder).ThenBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
            .Select(x => Map(x, used.Contains(x.Id))).ToList());
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<DispositionCodeDto> CreateAsync(SaveDispositionCodeDto input)
    {
        await CheckCodeAsync(input.Product, input.Code, null);
        var code = new DispositionCode(GuidGenerator.Create(), input.Product, input.Code, input.Name, CurrentTenant.Id);
        await ApplyAsync(code, input);
        await _codes.InsertAsync(code, autoSave: true);
        return Map(code, false);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<DispositionCodeDto> UpdateAsync(Guid id, SaveDispositionCodeDto input)
    {
        var code = await _codes.GetAsync(id);
        await CheckCodeAsync(code.Product, input.Code, id);
        code.Set(input.Code, input.Name);
        await ApplyAsync(code, input);
        await _codes.UpdateAsync(code, autoSave: true);
        return Map(code, (await UsedAsync()).Contains(id));
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteAsync(Guid id)
    {
        var code = await _codes.GetAsync(id);
        if ((await UsedAsync()).Contains(id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Regulatory.CodeInUse);
        }

        await _codes.DeleteAsync(code, autoSave: true);
    }

    /// <summary>Only an active code takes direct entry, and taking it takes it from the product's other code.</summary>
    private async Task ApplyAsync(DispositionCode code, SaveDispositionCodeDto input)
    {
        code.IsActive = input.IsActive;
        code.SortOrder = input.SortOrder;
        code.TakesDirectEntry = input.TakesDirectEntry && input.IsActive;
        if (!code.TakesDirectEntry)
        {
            return;
        }

        foreach (var other in await _codes.GetListAsync(x => x.Product == code.Product && x.TakesDirectEntry && x.Id != code.Id))
        {
            other.TakesDirectEntry = false;
            await _codes.UpdateAsync(other);
        }
    }

    /// <summary>The codes on any meter type or run ticket disposition.</summary>
    private async Task<HashSet<Guid>> UsedAsync()
    {
        var items = await _items.GetListAsync(x => x.OilDispositionCodeId != null || x.GasDispositionCodeId != null);
        return items.SelectMany(x => new[] { x.OilDispositionCodeId, x.GasDispositionCodeId }).Where(x => x != null).Select(x => x!.Value).ToHashSet();
    }

    private async Task CheckCodeAsync(DispositionProduct product, string code, Guid? exceptId)
    {
        var wanted = code.Trim();
        if ((await _codes.GetListAsync(x => x.Product == product)).Any(x => x.Id != exceptId && string.Equals(x.Code, wanted, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Regulatory.DuplicateCode).WithData("Code", wanted);
        }
    }

    private static DispositionCodeDto Map(DispositionCode x, bool inUse) => new()
    {
        Id = x.Id, Product = x.Product, Code = x.Code, Name = x.Name, IsActive = x.IsActive, SortOrder = x.SortOrder,
        TakesDirectEntry = x.TakesDirectEntry, InUse = inUse
    };
}
