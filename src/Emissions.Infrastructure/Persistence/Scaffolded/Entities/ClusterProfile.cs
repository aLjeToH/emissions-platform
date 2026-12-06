using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class ClusterProfile
{
    public string ClusterCode { get; set; } = null!;

    public int Facilities { get; set; }

    public string? AutoLabel { get; set; }

    public string? ClusterNameUa { get; set; }

    public double? AvgSizeQuintile { get; set; }

    public double? ShareIncrease { get; set; }

    public double? ShareDecrease { get; set; }

    public double? Volatility { get; set; }

    public double? ShareKeySource { get; set; }

    public double? ShareAccident { get; set; }

    public double? ShareMeasured { get; set; }

    public double? LogPollutants { get; set; }

    public double? YearsReported { get; set; }

    public string? TopSectors { get; set; }
}
