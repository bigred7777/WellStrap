using System;
using System.Collections.Generic;
using System.Linq;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Builds downhole records for demo wells. It reads the wells it is given and never changes them,
/// and each well's numbers are drawn from a generator seeded by its lease name and well number, so
/// the same well always gets the same detail whichever wells are beside it. About 60% of wells are complete, 20% have only hole and casing, and 20% have nothing,
/// which is how patchy real records are.
/// </summary>
public static class DemoDetailPlanBuilder
{
    private const int Seed = 20261208;

    /// <summary>The wells on the first lease whose detail shows one particular case each.</summary>
    public static readonly string[] CaseNumbers = { "2H", "9", "10", "11", "12", "13", "15", "16", "17", "18" };

    private static readonly Dictionary<string, string[]> FormationsByState = new()
    {
        ["TX"] = new[] { "Yates", "San Andres", "Glorieta", "Wolfcamp" },
        ["NM"] = new[] { "Yates", "San Andres", "Glorieta", "Wolfcamp" },
        ["WY"] = new[] { "Parkman", "Sussex", "Niobrara", "Frontier" },
        ["OK"] = new[] { "Cleveland", "Oswego", "Mississippian", "Woodford" }
    };

    private static readonly decimal[] TopFractions = { 0.35m, 0.55m, 0.70m, 0.90m };

    // Pipe sizes used throughout: (outside, inside, weight, grade).
    private static readonly (decimal Od, decimal Id, decimal Weight, string Grade) Surface = (8.625m, 8.097m, 24m, "J-55");
    private static readonly (decimal Od, decimal Id, decimal Weight, string Grade) Production = (5.5m, 4.892m, 17m, "N-80");
    private static readonly (decimal Od, decimal Id, decimal Weight, string Grade) LinerPipe = (4.5m, 4.0m, 11.6m, "N-80");
    private static readonly (decimal Od, decimal Id, decimal Weight, string Grade) TubingPipe = (2.875m, 2.441m, 6.5m, "J-55");

    public static DemoDetailPlan Build(DemoDataPlan plan, DateOnly today)
    {
        var wells = new List<DemoWellDetail>();

        foreach (var lease in plan.Leases)
        {
            foreach (var well in lease.Wells)
            {
                var random = new Random(SeedFor(lease.Name, well.WellNumber));
                var roll = random.Next(0, 100);
                var surfaceDepth = 400 + random.Next(0, 8) * 50;
                var perforationGap = 300 + random.Next(0, 6) * 100;
                var perforationLength = 40 + random.Next(0, 5) * 20;
                var fluidAbove = 800 + random.Next(0, 12) * 100;

                var isCaseLease = lease.Name == DemoDataPlanBuilder.CaseLease;
                var number = well.WellNumber;
                var shape = new Shape(well, surfaceDepth, perforationGap, perforationLength, fluidAbove, today);

                if (isCaseLease && number == "2H")
                {
                    wells.Add(new DemoWellDetail(lease.Name, number, Sidetracked(shape)));
                    continue;
                }

                var level = isCaseLease ? Level.Complete : roll < 60 ? Level.Complete : roll < 80 ? Level.Partial : Level.None;
                if (level == Level.None)
                {
                    continue;
                }

                var bore = Standard(shape, level, isCaseLease ? number : null);
                wells.Add(new DemoWellDetail(lease.Name, number, new List<DemoWellboreDetail> { bore }));
            }
        }

        return new DemoDetailPlan(FormationsByState.Values.SelectMany(x => x).Distinct().ToList(), wells);
    }

    /// <summary>A seed that is the same on every machine and every run, unlike string.GetHashCode.</summary>
    private static int SeedFor(string leaseName, string wellNumber)
    {
        unchecked
        {
            var hash = (uint)2166136261;
            foreach (var c in leaseName + "|" + wellNumber)
            {
                hash = (hash ^ c) * 16777619;
            }

            return (int)(hash ^ Seed);
        }
    }

