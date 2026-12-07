using Volo.Abp.Settings;

namespace WellheadDynamics.WellStrap.Settings;

public class WellStrapSettingDefinitionProvider : SettingDefinitionProvider
{
    public override void Define(ISettingDefinitionContext context)
    {
        //Define your own settings here. Example:
        //context.Add(new SettingDefinition(WellStrapSettings.MySetting1));
    }
}
