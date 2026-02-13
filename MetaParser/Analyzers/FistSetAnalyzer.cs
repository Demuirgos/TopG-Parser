using MetaParser.Analyzers.Errors;
using MetaParser.SyntaxTree.Types;
using System;
using System.Collections.Generic;
using System.Text;
using System.Xml.Linq;

namespace MetaParser.Analyzers
{
    [AnalyzerOrder(4)]
    public class FistSetAnalyzer(AnalyzerContext context) : ISyntaxAnalyzer
    {
        private readonly Dictionary<TreeNode, List<TreeNode>> firstSetCache = new Dictionary<TreeNode, List<TreeNode>>();

        public Task<SyntaxAnalyzerError?> Analyze()
        {
            foreach (var rule in context.Grammar.Rules)
            {
                _ = FirstOf(rule.Value);
            }

            var result = CheckConflicts();

            return Task.FromResult<SyntaxAnalyzerError?>(result);
        }

        public FirstSetConflictError? CheckConflicts()
        {
            foreach (var rule in context.Grammar.Rules)
            {
                var conflictFound = ConflictExists(rule.Value);
                if (conflictFound)
                {
                    return new FirstSetConflictError(rule.Key);
                }
            }
            return null; // No conflicts
        }

        private bool ConflictExists(TreeNode node)
        {
            switch (node)
            {
                case Operation operation when operation.Operator == Operator.Or:
                    foreach (var operand in operation.Operands)
                    {
                        for (var i = 0; i < operation.Operands.Length; i++)
                        {
                            for (var j = i + 1; j < operation.Operands.Length; j++)
                            {
                                var firstSetI = FirstOf(operation.Operands[i]);
                                var firstSetJ = FirstOf(operation.Operands[j]);
                                if (firstSetI.Intersect(firstSetJ).Any())
                                {
                                    return true; // Conflict detected
                                }
                            }
                        }
                    }
                    break;
                default:
                    break;
                    // For other node types, we can assume no conflicts at this level
            }
            return false;
        }

        public List<TreeNode> FirstOf(TreeNode node)
        {
            if(firstSetCache.TryGetValue(node, out var cachedFirstSet))
            {
                return cachedFirstSet;
            }

            var firstSet = new List<TreeNode>();
            firstSetCache[node] = firstSet;

            switch (node)
            {
                case Operation operation when operation.Operator == Operator.Or:
                    foreach (var operand in operation.Operands)
                    {
                        firstSet.AddRange(FirstOf(operand));
                    }
                    break;
                case Operation operation when operation.Operator == Operator.And:
                    foreach (var operand in operation.Operands)
                    {
                        if(operand.IsNullable(context))
                        {
                            break;
                        }
                        firstSet.AddRange(FirstOf(operand));
                    }
                    break;
                case Quantification quantification:
                    firstSet =  FirstOf(quantification.Operand);
                    break;
                case Parentheses parentheses:
                    firstSet = FirstOf(parentheses.Operand);
                    break;
                case Atom atom:
                    switch (atom)
                    {
                        case Identifier identifier:
                            firstSet = FirstOf(context.Grammar.Rules[identifier.Value]);
                            break;
                        default:
                            firstSet = [atom];
                            break;
                    }
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported node type: {node.GetType().Name}");
            }

            firstSetCache[node] = firstSet;
            return firstSet;
        }
    }
}