    private enum Level
    {
        None,
        Partial,
        Complete
    }

    /// <summary>What one well's detail is built from: the wells plan plus this well's own draws.</summary>
    private sealed class Shape
    {
        public Shape(DemoWell well, int surfaceDepth, int perforationGap, int perforationLength, int fluidAbove, DateOnly today)
        {
            Well = well;
            Today = today;
            var bore = well.Wellbores[0];
            var first = bore.Completions[0].Assignments;
            TotalDepth = bore.TotalDepth ?? 6000;
            SurfaceDepth = surfaceDepth;
            Completed = first[0].EffectiveDate;
            FirstLift = first[0].LiftCode;
            FirstClass = first[0].ClassCode;
            LastStatus = first[^1].StatusCode;
            LastDate = first[^1].EffectiveDate;
            PerforationBottom = TotalDepth - perforationGap;
            PerforationTop = PerforationBottom - perforationLength;
            FluidAbove = fluidAbove;
        }

        public DemoWell Well { get; }
        public DateOnly Today { get; }
        public decimal TotalDepth { get; }
        public decimal SurfaceDepth { get; }
        public DateOnly Completed { get; }
        public string? FirstLift { get; }
        public string? FirstClass { get; }
        public string LastStatus { get; }
        public DateOnly LastDate { get; }
        public decimal PerforationTop { get; }
        public decimal PerforationBottom { get; }
        public decimal FluidAbove { get; }
        public bool Plugged => LastStatus == "PA";

        /// <summary>
        /// A date part of the way from a month after completion to a month before today, so workovers
        /// land inside the well's life whenever it was completed and whenever the data is loaded.
        /// </summary>
        public DateOnly Between(double fraction)
        {
            var from = Completed.AddDays(30);
            var span = Math.Max(0, Today.AddDays(-30).DayNumber - from.DayNumber);
            var date = from.AddDays((int)(span * fraction));
            return date > Today ? Today : date;
        }
        public string State => Well.State;
    }

    private static DateOnly Earlier(DateOnly a, DateOnly b) => a < b ? a : b;

    private static DemoComponent Pipe(string name, decimal length, (decimal Od, decimal Id, decimal Weight, string Grade) size, bool withSizes = true)
    {
        var joints = Math.Max(1, (int)Math.Round(length / 31m));
        return withSizes
            ? new DemoComponent(name, joints, length, size.Od, size.Id, size.Weight, size.Grade)
            : new DemoComponent(name, joints, length);
    }

    private static DemoString SurfaceCasing(Shape s, (decimal Od, decimal Id, decimal Weight, string Grade)? size = null, bool withSizes = true)
    {
        var pipe = size ?? Surface;
        return new DemoString("SURF", s.Completed.AddDays(-20), null, 0, new List<DemoComponent>
        {
            Pipe("Casing", s.SurfaceDepth - 2, pipe, withSizes),
            new("Float shoe", 1, 1.5m, withSizes ? pipe.Od : null)
        });
    }

    /// <summary>Production casing set <paramref name="shoeDepth"/> deep: pipe, float collar, one shoe joint, float shoe.</summary>
    private static DemoString ProductionCasing(Shape s, decimal shoeDepth, (decimal Od, decimal Id, decimal Weight, string Grade)? size = null, bool withSizes = true)
    {
        var pipe = size ?? Production;
        return new DemoString("PROD", s.Completed.AddDays(-5), null, 0, new List<DemoComponent>
        {
            Pipe("Casing", shoeDepth - 43, pipe, withSizes),
            new("Float collar", 1, 1.5m, withSizes ? pipe.Od : null),
            Pipe("Casing", 40, pipe, withSizes),
            new("Float shoe", 1, 1.5m, withSizes ? pipe.Od : null)
        });
    }

