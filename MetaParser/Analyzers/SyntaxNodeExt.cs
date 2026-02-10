using System;
using System.Collections.Generic;
using System.Linq;
using MetaParser.Analyzers.Errors;
using MetaParser.SyntaxTree.Types;

namespace MetaParser.Analyzers
{
    public static class SyntaxNodeExt
    {
        public static bool IsTerminal(this TreeNode node)
        {
            switch (node)
            {
                case Atom atom:
                    return !(atom is Identifier);
                case Operation op:
                    return op.Operands.All(IsTerminal);
                case Quantification quant:
                    return IsTerminal(quant.Operand);
                case Parentheses paren:
                    return IsTerminal(paren.Operand);
                default:
                    throw new InvalidOperationException($"Unknown node type: {node.GetType()}");
            }
        }
    }
}