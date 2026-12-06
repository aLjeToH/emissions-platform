using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class InferenceRun
{
    public int RunId { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public int? YearFrom { get; set; }

    public int? YearTo { get; set; }

    public int? ActiveRules { get; set; }

    public int? CasesCount { get; set; }

    public int? FactsCount { get; set; }

    public int? FiringsCount { get; set; }
}
