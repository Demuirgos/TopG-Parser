using MetaParser.SyntaxTree.Parser;
using MetaParser.SyntaxTree.Types;
using MetaParser.Analyzers;

var definition = @"
    Empty -> ''
    Identifier -> /[a-zA-Z]+/
    Program -> <<Empty>> | <Function>+
    Function -> 'function' & <Identifier> & <Body> & <Program>
    
";

var fullGrammar = @"
    Empty -> ''
    Program -> <Function>+
    Function -> 'function' & <Identifier> & '(' & (<Args> |  <Empty>) & ')' & <Block>
    Args -> <Arg>+
    Arg -> <Identifier> & ','?
    Identifier -> /[a-zA-Z]+/
    Block -> '{' & <Statement>* & '}'
    Statement -> (<IfStatement> | <ForStatement> | <VarDecl> | <VarAss> | <RetStatement>) & ';'
    IfStatement -> 'if' & <Expression> & <Block> & 'else' & <Block>
    ForStatement -> 'for' & <VarDecl> & ';' & <Expression> & ';' & <VarAss> & <Block>
    VarDecl -> 'variable' & <Identifier>
    VarAss -> <Identifier> & ':=' & <Expression>
    RetStatement -> 'return' & <Expression>
    ParenthesisExpression -> '(' & <Expression> & ')'
    Expression -> <PrimaryExpression> & <BinaryTail>*
    IdentifierOrCall -> <Identifier> & ('(' & (<Empty> | <Params>) & ')')?
    PrimaryExpression -> <Number> | <IdentifierOrCall> | <Bool> | <UnaryOperation> | <ParenthesisExpression> 
    BinaryTail -> <Operation> & <PrimaryExpression>
    UnaryOperation -> <Operation> & <Expression>
    Number -> /[0-9]+/
    String -> '\'' & /[^']*/ & '\''
    Bool -> 'true' | 'false'
    FunCall -> <Identifier> 
    Params -> <Param>+
    Param -> <Expression> & ','?
    Operation -> '%' | '+' | '-' | '*' | '/' | '==' | '!=' | '<' | '>' | '<=' | '>='";

var result = Parser.ParseGrammer(fullGrammar, out var def);
Console.WriteLine(def);

var analyzer = new AnalyzerDispatcher(def);
var errors = await analyzer.Analyze();

Console.WriteLine(errors?.Message);

Console.Read();