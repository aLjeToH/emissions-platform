using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class DimDate
{
    public int DateSk { get; set; }

    public DateOnly FullDate { get; set; }

    public int Year { get; set; }

    public int Quarter { get; set; }

    public int Month { get; set; }

    public int DayOfMonth { get; set; }

    public virtual ICollection<FactPollutantReleases> FactPollutantReleases { get; set; } = new List<FactPollutantReleases>();
}
