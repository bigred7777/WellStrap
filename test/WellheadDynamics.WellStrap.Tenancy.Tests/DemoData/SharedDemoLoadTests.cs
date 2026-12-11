using System;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

/// <summary>
/// Tests that only need a tenant with a full demo load start from a copy of one load.
/// Each gets its own database, so what one test changes no other test sees.
/// </summary>
[Collection(SharedDemoLoad.Collection)]
public class SharedDemoLoadTests : WellsTestBase
{
    [Fact]
    public Task The_first_test_gets_a_full_load_of_its_own() => HasItsOwnLoadAsync();

    [Fact]
    public Task The_second_test_gets_a_full_load_of_its_own() => HasItsOwnLoadAsync();

    private const string Mark = "Only In This Test Oil";

    private async Task HasItsOwnLoadAsync()
    {
        var tenant = await LoadedDemoTenantAsync();
        SharedDemoLoad.Loads.ShouldBe(1);

        await InTenantAsync(tenant, async () =>
        {
            (await GetRequiredService<IRepository<Well, Guid>>().CountAsync()).ShouldBe(300);

            // Whichever test runs second must not find what the first one added.
            var operators = GetRequiredService<IRepository<Operator, Guid>>();
            (await operators.CountAsync(x => x.Name == Mark)).ShouldBe(0);
            await GetRequiredService<IOperatorsAppService>().CreateAsync(new SaveOperatorDto { Name = Mark });
        });
        await InTenantAsync(tenant, async () =>
            (await GetRequiredService<IRepository<Operator, Guid>>().CountAsync(x => x.Name == Mark)).ShouldBe(1));
    }
}
