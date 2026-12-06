using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class DimFacility
{
    public int FacilitySk { get; set; }

    public int SiteSk { get; set; }

    public int ActivitySk { get; set; }

    public int EconomicActivitySk { get; set; }

    public string FacilityInspireId { get; set; } = null!;

    public string? FacilityName { get; set; }

    public string? ParentCompanyName { get; set; }

    public string? City { get; set; }

    public string? StreetName { get; set; }

    public virtual DimActivity ActivitySkNavigation { get; set; } = null!;

    public virtual DimEconomicActivity EconomicActivitySkNavigation { get; set; } = null!;

    public virtual ICollection<FactPollutantReleases> FactPollutantReleases { get; set; } = new List<FactPollutantReleases>();

    public virtual DimSite SiteSkNavigation { get; set; } = null!;
}
