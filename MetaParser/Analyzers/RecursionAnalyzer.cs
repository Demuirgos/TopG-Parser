using System;
using System.Collections.Generic;
using System.Linq;
using MetaParser.Analyzers.Errors;
using MetaParser.SyntaxTree.Types;

namespace MetaParser.Analyzers
{
    [AnalyzerOrder(-1)]
    public class RecursionAnalyzer(AnalyzerContext context) : ISyntaxAnalyzer
    {
        private Dictionary<string, bool> visited = new Dictionary<string, bool>();

        public async Task<SyntaxAnalyzerError?> Analyze()
        {
            foreach (var rule in context.Grammar.Rules)
            {
                var syntaxAnalyzerErrors = Analyze(new List<string>(), rule.Key);
                if(syntaxAnalyzerErrors is not null) {
                    return syntaxAnalyzerErrors;
                }
            }
            return null;
        }

        public SyntaxAnalyzerError? Analyze(List<string> path, string grammarName) 
        {
            if(visited.TryGetValue(grammarName, out var isVisited) && isVisited) {
                return null; // Already analyzed this rule and it's not recursive
            } else {
                visited[grammarName] = true; // Mark this rule as visited
            }

            if (path.Contains(grammarName))
            {
                return new RecursiveGrammarError(path.ToArray(), grammarName);
            }

            path.Add(grammarName);

            if (context.Grammar.TryGetValue(grammarName, out TreeNode definition))
            {
                var error = TraverseNode(path, definition);
                if (error is not null)
                {
                    return error;
                }
            }

            path.RemoveAt(path.Count - 1);
            return null;
        }

        private SyntaxAnalyzerError? TraverseNode(List<string> path, TreeNode definition)
        {
            switch (definition)
            {
                case Operation op:
                {
                    foreach (var operand in op.Operands)
                    {
                        var error = TraverseNode(path, operand);
                        if (error is not null)
                        {
                            return error;
                        }
                    }
                    break;
                    
                }
                case Quantification quant:
                {
                    return TraverseNode(path, quant.Operand);
                    
                }
                case Parentheses paren:
                {
                    return TraverseNode(path, paren.Operand);
                }
                case Atom atom:
                {
                    switch (atom)
                    {
                        case Identifier id:
                            return Analyze(path, id.Value);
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