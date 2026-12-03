using System.Linq.Expressions;
using Rise.Services.Common;

namespace Rise.Services.Tests.Common;

/// <summary>
/// a rule written once as an expression, put into a query projection so EF can translate it
/// </summary>
public class QueryRuleShould
{
    private static readonly Expression<Func<string, int>> LengthRule = s => s.Length;

    private static readonly Expression<Func<string, int>> DoubleLengthRule = s => LengthRule.Apply(s) * 2;

    [Fact]
    public void PutTheBodyOfTheRuleInPlaceOfApply()
    {
        var projection = QueryRule.Inline((string s) => new { s, Length = LengthRule.Apply(s) });

        // nothing left for EF to call, only the body of the rule
        projection.ToString().ShouldNotContain(nameof(QueryRule.Apply));
        projection.Compile()("hotel").Length.ShouldBe(5);
    }

    [Fact]
    public void PutTheRuleOnTheValueGivenToApply()
    {
        var projection = QueryRule.Inline((string[] words) => new { Second = LengthRule.Apply(words[1]) });

        projection.Compile()(["a", "suite"]).Second.ShouldBe(5);
    }

    [Fact]
    public void InlineARuleThatUsesAnotherRule()
    {
        var projection = QueryRule.Inline((string s) => DoubleLengthRule.Apply(s));

        projection.ToString().ShouldNotContain(nameof(QueryRule.Apply));
        projection.Compile()("room").ShouldBe(8);
    }

    [Fact]
    public void RefuseToRunApplyOutsideInline()
        => Should.Throw<InvalidOperationException>(() => LengthRule.Apply("room"));
}
