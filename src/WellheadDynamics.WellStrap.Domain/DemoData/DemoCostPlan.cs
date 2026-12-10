using System;
using System.Collections.Generic;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>A rig job as the tenant has it: an event with a daily log of two days or more.</summary>
public record DemoRigJob(Guid EventId, string LeaseName, string WellNumber, DateOnly Date, string Summary, List<DemoRigDay> Days);

public record DemoRigDay(DateOnly WorkDate, decimal? Hours);

/// <summary>The costs for the demo rig jobs. Expense items are named as the default list names them.</summary>
public record DemoCostPlan(List<DemoServiceCompany> ServiceCompanies, List<DemoJobCosts> Jobs);

public record DemoServiceCompany(string Name, string ShortName, string VendorNumber, string Phone);

public record DemoJobCosts(Guid EventId, ExpenseClass ExpenseClass, string? AfeNumber, decimal? AfeAmount, List<DemoCostDay> Days);

public record DemoCostDay(DateOnly WorkDate, List<DemoCostLine> Lines);

public record DemoCostLine(string ExpenseItem, decimal Amount, string? ServiceCompany, string? Comment);
