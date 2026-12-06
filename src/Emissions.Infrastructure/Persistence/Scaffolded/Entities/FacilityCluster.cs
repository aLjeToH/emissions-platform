using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class FacilityCluster
{
    public int FacilitySk { get; set; }

    public string ClusterCode { get; set; } = null!;

    public double? DistanceToCentre { get; set; }
}
