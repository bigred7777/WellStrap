using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Lists;

/// <summary>The lists the well detail records choose from.</summary>
public partial class ListsAppService
{
    private IRepository<StringType, Guid> StringTypes => LazyServiceProvider.GetRequiredService<IRepository<StringType, Guid>>();
    private IRepository<ComponentType, Guid> ComponentTypes => LazyServiceProvider.GetRequiredService<IRepository<ComponentType, Guid>>();
    private IRepository<PlugType, Guid> PlugTypes => LazyServiceProvider.GetRequiredService<IRepository<PlugType, Guid>>();
    private IRepository<CementTopMethod, Guid> CementTopMethods => LazyServiceProvider.GetRequiredService<IRepository<CementTopMethod, Guid>>();

    // String types

    public async Task<ListResultDto<StringTypeDto>> GetStringTypesAsync(bool includeInactive = false)
    {
        var list = await StringTypes.GetListAsync(x => includeInactive || x.IsActive);
        return new ListResultDto<StringTypeDto>(list.OrderBy(x => x.SortOrder).ThenBy(x => x.Name).Select(Map).ToList());
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<StringTypeDto> CreateStringTypeAsync(SaveStringTypeDto input)
    {
        await CheckCodedAsync(StringTypes, input, null, x => x.Code, x => x.Name);
        var entity = new StringType(GuidGenerator.Create(), input.Code, input.Name, input.Kind, CurrentTenant.Id)
        {
            IsActive = input.IsActive,
            SortOrder = input.SortOrder
        };
        await StringTypes.InsertAsync(entity);
        return Map(entity);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<StringTypeDto> UpdateStringTypeAsync(Guid id, SaveStringTypeDto input)
    {
        var entity = await StringTypes.GetAsync(id);
        await CheckCodedAsync(StringTypes, input, id, x => x.Code, x => x.Name);
        if (entity.Kind != input.Kind && await _usage.IsStringTypeInUseAsync(id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Lists.KindInUse);
        }

        entity.SetCode(input.Code);
        entity.SetName(input.Name);
        entity.Kind = input.Kind;
        entity.IsActive = input.IsActive;
        entity.SortOrder = input.SortOrder;
        await StringTypes.UpdateAsync(entity);
        return Map(entity);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteStringTypeAsync(Guid id)
    {
        ThrowIfInUse(await _usage.IsStringTypeInUseAsync(id));
        await StringTypes.DeleteAsync(id);
    }

    // Component types

    public async Task<ListResultDto<ComponentTypeDto>> GetComponentTypesAsync(StringKind? kind = null, bool includeInactive = false)
    {
        var wanted = kind == null ? (StringKind?)null : ComponentType.KindFor(kind.Value);
        var list = await ComponentTypes.GetListAsync(x => (wanted == null || x.Kind == wanted) && (includeInactive || x.IsActive));
        return new ListResultDto<ComponentTypeDto>(
            list.OrderBy(x => x.Kind).ThenBy(x => x.SortOrder).ThenBy(x => x.Name).Select(Map).ToList());
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<ComponentTypeDto> CreateComponentTypeAsync(SaveComponentTypeDto input)
    {
        var entity = new ComponentType(GuidGenerator.Create(), input.Name, input.Kind, CurrentTenant.Id)
        {
            IsMainPipe = input.IsMainPipe,
            Symbol = input.Symbol,
            IsActive = input.IsActive,
            SortOrder = input.SortOrder
        };
        await CheckComponentNameAsync(entity.Kind, entity.Name, null);
        await ComponentTypes.InsertAsync(entity);
        return Map(entity);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<ComponentTypeDto> UpdateComponentTypeAsync(Guid id, SaveComponentTypeDto input)
    {
        var entity = await ComponentTypes.GetAsync(id);
        if (entity.Kind != input.Kind && await _usage.IsComponentTypeInUseAsync(id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Lists.KindInUse);
        }

        entity.SetKind(input.Kind);
        entity.SetName(input.Name);
        await CheckComponentNameAsync(entity.Kind, entity.Name, id);
        entity.IsMainPipe = input.IsMainPipe;
        entity.Symbol = input.Symbol;
        entity.IsActive = input.IsActive;
        entity.SortOrder = input.SortOrder;
        await ComponentTypes.UpdateAsync(entity);
        return Map(entity);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteComponentTypeAsync(Guid id)
    {
        ThrowIfInUse(await _usage.IsComponentTypeInUseAsync(id));
        await ComponentTypes.DeleteAsync(id);
    }

    private async Task CheckComponentNameAsync(StringKind kind, string name, Guid? exceptId)
    {
        var siblings = await ComponentTypes.GetListAsync(x => x.Kind == kind);
        if (siblings.Any(x => x.Id != exceptId && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Lists.DuplicateName).WithData("Name", name);
        }
    }

    // Plug types

    public async Task<ListResultDto<PlugTypeDto>> GetPlugTypesAsync(bool includeInactive = false)
    {
        var list = await PlugTypes.GetListAsync(x => includeInactive || x.IsActive);
        return new ListResultDto<PlugTypeDto>(list.OrderBy(x => x.SortOrder).ThenBy(x => x.Name).Select(Map).ToList());
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<PlugTypeDto> CreatePlugTypeAsync(SavePlugTypeDto input)
    {
        await CheckSimpleNameAsync((await PlugTypes.GetListAsync()).Select(x => (x.Id, x.Name)), input.Name, null);
        var entity = new PlugType(GuidGenerator.Create(), input.Name, CurrentTenant.Id)
        {
            Symbol = input.Symbol,
            IsActive = input.IsActive,
            SortOrder = input.SortOrder
        };
        await PlugTypes.InsertAsync(entity);
        return Map(entity);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<PlugTypeDto> UpdatePlugTypeAsync(Guid id, SavePlugTypeDto input)
    {
        var entity = await PlugTypes.GetAsync(id);
        await CheckSimpleNameAsync((await PlugTypes.GetListAsync()).Select(x => (x.Id, x.Name)), input.Name, id);
        entity.SetName(input.Name);
        entity.Symbol = input.Symbol;
        entity.IsActive = input.IsActive;
        entity.SortOrder = input.SortOrder;
        await PlugTypes.UpdateAsync(entity);
        return Map(entity);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeletePlugTypeAsync(Guid id)
    {
        ThrowIfInUse(await _usage.IsPlugTypeInUseAsync(id));
        await PlugTypes.DeleteAsync(id);
    }

    // Cement-top methods

    public async Task<ListResultDto<SimpleEntryDto>> GetCementTopMethodsAsync(bool includeInactive = false)
    {
        var list = await CementTopMethods.GetListAsync(x => includeInactive || x.IsActive);
        return new ListResultDto<SimpleEntryDto>(list.OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
            .Select(x => new SimpleEntryDto { Id = x.Id, Name = x.Name, IsActive = x.IsActive, SortOrder = x.SortOrder }).ToList());
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<SimpleEntryDto> CreateCementTopMethodAsync(SaveSimpleEntryDto input)
    {
        await CheckSimpleNameAsync((await CementTopMethods.GetListAsync()).Select(x => (x.Id, x.Name)), input.Name, null);
        var entity = new CementTopMethod(GuidGenerator.Create(), input.Name, CurrentTenant.Id) { IsActive = input.IsActive, SortOrder = input.SortOrder };
        await CementTopMethods.InsertAsync(entity);
        return new SimpleEntryDto { Id = entity.Id, Name = entity.Name, IsActive = entity.IsActive, SortOrder = entity.SortOrder };
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<SimpleEntryDto> UpdateCementTopMethodAsync(Guid id, SaveSimpleEntryDto input)
    {
        var entity = await CementTopMethods.GetAsync(id);
        await CheckSimpleNameAsync((await CementTopMethods.GetListAsync()).Select(x => (x.Id, x.Name)), input.Name, id);
        entity.SetName(input.Name);
        entity.IsActive = input.IsActive;
        entity.SortOrder = input.SortOrder;
        await CementTopMethods.UpdateAsync(entity);
        return new SimpleEntryDto { Id = entity.Id, Name = entity.Name, IsActive = entity.IsActive, SortOrder = entity.SortOrder };
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteCementTopMethodAsync(Guid id)
    {
        ThrowIfInUse(await _usage.IsCementTopMethodInUseAsync(id));
        await CementTopMethods.DeleteAsync(id);
    }

    private static Task CheckSimpleNameAsync(System.Collections.Generic.IEnumerable<(Guid Id, string Name)> existing, string name, Guid? exceptId)
    {
        var trimmed = name.Trim();
        if (existing.Any(x => x.Id != exceptId && string.Equals(x.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Lists.DuplicateName).WithData("Name", trimmed);
        }

        return Task.CompletedTask;
    }

    private static StringTypeDto Map(StringType x) => new()
    {
        Id = x.Id, Code = x.Code, Name = x.Name, Kind = x.Kind, IsActive = x.IsActive, SortOrder = x.SortOrder
    };

    private static PlugTypeDto Map(PlugType x) => new()
    {
        Id = x.Id, Name = x.Name, Symbol = x.Symbol, IsActive = x.IsActive, SortOrder = x.SortOrder
    };

    private static ComponentTypeDto Map(ComponentType x) => new()
    {
        Id = x.Id, Name = x.Name, Kind = x.Kind, IsMainPipe = x.IsMainPipe, Symbol = x.Symbol, IsActive = x.IsActive,
        SortOrder = x.SortOrder
    };
}
