using Xunit;

namespace WellheadDynamics.WellStrap.EntityFrameworkCore;

[CollectionDefinition(WellStrapTestConsts.CollectionDefinitionName)]
public class WellStrapEntityFrameworkCoreCollection : ICollectionFixture<WellStrapEntityFrameworkCoreFixture>
{

}
