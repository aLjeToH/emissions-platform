using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class FactDefinition
{
    public string FactCode { get; set; } = null!;

    public string FactNameUa { get; set; } = null!;

    public string FactType { get; set; } = null!;

    public string? DescriptionUa { get; set; }

    public virtual ICollection<KpiLevel> KpiLevelFactCodeNavigation { get; set; } = new List<KpiLevel>();

    public virtual ICollection<KpiLevel> KpiLevelSourceFactCodeNavigation { get; set; } = new List<KpiLevel>();

    public virtual ICollection<RuleCondition> RuleCondition { get; set; } = new List<RuleCondition>();
}
