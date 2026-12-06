using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class RuleFiring
{
    public long CaseId { get; set; }

    public int RuleId { get; set; }

    public bool IsSelected { get; set; }
}
