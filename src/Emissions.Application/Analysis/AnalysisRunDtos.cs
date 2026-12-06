using Emissions.Application.Common.Validation;
using FluentValidation;

namespace Emissions.Application.Analysis;

/// <param name="RequestedBy">Id of the user who queued the run.</param>
/// <param name="RequestedByEmail">E-mail of that user; null if the account no longer exists.</param>
public sealed record AnalysisRunDto(
    int Id,
    int Year,
    string Status,
    string RequestedBy,
    string? RequestedByEmail,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    double? DurationSeconds,
    int? ProcessedCount,
    int? InferenceRunId,
    string? Error);

/// <summary>Body of POST /analysis-runs.</summary>
public sealed record StartAnalysisRequest(int? Year);

public sealed class StartAnalysisRequestValidator : AbstractValidator<StartAnalysisRequest>
{
    public StartAnalysisRequestValidator() => RuleFor(r => r.Year).NotNull().Year();
}

public sealed class AnalysisRunListQuery
{
    public const int MaxPageSize = 100;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}

public sealed class AnalysisRunListQueryValidator : AbstractValidator<AnalysisRunListQuery>
{
    public AnalysisRunListQueryValidator()
    {
        RuleFor(q => q.Page).PageNumber();
        RuleFor(q => q.PageSize).PageSize(AnalysisRunListQuery.MaxPageSize);
    }
}

/// <summary>Outcome of a request to queue a run.</summary>
public enum QueueAnalysisOutcome
{
    Queued,

    /// <summary>A run for this year is already queued or running.</summary>
    AlreadyActive,

    /// <summary>The fact table has no data for this year.</summary>
    NoDataForYear,
}

public sealed record QueueAnalysisResult(QueueAnalysisOutcome Outcome, AnalysisRunDto? Run);
