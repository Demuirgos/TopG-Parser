using System;
using System.Collections.Generic;
using System.Linq;
using MetaParser.Analyzers.Errors;
using MetaParser.SyntaxTree.Types;

namespace MetaParser.Analyzers
{
    [AnalyzerOrder(1)]
    public class UndefinedReferenceAnalyzer(AnalyzerContext context) : ISyntaxAnalyzer
    {
        private readonly Dictionary<string, bool> visited = new Dictionary<string, bool>();
        public async Task<SyntaxAnalyzerError?> Analyze()
        {
            foreach (var rule in context.Grammar.Rules)
            {
                var syntaxAnalyzerErrors = Analyze(rule.Key);
                if(syntaxAnalyzerErrors is not null) {
                    return syntaxAnalyzerErrors;
                }
            }
            return null;
        }

        public SyntaxAnalyzerError? Analyze(string grammarName) 
        {
            if(visited.TryGetValue(grammarName, out var isVisited) && isVisited) {
                return null; // Already analyzed this rule and it's not undefined
            } else {
                visited[grammarName] = true; // Mark this rule as visited
            }

            if (!context.Grammar.Rules.ContainsKey(grammarName))
            {
                return new UndefinedReferenceError(grammarName);
            }

            if (context.Grammar.TryGetValue(grammarName, out TreeNode definition))
            {
                var rerror = TraverseNode(definition);
                if (rerror is not null)
                {
                    return rerror;
                }
            }

            return null;
        }

        private SyntaxAnalyzerError? TraverseNode(TreeNode definition)
        {
            switch (definition)
            {
                case Operation op:
                {
                    foreach (var operand in op.Operands)
                    {
                        var rerror = TraverseNode(operand);
                        if (rerror is not null)
                        {
                            return rerror;
                        }
                    }
                    break;
                    
                }
                case Quantification quant:
                {
                    return TraverseNode(quant.Operand);
                    
                }
                case Parentheses paren:
                {
                    return TraverseNode(paren.Operand);
                }
                case Atom atom:
                {
                    switch (atom)
                    {
                        case Identifier id:
                            return Analyze(id.Value);
                        default:
                            // Atoms that are not identifiers do not contain references to other rules, so we can ignore them
                            break;
                    }
                    // Atoms do not contain references to other rules, so we can ignore them
                    break;
                    
                }
                default:
                    // Handle other TreeNode types as needed
                    break;
                // Handle other TreeNode types as needed
            }
            return null;
        }
    }
}