namespace WellheadDynamics.WellStrap.Regulatory;

public enum DispositionProduct
{
    Oil = 1,
    Gas = 2
}

/// <summary>What a disposition was entered as.</summary>
public enum DispositionSource
{
    Meter = 1,
    Ticket = 2,
    DirectEntry = 3
}

public enum LineKind
{
    Id = 1,

    /// <summary>Production of completions that have no regulatory ID.</summary>
    NoId = 2,

    /// <summary>What the battery made or moved on days nobody was allocated, so that the battery still adds up.</summary>
    NotAllocated = 3,

    /// <summary>Completions the caller may not see. Worked out so the rest is right, and never shown.</summary>
    Hidden = 4
}

/// <summary>Why a volume has no disposition code, which says where it is put right.</summary>
public enum NoCodeReason
{
    MeterHasNoType = 1,
    TypeHasNoCode = 2,
    TicketHasNoDisposition = 3,
    DispositionHasNoCode = 4,
    NoCodeTakesDirectEntry = 5
}

public static class RegulatoryConsts
{
    public const int MaxCodeLength = 4;
    public const int MaxCodeNameLength = 60;
    public const int MaxDistrictLength = 10;
    public const int MaxPermitLength = 20;
}
