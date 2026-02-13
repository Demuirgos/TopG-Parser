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


        private Dictionary<TreeNode, int> _specificityCache = new();
        private int CalculateSpecificity(TreeNode node)
        {
            if(_specificityCache.TryGetValue(node, out var cachedSpecificity))
            {
                return cachedSpecificity;
            }

            var specificity = 0;
            _specificityCache[node] = specificity;

            switch (node)
            {
                case Operation op when op.Operator == Operator.And:
                    // Sequences are more specific - sum of all operands
                    specificity = op.Operands.Sum(CalculateSpecificity) + 10;
                    break;
                case Operation op when op.Operator == Operator.Or:
                    // Choice - take minimum specificity
                    specificity = op.Operands.Min(CalculateSpecificity);
                    break;
                case Quantification quant:
                    // Quantifiers are less specific (can match empty)
                    specificity = CalculateSpecificity(quant.Operand) - 5;
                    break;
                case Parentheses paren:
                    specificity = CalculateSpecificity(paren.Operand);
                    break;
                case Identifier id:
                    // Identifiers reference other rules - look them up
                    if (context.Grammar.Rules.TryGetValue(id.Value, out var definition))
                    {
                        specificity = CalculateSpecificity(definition) + 1;
                        break;
                    }
                    specificity = 1;
                    break;
                case SyntaxTree.Types.String str:
                    // Literal strings are specific
                    specificity = 5 + str.Value.Length;
                    break;

                case SyntaxTree.Types.Regex regex:
                    specificity = 3;
                    break;
                default:
                    return 1;
            }

            _specificityCache[node] = specificity;
            return specificity;
        }

        private FirstSetConflictError? CheckConflicts()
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
                                    var specificityI = CalculateSpecificity(operation.Operands[i]);
                                    var specificityJ = CalculateSpecificity(operation.Operands[j]);
                                    if (specificityI <= specificityJ)
                                    {
                                        return true; // Conflict found
                                    }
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
