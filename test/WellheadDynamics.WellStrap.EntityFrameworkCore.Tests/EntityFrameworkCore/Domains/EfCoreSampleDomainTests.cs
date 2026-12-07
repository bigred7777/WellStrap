using WellheadDynamics.WellStrap.Samples;
using Xunit;

namespace WellheadDynamics.WellStrap.EntityFrameworkCore.Domains;

[Collection(WellStrapTestConsts.CollectionDefinitionName)]
public class EfCoreSampleDomainTests : SampleDomainTests<WellStrapEntityFrameworkCoreTestModule>
{

}
