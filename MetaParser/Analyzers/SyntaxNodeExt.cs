using MetaParser.Analyzers.Errors;
using MetaParser.SyntaxTree.Types;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MetaParser.Analyzers
{
    public static class SyntaxNodeExt
    {
        public static bool IsTerminal(this TreeNode node, AnalyzerContext context)
        {
            switch (node)
            {
                case Atom atom:
                    return !(atom is Identifier);
                case Operation op:
                    return op.Operands.All(op => IsTerminal(op, context));
                case Quantification quant:
                    return IsTerminal(quant.Operand, context);
                case Parentheses paren:
                    return IsTerminal(paren.Operand, context);
                default:
                    throw new InvalidOperationException($"Unknown node type: {node.GetType()}");
            }
        }

        public static bool IsNullable(this TreeNode node, AnalyzerContext context)
        {
            var cache = new Dictionary<TreeNode, bool>();

            bool InnerLoop(TreeNode node)
            {
                if(cache.TryGetValue(node, out var cachedResult))
                {
                    return cachedResult;
                }

                var result = false;
                cache[node] = result;

                switch (node)
                {
                    case Atom atom:
                        switch (atom)
                        {
                            case Identifier id:
                                // Nullability of a reference depends on the rule it points to,
                                // not on the identifier atom itself — recursing on `id` here
                                // would just re-hit the cache entry seeded for this same atom
                                // a few lines up and always report `false`.
                                result = context.Grammar.Rules.TryGetValue(id.Value, out var referenced)
                                    && InnerLoop(referenced);
                                break;
                            case SyntaxTree.Types.String str:
                                result = string.IsNullOrEmpty(str.Value);
                                break;
                            case SyntaxTree.Types.Regex regex:
                                result = regex.Value == "^$"; // A regex that matches only the empty string
                                break;
                            default:
                                result = false; // Other atoms are not nullable
                                break;
                        }
                        break;
                    case Operation op:
                        result =  op.Operator switch
                        {
                            Operator.And => op.Operands.All(op => InnerLoop(op)),
                            Operator.Or => op.Operands.Any(op => InnerLoop(op)),
                            _ => throw new InvalidOperationException($"Unknown operator: {op.Operator}")
                        };
                        break;
                    case Quantification quant:
                        result = quant.Operator switch
                        {
                            Quantifier.ZeroOrMore => true,
                            Quantifier.OneOrMore => InnerLoop(quant.Operand),
                            Quantifier.OneOrZero => true,
                            _ => throw new InvalidOperationException($"Unknown quantifier: {quant.Operator}")
                        };
                        break;
                    case Parentheses paren:
                        result = InnerLoop(paren.Operand);
                        break;
                    default:
                        break;
                }

                cache[node] = result;
                return result;
            };

            return InnerLoop(node);
        }
    }
}