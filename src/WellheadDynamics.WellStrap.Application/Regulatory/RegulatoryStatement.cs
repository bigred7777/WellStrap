using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Regulatory;

/// <summary>
/// Turns a month read by <see cref="RegulatoryReader"/> into the statement people see: names, whole
/// numbers, totals and the list of what is not ready. The month page, the file and the three reports
/// all come from here, so they cannot differ.
/// </summary>
public class RegulatoryStatement : ITransientDependency
{
    public const string NoId = "No regulatory ID";
    public const string NotAllocated = "Not allocated";
    public const string Mixed = "Mixed";

    private readonly RegulatoryReader _reader;
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<CompletionClass, Guid> _classes;
    private readonly IRepository<DispositionCode, Guid> _codes;

    public RegulatoryStatement(
        RegulatoryReader reader, IRepository<Battery, Guid> batteries, IRepository<Completion, Guid> completions, IRepository<Well, Guid> wells,
        IRepository<Lease, Guid> leases, IRepository<CompletionClass, Guid> classes, IRepository<DispositionCode, Guid> codes)
    {
        _reader = reader;
        _batteries = batteries;
        _completions = completions;
        _wells = wells;
        _leases = leases;
        _classes = classes;
        _codes = codes;
    }

    /// <param name="batteryIds">The batteries the statement covers.</param>
    /// <param name="visibleCompletionIds">The completions the caller may see; null for all.</param>
    /// <param name="visibleBatteryIds">
    /// The batteries the caller may see; null for all. What is said of a battery as a whole (its days,
    /// its volumes with no code, what nobody was allocated) is said only of these.
    /// </param>
    /// <param name="narrowed">A filter has left some wells out, so the statement is partial whatever the caller may see.</param>
    public async Task<RegulatoryMonthDto> BuildAsync(
        int year, int month, IReadOnlyCollection<Guid> batteryIds, IReadOnlySet<Guid>? visibleCompletionIds, IReadOnlySet<Guid>? visibleBatteryIds,
        bool narrowed = false)
    {
        var read = await _reader.ReadAsync(year, month, batteryIds, visibleCompletionIds);
        bool Sees(Guid batteryId) => visibleBatteryIds == null || visibleBatteryIds.Contains(batteryId);

        var batteries = (await _batteries.GetListAsync(x => batteryIds.Contains(x.Id))).ToDictionary(x => x.Id);
        var shown = read.Batteries
            .SelectMany(b => b.Lines.Where(x => x.Kind != LineKind.NotAllocated || (!narrowed && Sees(b.BatteryId))).Select(x => (b.BatteryId, Line: x)))
            .ToList();

        var completionIds = shown.SelectMany(x => x.Line.CompletionIds).Distinct().ToList();
        var completions = (await _completions.GetListAsync(x => completionIds.Contains(x.Id), includeDetails: true)).ToDictionary(x => x.Id);
        var wellIds = completions.Values.Select(x => x.WellId).Distinct().ToList();
        var wells = (await _wells.GetListAsync(x => wellIds.Contains(x.Id))).ToDictionary(x => x.Id);
        var leaseIds = wells.Values.Select(x => x.LeaseId).Distinct().ToList();
        var leases = (await _leases.GetListAsync(x => leaseIds.Contains(x.Id))).ToDictionary(x => x.Id);
        var classes = (await _classes.GetListAsync()).ToDictionary(x => x.Id, x => x.Name);
        string WellName(Well well) => $"{leases[well.LeaseId].Name} # {well.WellNumber}";

        var result = new RegulatoryMonthDto
        {
            Year = year, Month = month, IsPartial = narrowed || read.Batteries.Any(x => x.Partial)
        };

        foreach (var (batteryId, line) in shown)
        {
            var battery = batteries[batteryId];
            var ofLine = line.CompletionIds.Where(completions.ContainsKey).Select(x => completions[x]).ToList();
            var lineWells = ofLine.Select(x => wells[x.WellId]).DistinctBy(x => x.Id).ToList();
            var lineLeases = lineWells.Select(x => leases[x.LeaseId]).DistinctBy(x => x.Id).ToList();
            var classNames = ofLine
                .Select(x => x.Assignments.Where(a => a.EffectiveDate <= read.Last).OrderByDescending(a => a.EffectiveDate).ThenByDescending(a => a.CreationTime).FirstOrDefault()?.ClassId)
                .Where(x => x != null && classes.ContainsKey(x.Value)).Select(x => classes[x!.Value]).Distinct().ToList();
            var districts = lineLeases.Select(x => x.RegulatoryDistrict).Distinct().ToList();

            var dto = new RegulatoryLineDto
            {
                Kind = line.Kind,
                RegulatoryId = line.RegulatoryId,
                District = districts.Count == 0 ? null : districts.Count == 1 ? districts[0] : Mixed,
                Label = Label(line, lineWells, lineLeases, WellName),
                ClassName = classNames.Count == 0 ? null : classNames.Count == 1 ? classNames[0] : Mixed,
                BatteryId = batteryId,
                BatteryName = battery.Name,
                ComminglePermit = battery.ComminglePermit,
                Dispositions = line.Dispositions
                    .Select(x => new RegulatoryDispositionDto
                    {
                        Product = x.IsOil ? DispositionProduct.Oil : DispositionProduct.Gas, CodeId = x.CodeId,
                        Meters = RegulatoryRules.Whole(x.Meters), Tickets = RegulatoryRules.Whole(x.Tickets), Direct = RegulatoryRules.Whole(x.Direct),
                        Total = RegulatoryRules.Whole(x.Total)
                    })
                    .ToList()
            };
            Fill(dto, new[] { line });
            result.Lines.Add(dto);

            if (line.Kind == LineKind.NoId)
            {
                result.Checks.NoId.AddRange(lineWells.Select(x => new RegulatoryNoIdDto { WellId = x.Id, WellName = WellName(x) }));
            }
        }

        result.Lines = result.Lines
            .OrderBy(x => x.Kind).ThenBy(x => x.RegulatoryId, StringComparer.Ordinal).ThenBy(x => x.BatteryName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Label, StringComparer.OrdinalIgnoreCase).ToList();
        Fill(result.Totals, shown.Select(x => x.Line).ToList());
        result.Checks.NoId = result.Checks.NoId.DistinctBy(x => x.WellId).OrderBy(x => x.WellName, StringComparer.OrdinalIgnoreCase).ToList();

        List<RegulatoryDaysDto> Days(IEnumerable<(Guid BatteryId, DateOnly Date)> days) => days
            .Where(x => Sees(x.BatteryId)).GroupBy(x => x.BatteryId)
            .Select(x => new RegulatoryDaysDto { BatteryId = x.Key, BatteryName = batteries[x.Key].Name, Dates = x.Select(d => d.Date).OrderBy(d => d).ToList() })
            .OrderBy(x => x.BatteryName, StringComparer.OrdinalIgnoreCase).ToList();

        result.Checks.DaysNotClosed = Days(read.DaysNotClosed);
        result.Checks.DaysNotAllocated = Days(read.DaysNotAllocated);
        result.Checks.NoCode = read.Uncoded
            .Where(x => Sees(x.BatteryId) && RegulatoryRules.Whole(x.Volume) != 0)
            .Select(x => new RegulatoryNoCodeDto
            {
                BatteryId = x.BatteryId, BatteryName = batteries[x.BatteryId].Name, Product = x.IsOil ? DispositionProduct.Oil : DispositionProduct.Gas,
                Source = x.Source, Reason = x.Reason, Label = x.Label, Volume = RegulatoryRules.Whole(x.Volume)
            })
            .OrderBy(x => x.BatteryName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Product).ThenBy(x => x.Source).ThenBy(x => x.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var used = result.Lines.SelectMany(x => x.Dispositions).Where(x => x.CodeId != null && x.Total != 0).Select(x => x.CodeId!.Value).ToHashSet();
        result.Codes = (await _codes.GetListAsync())
            .Where(x => x.IsActive || used.Contains(x.Id))
            .OrderBy(x => x.Product).ThenBy(x => x.SortOrder).ThenBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
            .Select(x => new DispositionCodeDto
            {
                Id = x.Id, Product = x.Product, Code = x.Code, Name = x.Name, IsActive = x.IsActive, SortOrder = x.SortOrder, TakesDirectEntry = x.TakesDirectEntry,
                InUse = used.Contains(x.Id)
            })
            .ToList();
        return result;
    }

    /// <summary>
    /// What an ID is for. A lease's own ID is the lease; an ID one well carries is that well; an ID
    /// several wells of a lease share is the lease; one that reaches across leases says so.
    /// </summary>
    private static string Label(RegulatoryLine line, List<Well> wells, List<Lease> leases, Func<Well, string> wellName)
    {
        if (line.Kind == LineKind.NotAllocated || wells.Count == 0)
        {
            return NotAllocated;
        }

        var ofLease = leases.Count == 1 && line.RegulatoryId != null && string.Equals(leases[0].RegulatoryId?.Trim(), line.RegulatoryId, StringComparison.Ordinal);
        return ofLease ? leases[0].Name : wells.Count == 1 ? wellName(wells[0]) : leases.Count == 1 ? leases[0].Name : "Several leases";
    }

    /// <summary>The figures of some lines together, each rounded once, at the end.</summary>
    private static void Fill(RegulatoryFiguresDto figures, IReadOnlyCollection<RegulatoryLine> lines)
    {
        figures.OilOpening = RegulatoryRules.Whole(lines.Sum(x => x.OilOpening));
        figures.OilProduction = RegulatoryRules.Whole(lines.Sum(x => x.OilProduction));
        figures.OilDispositions = RegulatoryRules.Whole(lines.Sum(x => x.OilDispositions));
        figures.OilNoCode = RegulatoryRules.Whole(lines.Sum(x => x.OilNoCode));
        figures.OilClosing = RegulatoryRules.Whole(lines.Sum(x => x.OilClosing));
        figures.GasProduction = RegulatoryRules.Whole(lines.Sum(x => x.GasProduction));
        figures.GasDispositions = RegulatoryRules.Whole(lines.Sum(x => x.GasDispositions));
        figures.GasNoCode = RegulatoryRules.Whole(lines.Sum(x => x.GasNoCode));
    }

    /// <summary>The month as a comma-separated file: a heading line, then a line for each ID and battery.</summary>
    public static string File(RegulatoryMonthDto month)
    {
        var oil = month.Codes.Where(x => x.Product == DispositionProduct.Oil).ToList();
        var gas = month.Codes.Where(x => x.Product == DispositionProduct.Gas).ToList();
        var text = new StringBuilder();
        void Write(IEnumerable<string?> cells) => text.Append(string.Join(",", cells.Select(Cell))).Append("\r\n");

        Write(new[] { "Month", "District", "Regulatory ID", "Lease or well", "Class", "Battery", "Commingle permit", "Oil opening stock", "Oil production" }
            .Concat(oil.Select(x => $"Oil {x.Code} {x.Name}")).Concat(new[] { "Oil no code", "Oil closing stock", "Gas production" })
            .Concat(gas.Select(x => $"Gas {x.Code} {x.Name}")).Append("Gas no code"));

        var monthText = $"{month.Year:0000}-{month.Month:00}";
        foreach (var line in month.Lines)
        {
            string Under(DispositionCodeDto code) => Number(line.Dispositions.Where(x => x.CodeId == code.Id).Sum(x => x.Total));
            var id = line.Kind switch { LineKind.NoId => NoId, LineKind.NotAllocated => NotAllocated, _ => line.RegulatoryId };
            Write(new[] { monthText, line.District, id, line.Label, line.ClassName, line.BatteryName, line.ComminglePermit, Number(line.OilOpening), Number(line.OilProduction) }
                .Concat(oil.Select(Under)).Concat(new[] { Number(line.OilNoCode), Number(line.OilClosing), Number(line.GasProduction) })
                .Concat(gas.Select(Under)).Append(Number(line.GasNoCode)));
        }

        return text.ToString();
    }

    private static string Number(decimal value) => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A cell is quoted when it holds a comma, a quote or a line break, and a quote in it is doubled.</summary>
    private static string Cell(string? value) =>
        value == null ? "" : value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0 ? value : $"\"{value.Replace("\"", "\"\"")}\"";
}
