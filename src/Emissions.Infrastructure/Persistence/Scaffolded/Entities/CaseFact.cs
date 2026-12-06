using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class CaseFact
{
    public long CaseId { get; set; }

    public string FactCode { get; set; } = null!;

    public string FactValue { get; set; } = null!;

    public double? NumValue { get; set; }
}
