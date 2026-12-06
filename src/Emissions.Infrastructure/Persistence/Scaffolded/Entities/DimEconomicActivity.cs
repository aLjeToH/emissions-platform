using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class DimEconomicActivity
{
    public int EconomicActivitySk { get; set; }

    public string ClassificationScheme { get; set; } = null!;

    public string EconomicActivityCode { get; set; } = null!;

    public string? EconomicActivityName { get; set; }

    public virtual ICollection<DimFacility> DimFacility { get; set; } = new List<DimFacility>();
}
