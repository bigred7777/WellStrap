using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>One row of a string, counted from the top. Its depth is never stored; see <see cref="TubularString.ComputeDepths"/>.</summary>
public class StringComponent : AuditedEntity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public Guid StringId { get; private set; }

    /// <summary>1 for the top of the string, then 2, 3 downwards.</summary>
    public int Sequence { get; internal set; }

    public Guid ComponentTypeId { get; private set; }

    public int Quantity { get; private set; }

    public decimal Length { get; private set; }

    public decimal? OutsideDiameter { get; private set; }

    public decimal? InsideDiameter { get; private set; }

    public decimal? Weight { get; private set; }

    public string? Grade { get; private set; }

    public string? Connection { get; private set; }

    public string? Coating { get; private set; }

    public string? Manufacturer { get; private set; }

    public string? Model { get; private set; }

    public string? SerialNumber { get; private set; }

    public string? Comments { get; private set; }

    protected StringComponent()
    {
    }

    internal StringComponent(Guid id, Guid stringId, int sequence, ComponentValues values, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        StringId = stringId;
        Sequence = sequence;
        Set(values);
    }

    internal void Set(ComponentValues values)
    {
        values.Validate();
        ComponentTypeId = values.ComponentTypeId;
        Quantity = values.Quantity;
        Length = values.Length;
        OutsideDiameter = values.OutsideDiameter;
        InsideDiameter = values.InsideDiameter;
        Weight = values.Weight;
        Grade = DetailRules.Clean(values.Grade);
        Connection = DetailRules.Clean(values.Connection);
        Coating = DetailRules.Clean(values.Coating);
        Manufacturer = DetailRules.Clean(values.Manufacturer);
        Model = DetailRules.Clean(values.Model);
        SerialNumber = DetailRules.Clean(values.SerialNumber);
        Comments = DetailRules.Clean(values.Comments);
    }

    public ComponentValues ToValues() => new(
        ComponentTypeId, Quantity, Length, OutsideDiameter, InsideDiameter, Weight, Grade, Connection, Coating,
        Manufacturer, Model, SerialNumber, Comments);
}
