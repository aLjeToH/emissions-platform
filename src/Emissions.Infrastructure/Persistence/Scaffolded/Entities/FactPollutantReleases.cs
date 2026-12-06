using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class FactPollutantReleases
{
    public int FacilitySk { get; set; }

    public int DateSk { get; set; }

    public int PollutantSk { get; set; }

    public int MediumSk { get; set; }

    public int MethodSk { get; set; }

    public double? QuantityKg { get; set; }

    public double? AccidentalQuantityKg { get; set; }

    public virtual DimDate DateSkNavigation { get; set; } = null!;

    public virtual DimFacility FacilitySkNavigation { get; set; } = null!;

    public virtual DimMedium MediumSkNavigation { get; set; } = null!;

    public virtual DimMethod MethodSkNavigation { get; set; } = null!;

    public virtual DimPollutant PollutantSkNavigation { get; set; } = null!;
}
