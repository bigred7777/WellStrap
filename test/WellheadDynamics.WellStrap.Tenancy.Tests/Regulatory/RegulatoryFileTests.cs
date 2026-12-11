using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Regulatory;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Regulatory;

public class RegulatoryFileTests : RegulatoryTestBase
{
    private static string Month => D(1).ToString("yyyy-MM");

    [Fact]
    public async Task The_file_has_a_column_for_every_active_code_and_the_months_figures()
    {
        var tenant = await NewTenantAsync("reg-file");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedRegAsync();
            await OwnIdsAsync(s);
            // An inactive code nothing used has no column; one the month used keeps its column.
            foreach (var name in new[] { "Skim", "Pipeline" })
            {
                var code = await CodeAsync(DispositionProduct.Oil, name);
                await Codes.UpdateAsync(code.Id, new SaveDispositionCodeDto { Product = code.Product, Code = code.Code, Name = code.Name, IsActive = false });
            }

            var file = await Regulatory.GetFileAsync(Ask());
            (file.FileName, file.ContentType).ShouldBe(($"regulatory-{Month}.csv", "text/csv"));

            var lines = await FileAsync();
            lines[0].ShouldBe(
                "Month,District,Regulatory ID,Lease or well,Class,Battery,Commingle permit,Oil opening stock,Oil production,"
                + "Oil 0 Pipeline,Oil 1 Truck,Oil 3 Tank cleaning,Oil 4 Circulating,Oil 5 Lost,Oil 6 Sedimentation,Oil 71 Operator change,Oil 72 Road oil,"
                + "Oil 73 Lease use,Oil 74 Lost to formation,Oil 75 Other,Oil no code,Oil closing stock,Gas production,"
                + "Gas 1 Lease or field fuel,Gas 2 Transmission line,Gas 3 Processing plant,Gas 5 Gas lift,Gas 6 Pressure maintenance,Gas 7 Carbon black,"
                + "Gas 8 Underground storage,Gas 10 Flared,Gas 11 Vented,Gas no code");
            lines.Skip(1).ShouldBe(new[]
            {
                $"{Month},08,C-2,Arroyo State # 2,Oil,Arroyo Central,,50,63,13,30,0,0,0,0,0,0,0,0,0,0,70,130,0,125,5,0,0,0,0,0,0,0",
                $"{Month},08,W-1,Arroyo State # 1,Oil,Arroyo Central,,150,188,38,90,0,0,0,0,0,0,0,0,0,0,210,390,0,375,15,0,0,0,0,0,0,0"
            });
        });
    }

    [Fact]
    public async Task A_name_with_a_comma_is_quoted_and_lines_with_no_id_or_not_allocated_are_named()
    {
        var tenant = await NewTenantAsync("reg-file-quote");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SetUpAsync("Smith, \"J\" State");
            await EnterAsync(s);
            await DirectOnAsync(s.B.Battery2Id, D(2), 9, 0, 0);
            var lines = await FileAsync();
            lines[1].ShouldStartWith($"{Month},08,L-100,\"Smith, \"\"J\"\" State\",Oil,Arroyo Central,,200,250,");
            lines[2].ShouldStartWith($"{Month},,Not allocated,Not allocated,,Bluff North,,0,9,");

            await GetRequiredService<WellheadDynamics.WellStrap.Operators.ILeasesAppService>().UpdateAsync(
                s.B.LeaseId, new WellheadDynamics.WellStrap.Operators.SaveLeaseDto { OperatorId = s.B.OperatorId, Name = "Arroyo State" });
        });

        await InTenantAsync(tenant, async () => (await FileAsync())[1].ShouldStartWith($"{Month},,No regulatory ID,Arroyo State,Oil,Arroyo Central,,200,250,"));
    }

    [Fact]
    public async Task A_limited_users_file_has_only_their_lines()
    {
        var tenant = await NewTenantAsync("reg-file-limited");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedRegAsync();
            await OwnIdsAsync(s);
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, s.B.RouteId));
            var lines = await AsUserAsync(user, FileAsync);
            lines.Length.ShouldBe(2);
            lines[1].ShouldStartWith($"{Month},08,W-1,Arroyo State # 1,");
        });
    }
}