    private static List<DemoCementJob> Cement(Shape s, decimal productionShoe)
    {
        return new List<DemoCementJob>
        {
            new("SURF", 0, s.SurfaceDepth - 0.5m, "Circulated", s.Completed.AddDays(-19), new List<CementStageValues>
            {
                new(CementStageKind.Lead, 220, "C", 12.8m, 1.9m),
                new(CementStageKind.Tail, 100, "C", 14.8m, 1.33m)
            }),
            new("PROD", Math.Round(productionShoe * 0.4m / 50) * 50, productionShoe, "Calculated", s.Completed.AddDays(-4),
                new List<CementStageValues>
                {
                    new(CementStageKind.Lead, 450, "H", 12.4m, 2.1m),
                    new(CementStageKind.Tail, 250, "H", 15.6m, 1.18m)
                })
        };
    }

    private static List<DemoFormationTop> Formations(Shape s)
    {
        var names = FormationsByState.TryGetValue(s.State, out var found) ? found : FormationsByState["TX"];
        return names.Select((name, index) => new DemoFormationTop(name, Math.Round(s.TotalDepth * TopFractions[index] / 10) * 10)).ToList();
    }

    private static DemoString Tubing(Shape s, DateOnly run, DateOnly? pulled, bool withSizes = true)
    {
        var pipeLength = s.PerforationTop - 60;
        var components = new List<DemoComponent> { Pipe("Tubing", pipeLength, TubingPipe, withSizes) };
        if (s.FirstClass is "WIW" or "WDW")
        {
            components.Add(new DemoComponent("On-off tool", 1, 1.8m, withSizes ? 4.5m : null));
            components.Add(new DemoComponent("Packer", 1, 7.2m, withSizes ? 4.625m : null));
        }
        else if (s.FirstLift == "ESP")
        {
            components.AddRange(EspAssembly());
        }
        else
        {
            components.Add(new DemoComponent("Seating nipple", 1, 1.1m, withSizes ? 2.875m : null));
            components.Add(new DemoComponent("Perforated nipple", 1, 4m, withSizes ? 2.875m : null));
            components.Add(new DemoComponent("Mud anchor", 1, 31m, withSizes ? 2.875m : null));
            components.Add(new DemoComponent("Bull plug", 1, 0.6m, withSizes ? 2.875m : null));
        }

        return new DemoString("TBG", run, pulled, 0, components);
    }

    private static IEnumerable<DemoComponent> EspAssembly()
    {
        yield return new DemoComponent("ESP pump", 1, 21.5m, 4m);
        yield return new DemoComponent("ESP gas separator", 1, 3.2m, 4m);
        yield return new DemoComponent("ESP seal", 1, 6.8m, 4m);
        yield return new DemoComponent("ESP motor", 1, 19.4m, 4.56m);
    }

    private static DemoString Rods(Shape s, DateOnly run, DateOnly? pulled)
    {
        var rodLength = s.PerforationTop - 60 - 26 - 8 - 150 - 20;
        return new DemoString("RODS", run, pulled, 0, new List<DemoComponent>
        {
            new("Polished rod", 1, 26m, 1.5m),
            new("Pony rods", 2, 8m, 0.875m),
            new("Rods", Math.Max(1, (int)Math.Round(rodLength / 25m)), rodLength, 0.875m, null, 2.22m, "D"),
            new("Sinker bars", 6, 150m, 1.5m),
            new("Insert pump", 1, 20m, 1.75m)
        });
    }

    private static List<DemoFluidLevel> FluidLevels(Shape s)
    {
        if (s.LastStatus != "A" || s.FirstLift != "ROD")
        {
            return new List<DemoFluidLevel>();
        }

        var depth = Math.Max(500, s.PerforationTop - s.FluidAbove);
        return new List<DemoFluidLevel>
        {
            new(s.Today.AddDays(-400), depth - 150, FluidLevelKind.Producing),
            new(s.Today.AddDays(-45), depth, FluidLevelKind.Producing)
        };
    }

