using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class DimMedium
{
    public int MediumSk { get; set; }

    public string MediumName { get; set; } = null!;

    public string FlowType { get; set; } = null!;

    public virtual ICollection<FactPollutantReleases> FactPollutantReleases { get; set; } = new List<FactPollutantReleases>();
}
