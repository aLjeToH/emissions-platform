using Emissions.Application.Rules;
using FluentValidation.TestHelper;

namespace Emissions.UnitTests.Validation;

public class RuleValidatorTests
{
    private const string RowVersion = "AAAAAAAEq1E="; // 8 bytes

    private readonly UpdateRuleRequestValidator _validator = new();

    private static UpdateRuleRequest Request(params RuleConditionInput[] conditions) => new(
        DescriptionUa: "Аномальне зниження викидів",
        PriorityRank: null,
        PriorityShift: 0,
        RecommendationUa: "Перевірити дані.",
        ExplanationUa: "індекс {TREND}",
        Confidence: 1m,
        Conditions: conditions,
        RowVersion: RowVersion);

    [Fact]
    public void Valid_request_passes()
    {
        _validator.TestValidate(Request(new RuleConditionInput("TREND_INDEX", "<", "0.25")))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void At_least_one_condition_is_required()
    {
        _validator.TestValidate(Request()).ShouldHaveValidationErrorFor(r => r.Conditions);
    }

    [Fact]
    public void Unknown_operator_is_rejected()
    {
        _validator.TestValidate(Request(new RuleConditionInput("TREND_INDEX", "LIKE", "x")))
            .ShouldHaveValidationErrorFor("Conditions[0].Operator");
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0,25")]
    public void Numeric_operator_needs_a_number_with_dot(string value)
    {
        _validator.TestValidate(Request(new RuleConditionInput("TREND_INDEX", "<", value)))
            .ShouldHaveValidationErrorFor("Conditions[0].Value");
    }

    [Fact]
    public void In_list_must_not_have_empty_items()
    {
        _validator.TestValidate(Request(new RuleConditionInput("POLLUTANT", "IN", "CO2,,NOX")))
            .ShouldHaveValidationErrorFor("Conditions[0].Value");
    }

    [Fact]
    public void Lower_threshold_must_be_less_than_upper_for_the_same_fact()
    {
        var result = _validator.TestValidate(Request(
            new RuleConditionInput("TREND_INDEX", ">", "3"),
            new RuleConditionInput("TREND_INDEX", "<", "2")));

        result.ShouldHaveValidationErrorFor(r => r.Conditions);
    }

    [Fact]
    public void Proper_range_for_the_same_fact_is_valid()
    {
        _validator.TestValidate(Request(
                new RuleConditionInput("TREND_INDEX", ">=", "0.95"),
                new RuleConditionInput("TREND_INDEX", "<=", "1.05")))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Thresholds_of_different_facts_are_independent()
    {
        _validator.TestValidate(Request(
                new RuleConditionInput("TREND_INDEX", ">", "3"),
                new RuleConditionInput("CONTRIB_SHARE", "<", "2")))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.5)]
    public void Confidence_is_between_0_and_1(double confidence)
    {
        var request = Request(new RuleConditionInput("TREND_INDEX", "<", "0.25")) with { Confidence = (decimal)confidence };
        _validator.TestValidate(request).ShouldHaveValidationErrorFor(r => r.Confidence);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-base64")]
    [InlineData("AAAA")]
    public void Row_version_must_be_8_bytes_base64(string rowVersion)
    {
        var request = Request(new RuleConditionInput("TREND_INDEX", "<", "0.25")) with { RowVersion = rowVersion };
        _validator.TestValidate(request).ShouldHaveValidationErrorFor(r => r.RowVersion);
    }

    [Fact]
    public void Status_change_requires_flag_and_row_version()
    {
        var result = new SetRuleStatusRequestValidator().TestValidate(new SetRuleStatusRequest(null, ""));

        result.ShouldHaveValidationErrorFor(r => r.IsActive);
        result.ShouldHaveValidationErrorFor(r => r.RowVersion);
    }
}
