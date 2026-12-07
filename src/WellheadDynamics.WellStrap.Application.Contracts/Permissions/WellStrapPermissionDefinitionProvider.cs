using WellheadDynamics.WellStrap.Localization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Permissions;

public class WellStrapPermissionDefinitionProvider : PermissionDefinitionProvider
{
    public override void Define(IPermissionDefinitionContext context)
    {
        var myGroup = context.AddGroup(WellStrapPermissions.GroupName);

        var tenants = myGroup.AddPermission(
            WellStrapPermissions.Tenants.Default,
            L("Permission:Tenants"),
            multiTenancySide: MultiTenancySides.Host);
        tenants.AddChild(
            WellStrapPermissions.Tenants.Manage,
            L("Permission:Tenants.Manage"),
            multiTenancySide: MultiTenancySides.Host);
    }

    private static LocalizableString L(string name)
    {
        return LocalizableString.Create<WellStrapResource>(name);
    }
}
