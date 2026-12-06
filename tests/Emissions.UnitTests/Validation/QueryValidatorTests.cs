using Emissions.Application.Assessments;
using Emissions.Application.Facilities;
using Emissions.Application.Stats;
using FluentValidation.TestHelper;

namespace Emissions.UnitTests.Validation;

public class FacilitySearchQueryValidatorTests
{
    private readonly FacilitySearchQueryValidator _validator = new();

    [Fact]
    public void Defaults_are_valid()
    {
        _validator.TestValidate(new FacilitySearchQuery()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void All_filters_with_correct_values_are_valid()
    {
        var query = new FacilitySearchQuery
        {
            Search = "Bełchatów", Country = "pl", Sector = "1", Pollutant = "PM2.5", Page = 3, PageSize = 100, Sort = "-country",
        };

        _validator.TestValidate(query).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void Page_size_must_be_between_1_and_100(int pageSize)
    {
        _validator.TestValidate(new FacilitySearchQuery { PageSize = pageSize })
            .ShouldHaveValidationErrorFor(q => q.PageSize);
    }

    [Fact]
    public void Page_must_be_positive()
    {
        _validator.TestValidate(new FacilitySearchQuery { Page = 0 })
            .ShouldHaveValidationErrorFor(q => q.Page);
    }

    [Theory]
    [InlineData("bad")]
    [InlineData("Name")]
    [InlineData("--name")]
    public void Unknown_sort_is_rejected(string sort)
    {
        _validator.TestValidate(new FacilitySearchQuery { Sort = sort })
            .ShouldHaveValidationErrorFor(q => q.Sort);
    }

    [Theory]
    [InlineData("DEU")]
    [InlineData("D")]
    [InlineData("1A")]
    public void Country_must_be_two_letters(string country)
    {
        _validator.TestValidate(new FacilitySearchQuery { Country = country })
            .ShouldHaveValidationErrorFor(q => q.Country);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("10")]
    [InlineData("N/A")]
    public void Sector_must_be_1_to_9(string sector)
    {
        _validator.TestValidate(new FacilitySearchQuery { Sector = sector })
            .ShouldHaveValidationErrorFor(q => q.Sector);
    }

    [Theory]
    [InlineData("CO2'; DROP TABLE x--")]
    [InlineData("NO X")]
    public void Pollutant_code_allows_only_letters_digits_dot_and_dash(string pollutant)
    {
        _validator.TestValidate(new FacilitySearchQuery { Pollutant = pollutant })
            .ShouldHaveValidationErrorFor(q => q.Pollutant);
    }
}

public class FacilityEmissionsQueryValidatorTests
{
    private readonly FacilityEmissionsQueryValidator _validator = new();

    [Fact]
    public void From_greater_than_to_is_rejected()
    {
        _validator.TestValidate(new FacilityEmissionsQuery { From = 2022, To = 2020 })
            .ShouldHaveValidationErrorFor(q => q.From);
    }

    [Fact]
    public void Open_range_is_valid()
    {
        _validator.TestValidate(new FacilityEmissionsQuery { From = 2020 }).ShouldNotHaveAnyValidationErrors();
    }
}

public class StatsQueryValidatorTests
{
    [Fact]
    public void Top_emitters_require_year_and_pollutant()
    {
        var result = new TopEmittersQueryValidator().TestValidate(new TopEmittersQuery());

        result.ShouldHaveValidationErrorFor(q => q.Year);
        result.ShouldHaveValidationErrorFor(q => q.Pollutant);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void Top_emitters_limit_is_1_to_100(int limit)
    {
        new TopEmittersQueryValidator()
            .TestValidate(new TopEmittersQuery { Year = 2022, Pollutant = "NOX", Limit = limit })
            .ShouldHaveValidationErrorFor(q => q.Limit);
    }

    [Fact]
    public void Top_emitters_valid_query_passes()
    {
        new TopEmittersQueryValidator()
            .TestValidate(new TopEmittersQuery { Year = 2022, Pollutant = "NOX", Country = "PL", Limit = 5 })
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Country_trend_requires_country_and_pollutant()
    {
        var result = new CountryTrendQueryValidator().TestValidate(new CountryTrendQuery());

        result.ShouldHaveValidationErrorFor(q => q.Country);
        result.ShouldHaveValidationErrorFor(q => q.Pollutant);
    }

    [Fact]
    public void Country_trend_from_greater_than_to_is_rejected()
    {
        new CountryTrendQueryValidator()
            .TestValidate(new CountryTrendQuery { Country = "PL", Pollutant = "NOX", From = 2022, To = 2018 })
            .ShouldHaveValidationErrorFor(q => q.From);
    }
}

public class AssessmentQueryValidatorTests
{
    [Fact]
    public void Search_requires_year()
    {
        new AssessmentSearchQueryValidator().TestValidate(new AssessmentSearchQuery())
            .ShouldHaveValidationErrorFor(q => q.Year);
    }

    [Fact]
    public void Search_by_facility_does_not_need_year()
    {
        new AssessmentSearchQueryValidator().TestValidate(new AssessmentSearchQuery { FacilityId = 88920 })
            .ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void Priority_must_be_0_to_4(int priority)
    {
        new AssessmentSearchQueryValidator().TestValidate(new AssessmentSearchQuery { Year = 2022, Priority = priority })
            .ShouldHaveValidationErrorFor(q => q.Priority);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Priority_bounds_are_valid(int priority)
    {
        new AssessmentSearchQueryValidator().TestValidate(new AssessmentSearchQuery { Year = 2022, Priority = priority })
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Summary_requires_year()
    {
        new AssessmentSummaryQueryValidator().TestValidate(new AssessmentSummaryQuery())
            .ShouldHaveValidationErrorFor(q => q.Year);
    }
}