    /// <summary>What plugging a well leaves behind: a bridge plug over the perforations, cement on it, and a surface plug.</summary>
    private static List<DemoPlug> AbandonmentPlugs(Shape s, DateOnly date)
    {
        var bridge = s.PerforationTop - 50;
        return new List<DemoPlug>
        {
            new("Cast iron bridge plug", bridge, bridge + 2, 4.75m, date, null, "Set above the perforations."),
            new("Cement plug", bridge - 35, bridge, 4.892m, date, null, "35 ft of cement on the bridge plug."),
            new("Cement plug", 0, 100, 4.892m, date, null, "Surface plug.")
        };
    }

    /// <summary>One vertical wellbore. <paramref name="caseNumber"/> selects a named case on the first lease.</summary>
    private static DemoWellboreDetail Standard(Shape s, Level level, string? caseNumber)
    {
        var productionShoe = s.TotalDepth - 7;
        var holes = new List<DemoHoleSection>
        {
            new(0, s.SurfaceDepth, 12.25m),
            new(s.SurfaceDepth, s.TotalDepth, 7.875m)
        };
        var casing = new List<DemoString> { SurfaceCasing(s), ProductionCasing(s, productionShoe) };
        var cement = Cement(s, productionShoe);
        var plugs = new List<DemoPlug>();
        var perforations = new List<DemoPerforation> { new(s.PerforationTop, s.PerforationBottom, s.Completed, null, false, null) };
        // Well 10 is shown plugged whatever its history says, so the case is always there to look at.
        var plugged = s.Plugged || caseNumber == "10";
        var pulled = plugged ? s.LastDate : (DateOnly?)null;
        var latest = pulled ?? s.Today;
        var tubingRun = Earlier(s.Completed.AddDays(3), latest);
        var completionStrings = new List<DemoString> { Tubing(s, tubingRun, pulled) };
        if (s.FirstLift == "ROD")
        {
            completionStrings.Add(Rods(s, Earlier(tubingRun.AddDays(1), latest), pulled));
        }

        if (plugged)
        {
            plugs.AddRange(AbandonmentPlugs(s, s.LastDate));
        }

        switch (caseNumber)
        {
            case "9":
            {
                // Production casing stops short; a liner hung inside it reaches total depth.
                var casingShoe = Math.Round(s.TotalDepth * 0.75m / 100) * 100;
                var linerTop = casingShoe - 200;
                holes = new List<DemoHoleSection>
                {
                    new(0, s.SurfaceDepth, 12.25m), new(s.SurfaceDepth, casingShoe, 7.875m), new(casingShoe, s.TotalDepth, 4.75m)
                };
                var liner = new DemoString("LINER", s.Completed.AddDays(-2), null, linerTop, new List<DemoComponent>
                {
                    new("Liner hanger", 1, 12m, 4.75m, 4m),
                    Pipe("Casing", s.TotalDepth - 10 - linerTop - 12 - 1.5m, LinerPipe),
                    new("Float shoe", 1, 1.5m, 4.5m)
                });
                casing = new List<DemoString> { SurfaceCasing(s), ProductionCasing(s, casingShoe), liner };
                cement = Cement(s, casingShoe);
                cement.Add(new DemoCementJob("LINER", linerTop, s.TotalDepth - 10, "Cement bond log", s.Completed.AddDays(-1),
                    new List<CementStageValues> { new(CementStageKind.Tail, 180, "H", 15.6m, 1.18m) }));
                break;
            }
            case "11":
            {
                // Pulled and re-run three times, twice on the same day and once two days later.
                var dates = new[] { (s.Between(0.25), 0), (s.Between(0.5), 2), (s.Between(0.75), 0) };
                completionStrings = new List<DemoString>();
                var run = tubingRun;
                foreach (var (pulledOn, daysOut) in dates)
                {
                    completionStrings.Add(Tubing(s, run, pulledOn));
                    completionStrings.Add(Rods(s, run.AddDays(run == tubingRun ? 1 : 0), pulledOn));
                    run = pulledOn.AddDays(daysOut);
                }

                completionStrings.Add(Tubing(s, run, null));
                completionStrings.Add(Rods(s, run, null));
                break;
            }
            case "12":
            {
                // The original perforations were squeezed and the well recompleted uphole.
                var squeezed = s.Between(0.6);
                perforations = new List<DemoPerforation>
                {
                    new(s.PerforationTop, s.PerforationBottom, s.Completed, squeezed, false, "Squeezed with 75 sacks."),
                    new(s.PerforationTop - 300, s.PerforationTop - 240, squeezed.AddDays(6), null, false, null)
                };
                plugs.Add(new DemoPlug("Cement retainer", s.PerforationTop - 10, s.PerforationTop - 8, 4.75m, squeezed, null,
                    "Left in place after the squeeze."));
                break;
            }
            case "13":
            {
                // Recorded from old paper: lengths only, no diameters.
                casing = new List<DemoString> { SurfaceCasing(s, withSizes: false), ProductionCasing(s, productionShoe, withSizes: false) };
                completionStrings = new List<DemoString> { Tubing(s, tubingRun, pulled, withSizes: false) };
                break;
            }
            case "15":
            {
                // The casing tally adds up to more than the recorded total depth.
                casing = new List<DemoString> { SurfaceCasing(s), ProductionCasing(s, s.TotalDepth + 60) };
                cement = Cement(s, s.TotalDepth - 10);
                break;
            }
            case "16":
            {
                // 8-5/8 in casing recorded in a 7-7/8 in hole.
                holes = new List<DemoHoleSection> { new(0, s.SurfaceDepth, 17.5m), new(s.SurfaceDepth, s.TotalDepth, 7.875m) };
                casing = new List<DemoString>
                {
                    SurfaceCasing(s, (13.375m, 12.615m, 54.5m, "J-55")), ProductionCasing(s, productionShoe, Surface)
                };
                break;
            }
            case "17":
            {
                // Production casing recorded larger than the surface casing it runs through.
                holes = new List<DemoHoleSection> { new(0, s.SurfaceDepth, 12.25m), new(s.SurfaceDepth, s.TotalDepth, 12.25m) };
                casing = new List<DemoString> { SurfaceCasing(s), ProductionCasing(s, productionShoe, (8.5m, 7.6m, 32m, "N-80")) };
                break;
            }
            case "18":
            {
                // Perforations recorded below the casing shoe and not marked open hole.
                var shoe = s.TotalDepth - 300;
                casing = new List<DemoString> { SurfaceCasing(s), ProductionCasing(s, shoe) };
                cement = Cement(s, shoe);
                perforations = new List<DemoPerforation> { new(shoe + 50, shoe + 100, s.Completed, null, false, null) };
                completionStrings = new List<DemoString> { Tubing(new Shape(s.Well, (int)s.SurfaceDepth, 400, 100, 800, s.Today), tubingRun, pulled) };
                break;
            }
        }

        if (level == Level.Partial)
        {
            return new DemoWellboreDetail(1, holes, casing, new List<DemoCementJob>(), new List<DemoPlug>(), new List<DemoFormationTop>(),
                new List<DemoCompletionDetail>());
        }

        var completions = new List<DemoCompletionDetail> { new(1, completionStrings, perforations, FluidLevels(s)) };
        if (s.Well.Wellbores[0].Completions.Count > 1)
        {
            // A second completion uphole, producing through the same tubing.
            var second = s.Well.Wellbores[0].Completions[1].Assignments[0].EffectiveDate;
            completions.Add(new DemoCompletionDetail(2, new List<DemoString>(),
                new List<DemoPerforation> { new(s.PerforationTop - 400, s.PerforationTop - 340, second, null, false, null) },
                new List<DemoFluidLevel>()));
        }

        return new DemoWellboreDetail(1, holes, casing, cement, plugs, Formations(s), completions);
    }

