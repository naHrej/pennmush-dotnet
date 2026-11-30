namespace PennMUSH.Core.Tests.MUSHcode;

using PennMUSH.Core.MUSHcode;
using PennMUSH.Core.Types;
using Xunit;

public class RecursionGuardTests
{
    [Fact]
    public void Evaluate_GlobalEntryDepthGuard_StopsFreshContextRecursion()
    {
        ExpressionEvaluator? evaluator = null;
        evaluator = new ExpressionEvaluator((fn, ctx, args) =>
        {
            if (fn.Equals("loop", System.StringComparison.OrdinalIgnoreCase))
            {
                // Intentionally bypass child-context tracking with a brand new EvaluationContext
                var freshCtx = new EvaluationContext(ctx.Executor, ctx.Enactor);
                return evaluator!.Evaluate("[loop()]", freshCtx);
            }
            return string.Empty;
        });

        var rootCtx = new EvaluationContext(new Dbref(1), new Dbref(1));
        string result = evaluator.Evaluate("[loop()]", rootCtx);
        Assert.Equal(MushError.FunctionRecursionLimitExceeded.Text(), result);
    }
}
