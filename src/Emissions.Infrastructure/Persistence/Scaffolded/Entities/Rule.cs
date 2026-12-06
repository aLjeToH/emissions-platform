using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class Rule
{
    public int RuleId { get; set; }

    public string RuleCode { get; set; } = null!;

    public string RuleType { get; set; } = null!;

    public string Category { get; set; } = null!;

    public string DescriptionUa { get; set; } = null!;

    public int? PriorityRank { get; set; }

    public int? PriorityShift { get; set; }

    public string? ForecastClass { get; set; }

    public string RecommendationUa { get; set; } = null!;

    public string ExplanationUa { get; set; } = null!;

    public string KnowledgeSource { get; set; } = null!;

    public string? SourceReference { get; set; }

    public decimal Confidence { get; set; }

    public int? Support { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public byte[] RowVersion { get; set; } = null!;

    public virtual PriorityLevel? PriorityRankNavigation { get; set; }

    public virtual ICollection<RuleCondition> RuleCondition { get; set; } = new List<RuleCondition>();
}
