using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class RuleCondition
{
    public int RuleId { get; set; }

    public int ConditionNo { get; set; }

    public string FactCode { get; set; } = null!;

    public string Operator { get; set; } = null!;

    public string Value { get; set; } = null!;

    public virtual FactDefinition FactCodeNavigation { get; set; } = null!;

    public virtual Rule Rule { get; set; } = null!;
}
