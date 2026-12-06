using System;
using System.Collections.Generic;

namespace Emissions.Infrastructure.Persistence.Scaffolded.Entities;

public partial class AssessmentCase
{
    public long CaseId { get; set; }

    public int RunId { get; set; }

    public int FacilitySk { get; set; }

    public int PollutantSk { get; set; }

    public int Year { get; set; }

    public string? CountryCode { get; set; }

    public int ActivitySk { get; set; }

    public string? ActivityCode { get; set; }

    public string? SectorCode { get; set; }

    public string? PollutantCode { get; set; }

    public double? ReleaseKg { get; set; }

    public double? AccidentalKg { get; set; }

    public double? Baseline3YKg { get; set; }

    public double? TrendIndex { get; set; }

    public double? AccidentalShare { get; set; }

    public double? ContributionShare { get; set; }

    public int? GroupFacilities { get; set; }

    public string? SizeClass { get; set; }

    public string? MethodType { get; set; }

    public string? HistoryBand { get; set; }

    public string? GroupBand { get; set; }

    public string? ClusterCode { get; set; }
}
