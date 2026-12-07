using WellheadDynamics.WellStrap.Samples;
using Xunit;

namespace WellheadDynamics.WellStrap.EntityFrameworkCore.Applications;

[Collection(WellStrapTestConsts.CollectionDefinitionName)]
public class EfCoreSampleAppServiceTests : SampleAppServiceTests<WellStrapEntityFrameworkCoreTestModule>
{

}
