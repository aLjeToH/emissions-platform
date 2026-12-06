using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class KpiLevel
{
    public int KpiLevelId { get; set; }

    public string FactCode { get; set; } = null!;

    public string SourceFactCode { get; set; } = null!;

    public string LevelCode { get; set; } = null!;

    public string LevelNameUa { get; set; } = null!;

    public decimal? MinExclusive { get; set; }

    public decimal? MaxInclusive { get; set; }

    public int SortOrder { get; set; }

    public string? JustificationUa { get; set; }

    public virtual FactDefinition FactCodeNavigation { get; set; } = null!;

    public virtual FactDefinition SourceFactCodeNavigation { get; set; } = null!;
}
