using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class AssessmentResult
{
    public long CaseId { get; set; }

    public int? BaseRuleId { get; set; }

    public int BasePriorityRank { get; set; }

    public int PriorityShift { get; set; }

    public int FinalPriorityRank { get; set; }

    public bool DataCheckRequired { get; set; }

    public string? ForecastClass { get; set; }

    public double? ForecastProbability { get; set; }

    public string? RulesFired { get; set; }

    public string? RecommendationUa { get; set; }

    public string? ExplanationUa { get; set; }
}
