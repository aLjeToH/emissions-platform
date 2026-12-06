using Emissions.Domain.Rules;

namespace Emissions.UnitTests.Domain;

public class RuleEditPolicyTests
{
    [Theory]
    [InlineData("EXPERT", true)]
    [InlineData("NORMATIVE", false)]
    [InlineData("DATA_MINING", false)]
    [InlineData("expert", false)]
    public void Only_expert_rules_are_editable(string source, bool editable)
    {
        Assert.Equal(editable, RuleEditPolicy.CanEditContent(source));
    }

    [Theory]
    [InlineData("EXPERT")]
    [InlineData("NORMATIVE")]
    [InlineData("DATA_MINING")]
    public void Every_rule_can_be_switched_on_and_off(string source)
    {
        Assert.True(RuleEditPolicy.CanChangeStatus(source));
    }

    [Fact]
    public void Base_rule_with_rank_is_valid()
    {
        Assert.Null(RuleEditPolicy.CheckConclusion("BASE", priorityRank: 3, priorityShift: null));
    }

    [Fact]
    public void Modifier_rule_with_shift_is_valid()
    {
        Assert.Null(RuleEditPolicy.CheckConclusion("MODIFIER", priorityRank: null, priorityShift: 1));
    }

    [Theory]
    [InlineData("BASE", null, null)]
    [InlineData("BASE", 3, 1)]
    [InlineData("MODIFIER", null, null)]
    [InlineData("MODIFIER", 2, 0)]
    [InlineData("OTHER", 1, null)]
    public void Conclusion_must_match_rule_type(string type, int? rank, int? shift)
    {
        Assert.NotNull(RuleEditPolicy.CheckConclusion(type, rank, shift));
    }
}
