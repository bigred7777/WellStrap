using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Host;

/// <summary>
/// The React app calls these addresses by hand. ABP derives them from the names of the
/// application service methods, so renaming a method or a parameter moves the address;
/// this test fails when that happens.
/// </summary>
public class ApiRoutesTests : WellStrapHostTestBase
{
    [Fact]
    public async Task The_addresses_the_React_app_calls_exist()
    {
        var json = await ClientFor("wellstrap.test").GetStringAsync("/swagger/v1/swagger.json");
        using var document = JsonDocument.Parse(json);
        var actual = new HashSet<string>();
        foreach (var path in document.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var verb in path.Value.EnumerateObject())
            {
                actual.Add($"{verb.Name.ToUpperInvariant()} {path.Name}");
            }
        }

        var expected = new[]
        {
            "GET /api/app/operators", "POST /api/app/operators", "PUT /api/app/operators/{id}", "DELETE /api/app/operators/{id}",
            "GET /api/app/leases", "POST /api/app/leases", "PUT /api/app/leases/{id}", "DELETE /api/app/leases/{id}",
            "GET /api/app/batteries", "POST /api/app/batteries", "PUT /api/app/batteries/{id}", "DELETE /api/app/batteries/{id}",
            "GET /api/app/lists/items", "POST /api/app/lists/item", "PUT /api/app/lists/{id}/item", "DELETE /api/app/lists/{id}/item",
            "GET /api/app/lists/statuses", "POST /api/app/lists/status", "PUT /api/app/lists/{id}/status", "DELETE /api/app/lists/{id}/status",
            "GET /api/app/lists/classes", "POST /api/app/lists/class", "PUT /api/app/lists/{id}/class", "DELETE /api/app/lists/{id}/class",
            "GET /api/app/lists/lift-types", "POST /api/app/lists/lift-type", "PUT /api/app/lists/{id}/lift-type", "DELETE /api/app/lists/{id}/lift-type",
            "GET /api/app/wells", "POST /api/app/wells", "GET /api/app/wells/{id}", "PUT /api/app/wells/{id}", "DELETE /api/app/wells/{id}",
            "POST /api/app/wells/{id}/wellbore",
            "PUT /api/app/wells/{id}/wellbore/{wellboreId}", "DELETE /api/app/wells/{id}/wellbore/{wellboreId}",
            "POST /api/app/wells/{id}/completion/{wellboreId}",
            "PUT /api/app/wells/{id}/completion/{completionId}", "DELETE /api/app/wells/{id}/completion/{completionId}",
            "POST /api/app/wells/{id}/record-change/{completionId}",
            "POST /api/app/wells/{id}/correct-assignment", "DELETE /api/app/wells/{id}/assignment",
            "GET /api/app/demo-data/status", "POST /api/app/demo-data/load"
        };

        var missing = expected.Where(x => !actual.Contains(x)).ToList();
        missing.ShouldBeEmpty(
            "Missing: " + string.Join(", ", missing) + ". Present under /api/app: " +
            string.Join(", ", actual.Where(x => x.Contains("/api/app/")).OrderBy(x => x)));
    }
}
