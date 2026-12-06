using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class DimActivity
{
    public int ActivitySk { get; set; }

    public string ClassificationScheme { get; set; } = null!;

    public string SectorCode { get; set; } = null!;

    public string SectorName { get; set; } = null!;

    public string ActivityCode { get; set; } = null!;

    public string? ActivityName { get; set; }

    public virtual ICollection<DimFacility> DimFacility { get; set; } = new List<DimFacility>();
}
