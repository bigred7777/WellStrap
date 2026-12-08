namespace WellheadDynamics.WellStrap.Wells;

/// <summary>How a component is drawn on the schematic. Chosen on the component type; Generic is a plain box.</summary>
public enum ComponentSymbol
{
    Generic = 0,
    Pipe = 1,
    Collar = 2,
    Shoe = 3,
    Hanger = 4,
    Packer = 5,
    Anchor = 6,
    Nipple = 7,
    Pump = 8,
    EspPump = 9,
    EspMotor = 10,
    GasSeparator = 11,
    SinkerBar = 12,
    PolishedRod = 13,
    Crossover = 14
}

/// <summary>How a plug or a piece of junk is drawn on the schematic. Chosen on the plug type.</summary>
public enum PlugSymbol
{
    Generic = 0,
    CementPlug = 1,
    BridgePlug = 2,
    Retainer = 3,
    Packer = 4,
    Fish = 5,
    Fill = 6
}
