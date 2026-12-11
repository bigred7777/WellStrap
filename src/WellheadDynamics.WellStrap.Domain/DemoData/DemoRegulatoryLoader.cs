using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Regulatory;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Makes the demo wells ready for the monthly statement: codes on the demo meter types and on the
/// run ticket dispositions, and a made-up district, regulatory ID and commingle permit where a demo
/// lease or battery has none. It only fills what is empty, so pressing it again, or after the tenant
/// has set something of its own, changes nothing that is set. Every value is generated.
/// </summary>
public class DemoRegulatoryLoader : DomainService
{
    /// <summary>What a run ticket disposition is reported as, by its name. "Other" is left without a code on purpose.</summary>
    public static readonly (string Disposition, string Code)[] TicketCodes =
    {
        ("Sale", "Truck"), ("Transfer", "Truck"), ("Skim", "Skim"), ("Disposal", "Tank cleaning")
    };

    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly IRepository<DispositionCode, Guid> _codes;

    public DemoRegulatoryLoader(
        IRepository<Well, Guid> wells, IRepository<Completion, Guid> completions, IRepository<Lease, Guid> leases, IRepository<Battery, Guid> batteries,
        IRepository<ListItem, Guid> items, IRepository<DispositionCode, Guid> codes)
    {
        _wells = wells;
        _completions = completions;
        _leases = leases;
        _batteries = batteries;
        _items = items;
        _codes = codes;
    }

    private async Task<List<Lease>> LeasesAsync(List<Guid> wellIds)
    {
        var leaseIds = (await _wells.GetListAsync(x => wellIds.Contains(x.Id))).Select(x => x.LeaseId).Distinct().ToList();
        return (await _leases.GetListAsync(x => leaseIds.Contains(x.Id))).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>True while a lease of these wells has no district: the sign that the set-up has not been run, or not for all of them.</summary>
    public async Task<bool> AnyToSetAsync(List<Guid> wellIds) => (await LeasesAsync(wellIds)).Any(x => x.RegulatoryDistrict == null);

    public async Task SetUpAsync(List<Guid> wellIds)
    {
        var codes = await _codes.GetListAsync(x => x.IsActive);
        Guid? Code(DispositionProduct product, string name) =>
            codes.FirstOrDefault(x => x.Product == product && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.Id;

        // The demo's meter types name how a meter measures, not where its volume goes; every demo meter that counts is a sales point.
        var (pipeline, transmission) = (Code(DispositionProduct.Oil, "Pipeline"), Code(DispositionProduct.Gas, "Transmission line"));
        foreach (var type in await _items.GetListAsync(x => x.Kind == ListKind.MeterType))
        {
            if (!DemoGaugingPlanBuilder.MeterTypes.Contains(type.Name, StringComparer.OrdinalIgnoreCase)
                || (type.OilDispositionCodeId != null && type.GasDispositionCodeId != null))
            {
                continue;
            }

            type.OilDispositionCodeId ??= pipeline;
            type.GasDispositionCodeId ??= transmission;
            await _items.UpdateAsync(type);
        }

        foreach (var disposition in await _items.GetListAsync(x => x.Kind == ListKind.RunTicketDisposition && x.OilDispositionCodeId == null))
        {
            var wanted = TicketCodes.FirstOrDefault(x => string.Equals(x.Disposition, disposition.Name, StringComparison.OrdinalIgnoreCase)).Code;
            var code = wanted == null ? null : Code(DispositionProduct.Oil, wanted);
            if (code != null)
            {
                disposition.OilDispositionCodeId = code;
                await _items.UpdateAsync(disposition);
            }
        }

        // IDs and districts by the lease's place among the demo leases, so a load gives the same ones each time.
        var leases = await LeasesAsync(wellIds);
        var taken = (await _leases.GetListAsync(x => x.RegulatoryId != null)).Select(x => x.RegulatoryId!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < leases.Count; i++)
        {
            var lease = leases[i];
            if (lease.RegulatoryId != null && lease.RegulatoryDistrict != null)
            {
                continue;
            }

            lease.RegulatoryDistrict ??= i % 3 == 2 ? "09" : "08";
            if (lease.RegulatoryId == null)
            {
                var number = 10412 + (i * 1373);
                while (!taken.Add(number.ToString("00000")))
                {
                    number += 7;
                }

                lease.RegulatoryId = number.ToString("00000");
            }

            await _leases.UpdateAsync(lease);
        }

        // A permit for each battery that wells of more than one of these leases flow to today.
        var wells = (await _wells.GetListAsync(x => wellIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.LeaseId);
        var served = (await _completions.GetListAsync(x => wellIds.Contains(x.WellId), includeDetails: true))
            .Select(x => (x.WellId, BatteryId: x.Assignments.OrderByDescending(a => a.EffectiveDate).ThenByDescending(a => a.CreationTime).FirstOrDefault()?.BatteryId))
            .Where(x => x.BatteryId != null)
            .GroupBy(x => x.BatteryId!.Value)
            .Where(x => x.Select(c => wells[c.WellId]).Distinct().Count() > 1)
            .Select(x => x.Key).ToList();
        var batteries = (await _batteries.GetListAsync(x => served.Contains(x.Id))).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        for (var i = 0; i < batteries.Count; i++)
        {
            if (batteries[i].ComminglePermit == null)
            {
                batteries[i].ComminglePermit = (417 + (i * 61)).ToString("00000");
                await _batteries.UpdateAsync(batteries[i]);
            }
        }
    }
}
