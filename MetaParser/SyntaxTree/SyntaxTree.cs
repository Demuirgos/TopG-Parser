using System;
using System.Collections.Generic;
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
    Expression' -> <Number> | <Identifier> | <Bool> | <UnaryOperation> | <FunCall>
    Expression -> <Expression'> | <BinaryOperation>
    Number -> /[0-9]+/
    Bool -> 'true' | 'false'
    BinaryOperation -> <Expression'> & <Operation> & <Expression>
    UnaryOperation -> <Operation> & <Expression>
    FunCall -> <Identifier> & '(' & Empty | <Params> & ')'
    Params -> <Param>+
    Param -> (<Expression> & ',') | <Expression>
     
    */
    public record TreeNode;
    public record Grammar(TreeNode[] Rules) : TreeNode
    {
        public override string ToString()
        {
            return string.Join("\n", Rules.Select(r => r.ToString()));
        }
    }
    public record ExpressionNode : TreeNode;
    public record Atom(string Value) : ExpressionNode;
    public record Identifier(string Value) : Atom(Value);
    public record Regex(string Value) : Atom(Value);
    public record String(string Value) : Atom(Value);
    public record Operation(TreeNode[] Operands, Operator Operator) : ExpressionNode
    {
        public override string ToString()
        {
            return string.Join($" {Operator} ", Operands.Select(o => o.ToString()));
        }
    }
    public record Quantification(TreeNode Operands, Quantifier Operator) : ExpressionNode;
    public record Parentheses(TreeNode Operand) : ExpressionNode;
    public record Definition(string Name, TreeNode Value) : TreeNode;


    public record Operator(char Value);
    public record Quantifier(char Value);
}
