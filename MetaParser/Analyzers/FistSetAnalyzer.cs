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

        private const int BASE_LITERAL_SPECIFICITY = 100;
        private const int BASE_REGEX_SPECIFICITY = 50;
        private const int BASE_IDENTIFIER_SPECIFICITY = 10;
        private const int BASE_SEQUENCE_BONUS = 20;
        private const int FIRST_OPERAND_WEIGHT = 3;

        private const int QUANTIFIER_PENALTY_ZERO_OR_MORE = 30;
        private const int QUANTIFIER_PENALTY_ONE_OR_MORE = 20;
        private const int QUANTIFIER_PENALTY_OPTIONAL = 10;

        private Dictionary<TreeNode, int?> _specificityCache = new();
        private int? CalculateSpecificity(TreeNode node)
        {
            if (_specificityCache.TryGetValue(node, out var cachedSpecificity))
            {
                if (cachedSpecificity.HasValue)
                {
                    return cachedSpecificity.Value;
                }
                else
                {
                    // This means we're currently calculating this node's specificity - recursion detected
                    return null; // Assign lowest specificity to handle recursion gracefully
                }
            }

            _specificityCache[node] = null; // Mark as being calculated to handle recursion

            switch (node)
            {
                case Operation op when op.Operator == Operator.And:
                    // First operand is weighted more heavily for disambiguation
                    var firstSpecificity = CalculateSpecificity(op.Operands[0]) ?? 0;
                    var restSpecificity = op.Operands.Skip(1).Sum(CalculateSpecificity) ?? 0;
                    _specificityCache[node] = (firstSpecificity * FIRST_OPERAND_WEIGHT) + restSpecificity + BASE_SEQUENCE_BONUS;
                    break;

                case Operation op when op.Operator == Operator.Or:
                    // Choice - take minimum specificity (least specific alternative dominates)
                    _specificityCache[node] = op.Operands.Min(CalculateSpecificity);
                    break;

                case Quantification quant:
                    var operandSpec = CalculateSpecificity(quant.Operand) ?? 0;
                    var penalty = quant.Operator switch
                    {
                        Quantifier.ZeroOrMore => QUANTIFIER_PENALTY_ZERO_OR_MORE,
                        Quantifier.OneOrMore => QUANTIFIER_PENALTY_ONE_OR_MORE,
                        Quantifier.OneOrZero => QUANTIFIER_PENALTY_OPTIONAL,
                        _ => 0
                    };
                    _specificityCache[node] = Math.Max(1, operandSpec - penalty);
                    break;

                case Parentheses paren:
                    _specificityCache[node] = CalculateSpecificity(paren.Operand);
                    break;

                case Identifier id:
                    // Identifiers reference other rules - look them up
                    if (context.Grammar.Rules.TryGetValue(id.Value, out var definition))
                    {
                        _specificityCache[node] = CalculateSpecificity(definition) + BASE_IDENTIFIER_SPECIFICITY;
                        break;
                    }

                    throw new InvalidOperationException($"Undefined rule referenced: {id.Value}");

                case SyntaxTree.Types.String str:
                    // Literal strings are most specific
                    _specificityCache[node] = BASE_LITERAL_SPECIFICITY + str.Value.Length;
                    break;

                case SyntaxTree.Types.Regex regex:
                    _specificityCache[node] = regex.Value switch
                    {
                        var r when r.Contains('*') || r.Contains('+') => BASE_REGEX_SPECIFICITY - 30,  // Very general
                        var r when r.Contains('.') => BASE_REGEX_SPECIFICITY - 20,                      // General
                        var r when r.Contains('[') => BASE_REGEX_SPECIFICITY - 10,                      // Moderate
                        var r when r.StartsWith('^') || r.EndsWith('$') => BASE_REGEX_SPECIFICITY + 10, // More specific
                        _ => BASE_REGEX_SPECIFICITY                                                     // Default
                    };
                    break;

                default:
                    return 1;
            }

            return _specificityCache[node];
        }

        private FirstSetConflictError? CheckConflicts()
        {
            foreach (var rule in context.Grammar.Rules.Keys)
            {
                var conflictFound = ConflictExists(rule);
                if (conflictFound is not null)
                {
                    return conflictFound;
                }
            }
            return null; // No conflicts
        }

        private FirstSetConflictError? ConflictExists(string rule)
        {
            if(!context.Grammar.Rules.TryGetValue(rule, out var node))
            {
                throw new InvalidOperationException($"Rule '{rule}' not found in grammar.");
            }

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
                                        return new FirstSetConflictError(rule, operation.Operands[i], operation.Operands[j]); // Conflict found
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
            return null;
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
                        firstSet.AddRange(FirstOf(operand));
                        if(!operand.IsNullable(context))
                        {
                            break;
                        }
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
