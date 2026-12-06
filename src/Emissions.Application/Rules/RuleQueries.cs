using Emissions.Application.Common.Validation;
using Emissions.Domain.Rules;
using FluentValidation;

namespace Emissions.Application.Rules;

public sealed class RuleListQuery
{
    public const int MaxPageSize = 100;

    /// <summary>NORMATIVE, EXPERT or DATA_MINING.</summary>
    public string? Source { get; init; }

    /// <summary>BASE or MODIFIER.</summary>
    public string? Type { get; init; }

    public bool? IsActive { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 100;
}

public sealed class RuleAuditQuery
{
    public const int MaxPageSize = 100;

    public string? RuleCode { get; init; }

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}

public sealed class RuleListQueryValidator : AbstractValidator<RuleListQuery>
{
    public RuleListQueryValidator()
    {
        RuleFor(q => q.Source)
            .Must(s => RuleEditPolicy.KnowledgeSources.Contains(s!))
            .When(q => q.Source is not null)
            .WithMessage("Source must be one of: NORMATIVE, EXPERT, DATA_MINING.");
        RuleFor(q => q.Type)
            .Must(t => RuleEditPolicy.RuleTypes.Contains(t!))
            .When(q => q.Type is not null)
            .WithMessage("Type must be BASE or MODIFIER.");
        RuleFor(q => q.Page).PageNumber();
        RuleFor(q => q.PageSize).PageSize(RuleListQuery.MaxPageSize);
    }
}

public sealed class RuleAuditQueryValidator : AbstractValidator<RuleAuditQuery>
{
    public RuleAuditQueryValidator()
    {
        RuleFor(q => q.RuleCode).MaximumLength(20);
        RuleFor(q => q.From)
            .LessThanOrEqualTo(q => q.To).WithMessage("'from' must not be later than 'to'.")
            .When(q => q.From is not null && q.To is not null);
        RuleFor(q => q.Page).PageNumber();
        RuleFor(q => q.PageSize).PageSize(RuleAuditQuery.MaxPageSize);
    }
}
