namespace AppInt.LogisticsWarehousing.Mapper.Resources.Models;

public sealed class WmtordOrderDataDocument
{
    public WmtordHeader Header { get; init; } = new();

    public IReadOnlyList<WmtordOrderLine> Lines { get; init; } = [];
}

public sealed class WmtordHeader
{
    public string Tanum { get; init; } = string.Empty;

    public string Betyp { get; init; } = string.Empty;

    public string Lznum { get; init; } = string.Empty;

    public string Tapri { get; init; } = string.Empty;

    public string Benum { get; init; } = string.Empty;

    public string? Refnr { get; init; }

    public string? Pldat { get; init; }

    public string? Pzeit { get; init; }
}

public sealed class WmtordOrderLine
{
    public string Tapos { get; init; } = string.Empty;

    public string Matnr { get; init; } = string.Empty;

    public string Charg { get; init; } = string.Empty;

    public string Letyp { get; init; } = string.Empty;

    public string Nlenr { get; init; } = string.Empty;

    public string? Lgtor { get; init; }

    public string? Bestq { get; init; }

    public string? Nsola { get; init; }

    public string? Vfdat { get; init; }

    public WmtordLineMetrics? Z1ltori { get; init; }

    public IReadOnlyList<WmtordClassification> ZmatmasClaf { get; init; } = [];

    public IReadOnlyList<WmtordStorageCategory> Z1movuStcat { get; init; } = [];
}

public sealed class WmtordLineMetrics
{
    public string? Ntgew { get; init; }

    public string? Brgew { get; init; }

    public string? PalCount { get; init; }
}

public sealed class WmtordClassification
{
    public string Atnam { get; init; } = string.Empty;

    public string Ausp1 { get; init; } = string.Empty;
}

public sealed class WmtordStorageCategory
{
    public string? MovCrtyp { get; init; }

    public string? MovStcat { get; init; }

    public string? MovCprop { get; init; }
}
