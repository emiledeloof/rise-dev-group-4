using System.Linq.Expressions;
using System.Reflection;

namespace Rise.Services.Common;

/// <summary>
/// Lets a query projection reuse a rule written once as an expression, e.g. <c>Booking.ContactNameExpression</c>.
/// <para>
/// EF runs such a rule on its own (<c>query.OrderBy(Booking.ContactNameExpression)</c>), but not inside a
/// <c>Select(b => new { ... })</c>: there C# can only call it, and EF cannot translate a call.
/// <see cref="Inline{TSource, TResult}"/> puts the body of the rule in place of each <see cref="Apply{T, TResult}"/>
/// before EF sees the query, so EF gets the same tree as if the rule had been written out by hand.
/// </para>
/// </summary>
/// <example>
/// <code>
/// .Select(QueryRule.Inline((Booking b) => new { GuestName = Booking.ContactNameExpression.Apply(b) }))
/// </code>
/// </example>
public static class QueryRule
{
    private static readonly MethodInfo ApplyMethod = typeof(QueryRule).GetMethod(nameof(Apply))!;

    /// <summary>
    /// marks where a rule goes in a projection given to <see cref="Inline{TSource, TResult}"/>, never runs on its own
    /// </summary>
    public static TResult Apply<T, TResult>(this Expression<Func<T, TResult>> rule, T value)
        => throw new InvalidOperationException($"{nameof(Apply)} only works inside a projection given to {nameof(QueryRule)}.{nameof(Inline)}.");

    /// <summary>
    /// the projection with each <c>rule.Apply(x)</c> replaced by the body of the rule, for <c>x</c>
    /// </summary>
    public static Expression<Func<TSource, TResult>> Inline<TSource, TResult>(Expression<Func<TSource, TResult>> projection)
        => (Expression<Func<TSource, TResult>>)new ApplyInliner().Visit(projection);

    private sealed class ApplyInliner : ExpressionVisitor
    {
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (!node.Method.IsGenericMethod || node.Method.GetGenericMethodDefinition() != ApplyMethod)
            {
                return base.VisitMethodCall(node);
            }

            // the rule is a static field, read its value once here, EF never sees the field
            var rule = (LambdaExpression)Expression.Lambda(node.Arguments[0]).Compile().DynamicInvoke()!;
            var value = Visit(node.Arguments[1]);
            // visited again, a rule may itself use Apply
            return Visit(new ParameterReplacer(rule.Parameters[0], value).Visit(rule.Body));
        }
    }

    private sealed class ParameterReplacer(ParameterExpression parameter, Expression value) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == parameter ? value : node;
    }
}