    /// <summary>The sidetracked well: the original hole plugged back, and a horizontal sidetrack with a liner and an ESP.</summary>
    private static List<DemoWellboreDetail> Sidetracked(Shape s)
    {
        var pluggedBack = s.Well.Wellbores[0].Completions[0].Assignments[^1].EffectiveDate;
        var sidetrackRun = s.Well.Wellbores[1].Completions[0].Assignments[0].EffectiveDate;
        var productionShoe = s.TotalDepth - 7;
        var kickOff = s.Well.Wellbores[1].KickOffPoint ?? Math.Round(s.TotalDepth * 0.7m / 100) * 100;
        var lateralDepth = s.Well.Wellbores[1].TotalDepth ?? s.TotalDepth + 5000;

        var original = new DemoWellboreDetail(
            1,
            new List<DemoHoleSection> { new(0, s.SurfaceDepth, 12.25m), new(s.SurfaceDepth, s.TotalDepth, 7.875m) },
            new List<DemoString> { SurfaceCasing(s), ProductionCasing(s, productionShoe) },
            Cement(s, productionShoe),
            new List<DemoPlug>
            {
                new("Cast iron bridge plug", kickOff + 30, kickOff + 32, 4.75m, pluggedBack, null, "Set below the sidetrack window."),
                new("Cement plug", kickOff, kickOff + 30, 4.892m, pluggedBack, null, "Kick-off plug.")
            },
            Formations(s),
            new List<DemoCompletionDetail>
            {
                new(1,
                    new List<DemoString> { Tubing(s, s.Completed.AddDays(3), pluggedBack), Rods(s, s.Completed.AddDays(4), pluggedBack) },
                    new List<DemoPerforation> { new(s.PerforationTop, s.PerforationBottom, s.Completed, pluggedBack, false, "Isolated by the plug-back.") },
                    new List<DemoFluidLevel>())
            });

        var linerTop = kickOff - 200;
        var linerBottom = lateralDepth - 10;
        var pumpDepth = kickOff - 300;
        var sidetrack = new DemoWellboreDetail(
            2,
            new List<DemoHoleSection> { new(kickOff, lateralDepth, 4.75m) },
            new List<DemoString>
            {
                new("LINER", sidetrackRun.AddDays(-12), null, linerTop, new List<DemoComponent>
                {
                    new("Liner hanger", 1, 12m, 4.75m, 4m),
                    Pipe("Casing", linerBottom - linerTop - 12 - 1.5m, LinerPipe),
                    new("Float shoe", 1, 1.5m, 4.5m)
                })
            },
            new List<DemoCementJob>
            {
                new("LINER", linerTop, linerBottom, "Cement bond log", sidetrackRun.AddDays(-11),
                    new List<CementStageValues> { new(CementStageKind.Tail, 420, "H", 15.6m, 1.18m) })
            },
            new List<DemoPlug>(),
            new List<DemoFormationTop>(),
            new List<DemoCompletionDetail>
            {
                new(1,
                    new List<DemoString>
                    {
                        new("TBG", sidetrackRun, null, 0, new List<DemoComponent> { Pipe("Tubing", pumpDepth, TubingPipe) }.Concat(EspAssembly()).ToList())
                    },
                    new List<DemoPerforation>
                    {
                        new(kickOff + 900, kickOff + 2400, sidetrackRun.AddDays(-3), null, false, "Stages 1 to 8."),
                        new(kickOff + 2600, linerBottom - 100, sidetrackRun.AddDays(-3), null, false, "Stages 9 to 16.")
                    },
                    new List<DemoFluidLevel>())
            });

        return new List<DemoWellboreDetail> { original, sidetrack };
    }
}
