using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class DimSite
{
    public int SiteSk { get; set; }

    public string SiteInspireId { get; set; } = null!;

    public string? SiteName { get; set; }

    public string? CountryCode { get; set; }

    public double? CoordinatesLat { get; set; }

    public double? CoordinatesLon { get; set; }

    public virtual ICollection<DimFacility> DimFacility { get; set; } = new List<DimFacility>();
}
