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

        //Define your own permissions here. Example:
        //myGroup.AddPermission(WellStrapPermissions.MyPermission1, L("Permission:MyPermission1"));
    }

    private static LocalizableString L(string name)
    {
        return LocalizableString.Create<WellStrapResource>(name);
    }
}
