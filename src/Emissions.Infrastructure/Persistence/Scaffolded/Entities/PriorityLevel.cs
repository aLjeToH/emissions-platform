using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class PriorityLevel
{
    public int PriorityRank { get; set; }

    public string PriorityCode { get; set; } = null!;

    public string PriorityNameUa { get; set; } = null!;

    public string? Color { get; set; }

    public virtual ICollection<Rule> Rule { get; set; } = new List<Rule>();
}
