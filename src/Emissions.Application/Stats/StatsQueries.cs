using Emissions.Application.Common.Validation;
using FluentValidation;

namespace Emissions.Application.Stats;

/// <summary>Year and pollutant: kilograms of different pollutants cannot be added up, so both are required.</summary>
public class YearPollutantQuery
{
    public int? Year { get; init; }

    public string? Pollutant { get; init; }

    /// <summary>Optional ISO country code.</summary>
    public string? Country { get; init; }
}

public sealed class TopEmittersQuery : YearPollutantQuery
{
    public const int MaxLimit = 100;

    public int Limit { get; init; } = 10;
}

public sealed class CountryTrendQuery
{
    public string? Country { get; init; }

    public string? Pollutant { get; init; }

    public int? From { get; init; }

    public int? To { get; init; }
}

public sealed class YearPollutantQueryValidator : AbstractValidator<YearPollutantQuery>
{
    public YearPollutantQueryValidator()
    {
        RuleFor(q => q.Year).NotNull().Year();
        RuleFor(q => q.Pollutant).NotEmpty().PollutantCode();
        RuleFor(q => q.Country).CountryCode().When(q => q.Country is not null);
    }
}

public sealed class TopEmittersQueryValidator : AbstractValidator<TopEmittersQuery>
{
    public TopEmittersQueryValidator()
    {
        // Rules of the base query plus the limit.
        Include(new YearPollutantQueryValidator());
        RuleFor(q => q.Limit).InclusiveBetween(1, TopEmittersQuery.MaxLimit);
    }
}

public sealed class CountryTrendQueryValidator : AbstractValidator<CountryTrendQuery>
{
    public CountryTrendQueryValidator()
    {
        RuleFor(q => q.Country).NotEmpty().CountryCode();
        RuleFor(q => q.Pollutant).NotEmpty().PollutantCode();
        RuleFor(q => q.From).Year();
        RuleFor(q => q.To).Year();
        RuleFor(q => q.From)
            .LessThanOrEqualTo(q => q.To).WithMessage("'from' must not be greater than 'to'.")
            .When(q => q.From is not null && q.To is not null);
    }
}
