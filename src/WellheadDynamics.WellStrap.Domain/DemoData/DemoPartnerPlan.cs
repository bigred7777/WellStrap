using System;
using System.Collections.Generic;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>A demo well as the tenant has it, for planning its partners and targets.</summary>
public record DemoPartnerWell(Guid WellId, string LeaseName, string WellNumber, List<DemoTargetCompletion> Completions);

/// <summary>A completion with what it has lately been making per day, from its latest test; null when it has none.</summary>
public record DemoTargetCompletion(Guid CompletionId, bool IsProducing, decimal? Oil, decimal? Water, decimal? Gas);

public record DemoPartnerPlan(List<DemoPartner> Partners, List<DemoWellPartner> Links, List<DemoTarget> Targets);

public record DemoPartner(string Name, string Contact, string Phone, string Email, string Address);

public record DemoWellPartner(Guid WellId, string PartnerName, decimal? WorkingInterest, string? Comment);

public record DemoTarget(Guid CompletionId, DateOnly From, DateOnly? To, decimal? Oil, decimal? Water, decimal? Gas, string Comment);
