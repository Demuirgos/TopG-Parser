using MetaParser.Analyzers.Errors;
using MetaParser.SyntaxTree.Types;

namespace MetaParser.Analyzers
{
    // Catches `<Rule>*` / `<Rule>+` where Rule can match the empty string — distinct from
    // LeftRecursionAnalyzer's concern (a rule calling back into itself before consuming input),
    // this is a *loop construct* that can spin without consuming input even with no recursive
    // rule reference involved at all (e.g. `X -> <Empty>*` directly).
    [AnalyzerOrder(3)]
    public class NullableQuantifierAnalyzer(AnalyzerContext context) : ISyntaxAnalyzer
    {
        public Task<SyntaxAnalyzerError?> Analyze()
        {
            foreach (var rule in context.Grammar.Rules)
            {
                var error = Find(rule.Key, rule.Value);
                if (error is not null)
                {
                    return Task.FromResult<SyntaxAnalyzerError?>(error);
                }
            }
            return Task.FromResult<SyntaxAnalyzerError?>(null);
        }

        private SyntaxAnalyzerError? Find(string ruleName, TreeNode node)
        {
            switch (node)
            {
                case Operation op:
                    foreach (var operand in op.Operands)
                    {
                        var error = Find(ruleName, operand);
                        if (error is not null)
                        {
                            return error;
                        }
                    }
                    return null;

                case Quantification quant:
                    if (quant.Operator is Quantifier.ZeroOrMore or Quantifier.OneOrMore
                        && quant.Operand.IsNullable(context))
                    {
                        return new NonProductiveLoopError(ruleName, quant);
                    }
                    return Find(ruleName, quant.Operand);

                case Parentheses paren:
                    return Find(ruleName, paren.Operand);

                default:
                    // Atoms are leaves; a referenced rule's own body is checked on its own turn
                    // in the foreach above, so there's no need to cross into it here.
                    return null;
            }
        }
    }
}
