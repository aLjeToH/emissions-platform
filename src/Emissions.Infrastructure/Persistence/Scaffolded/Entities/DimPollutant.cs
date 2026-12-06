using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class DimPollutant
{
    public int PollutantSk { get; set; }

    public string PollutantCode { get; set; } = null!;

    public string? PollutantName { get; set; }

    public virtual ICollection<FactPollutantReleases> FactPollutantReleases { get; set; } = new List<FactPollutantReleases>();
}
