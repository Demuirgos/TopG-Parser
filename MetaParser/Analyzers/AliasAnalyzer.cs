using System;
using System.Collections.Generic;
using System.Linq;
using MetaParser.Analyzers.Errors;
using MetaParser.SyntaxTree.Types;

namespace MetaParser.Analyzers
{
    [AnalyzerOrder(2)]
    public class AliasAnalyzer(AnalyzerContext context) : ISyntaxAnalyzer
    {
        public Task<SyntaxAnalyzerError?> Analyze()
        {
            foreach (var rule in context.Grammar.Rules)
            {
                var syntaxAnalyzerErrors = Analyze(rule.Key);
                if(syntaxAnalyzerErrors is not null) {
                    return Task.FromResult<SyntaxAnalyzerError?>(syntaxAnalyzerErrors);
                }
            }
            return Task.FromResult<SyntaxAnalyzerError?>(null);
        }

        private SyntaxAnalyzerError? Analyze(string grammarName)
        {
            if (context.Grammar.Rules.TryGetValue(grammarName, out TreeNode definition))
            {
                if (definition is Identifier id)
                {
                    if (id.Value == grammarName)
                    {
                        return new AliasFoundError(grammarName);
                    }
                    else
                    {
                        return Analyze(id.Value);
                    }
                }
            }

            return null;
        }
    }
}