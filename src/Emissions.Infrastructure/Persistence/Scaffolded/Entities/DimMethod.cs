using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class DimMethod
{
    public int MethodSk { get; set; }

    public string MethodTypeCode { get; set; } = null!;

    public string? MethodTypeName { get; set; }

    public string MethodCode { get; set; } = null!;

    public string? MethodName { get; set; }

    public virtual ICollection<FactPollutantReleases> FactPollutantReleases { get; set; } = new List<FactPollutantReleases>();
}
