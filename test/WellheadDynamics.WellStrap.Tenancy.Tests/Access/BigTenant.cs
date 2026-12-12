using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace WellheadDynamics.WellStrap.Tenancy.Access;

/// <summary>
/// Makes a tenant large by copying one real row many times inside the database, which takes a second
/// where saving the same rows one by one through the product would take minutes. Every copy is a
/// complete row; only the columns named are given new values.
/// </summary>
internal static class BigTenant
{
    /// <summary>An id made from a kind and a number, written the way the database holds ids.</summary>
    public static Guid Id(int kind, int number) => Guid.Parse($"{kind:X8}-0000-4000-8000-{number:X12}");

    /// <summary>The same id as an expression over the row number <c>n.i</c>.</summary>
    public static string IdSql(int kind) => $"printf('{kind:X8}-0000-4000-8000-%012X', n.i)";

    public static string Quote(Guid id) => $"'{id.ToString().ToUpperInvariant()}'";

    /// <summary>
    /// Copies the row <paramref name="sourceId"/> of the table once for each number from
    /// <paramref name="from"/> to <paramref name="to"/>, with each named column set from its expression.
    /// </summary>
    public static async Task CopyAsync(DbContext db, string table, Guid sourceId, int from, int to, IReadOnlyDictionary<string, string> set)
    {
        var columns = await db.Database.SqlQueryRaw<string>($"SELECT name AS Value FROM pragma_table_info('{table}')").ToListAsync();

        var unknown = set.Keys.Except(columns).ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException($"{table} has no column {string.Join(", ", unknown)}.");
        }

        var values = columns.Select(x => set.TryGetValue(x, out var expression) ? expression : $"src.\"{x}\"");
        var sql = $"""
            WITH RECURSIVE n(i) AS (SELECT {from} UNION ALL SELECT i + 1 FROM n WHERE i < {to})
            INSERT INTO "{table}" ({string.Join(", ", columns.Select(x => $"\"{x}\""))})
            SELECT {string.Join(", ", values)} FROM "{table}" src, n WHERE src."Id" = {Quote(sourceId)}
            """;
        await db.Database.ExecuteSqlRawAsync(sql);
    }
}
