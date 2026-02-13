using System;
using System.Collections;
using System.Collections.Generic;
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
        public bool TryGetValue(string key, [MaybeNullWhen(false)] out TreeNode value)
        {
            return Rules.TryGetValue(key, out value);
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            foreach (var rule in Rules)
            {
                sb.AppendLine($"{rule.Key} -> {rule.Value}");
            }
            return sb.ToString();
        }
    }
    public record ExpressionNode : TreeNode;
    public record Atom : ExpressionNode;
    public record Identifier(string Value) : Atom;
    public record String(string Value) : Atom;
    public record Regex(string Value) : Atom;
    public record Operation(TreeNode[] Operands, Operator Operator) : ExpressionNode
    {
        public override string ToString()
        {
            return string.Join($" {Operator} ", Operands.Select(o => o.ToString()));
        }
    }
    public record Quantification(TreeNode Operand, Quantifier Operator) : ExpressionNode;
    public record Parentheses(TreeNode Operand) : ExpressionNode;
    public record Definition(string Name, TreeNode Value) : TreeNode;


    public enum Operator
    {
        Or, And
    }
    public enum Quantifier
    {
        OneOrZero, OneOrMore, ZeroOrMore
    }
}
