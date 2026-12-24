using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MetaParser.SyntaxTree.Types
{
    /*
     
    Program -> Empty | <Function>+
    Empty -> ""
    Function -> 'function' & <Identifier> & '(' & (<Args> |  Empty) & ')' & <Block>
    Args -> <Arg>+
    Arg -> (<Identifier> & ',') | <Identifier>
    Identifier -> [a-zA-Z]+
    Block -> '{' & <Statement>* & '}'
    Statement -> (<IfStatement> | <ForStatement> | <VarDecl> | <VarAss> | <RetStatement>) & ';'
    IfStatement -> 'if' & <Expression> & <Block> 'else' & <Block>
    ForStatement -> 'for' & <VarDecl> & ';' & <Expression> & ';' & <VarAss> & <Block>
    VarDecl -> 'variable' & <Identifier>
    VarAss -> <Identifier> & ':=' & <Expression>
    RetStatement -> 'return' & <Expression>
    ExpressionLeft-> <Number> | <Identifier> | <Bool> | <UnaryOperation> | <FunCall>
    Expression -> <ExpressionLeft> | <BinaryOperation>
    Number -> /[0-9]+/
    Bool -> 'true' | 'false'
    BinaryOperation -> <ExpressionLeft> & <Operation> & <Expression>
    UnaryOperation -> <Operation> & <Expression>
    FunCall -> <Identifier> & '(' & Empty | <Params> & ')'
    Params -> <Param>+
    Param -> (<Expression> & ',') | <Expression>
     
    */
    public record TreeNode;
    public record Grammar(Dictionary<string, TreeNode> Rules)
    {
        public Grammar() : this(new Dictionary<string, TreeNode>()) { }

        public bool TryAdd(Definition definition)
        {
            if (Rules.ContainsKey(definition.Name))
                return false;
            Rules.Add(definition.Name, definition.Value);
            return true;
        }

        public bool TryGetValue(string key, [MaybeNullWhen(false)] out TreeNode value)
        {
            return Rules.TryGetValue(key, out value);
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            foreach (var rule in Rules)
            {
                sb.AppendLine(rule.ToString());
            }
            return sb.ToString();
        }
    }
    public record ExpressionNode : TreeNode;
    public record Atom(string Value) : ExpressionNode
    {
        public override string ToString()
        {
            return Value;
        }
    }
    public record Identifier(string Value) : Atom(Value);
    public record String(string Value) : Atom(Value);
    public record Regex(string Value) : Atom(Value);
    public record Operation(TreeNode[] Operands, Operator Operator) : ExpressionNode
    {
        public override string ToString()
        {
            string opStr = Operator switch
            {
                Operator.Or => "|",
                Operator.And => "&",
                _ => throw new InvalidOperationException($"Unknown operator {Operator}")
            };

            return string.Join($" {opStr} ", Operands.Select(o => o.ToString()));
        }
    }
    public record Quantification(TreeNode Operand, Quantifier Operator) : ExpressionNode 
    {
        public override string ToString()
        {
            string quantStr = Operator switch
            {
                Quantifier.OneOrZero => "?",
                Quantifier.OneOrMore => "+",
                Quantifier.ZeroOrMore => "*",
                _ => throw new InvalidOperationException($"Unknown quantifier {Operator}")
            };
            return $"{Operand}{quantStr}";
        }
    }
    public record Parentheses(TreeNode Operand) : ExpressionNode 
    {
        public override string ToString()
        {
            return $"({Operand})";
        }
    }
    public record Definition(string Name, TreeNode Value) : TreeNode 
    {
        public override string ToString()
        {
            return $"{Name} -> {Value}";
        }
    }

    public enum Operator
    {
        Or, And
    }
    public enum Quantifier
    {
        OneOrZero, OneOrMore, ZeroOrMore
    }
}
