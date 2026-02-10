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
    Program -> <Empty> | <Function>+
    Function -> 'function' & <Identifier> & '(' & (<Args> |  <Empty>) & ')' & <Block>
    Args -> <Arg>+
    Arg -> (<Identifier> & ',') | <Identifier>
    Identifier -> /[a-zA-Z]+/
    Block -> '{' & <Statement>* & '}'
    Statement -> (<IfStatement> | <ForStatement> | <VarDecl> | <VarAss> | <RetStatement>) & ';'
    IfStatement -> 'if' & <Expression> & <Block> & 'else' & <Block>
    ForStatement -> 'for' & <VarDecl> & ';' & <Expression> & ';' & <VarAss> & <Block>
    VarDecl -> 'variable' & <Identifier>
    VarAss -> <Identifier> & ':=' & <Expression>
    RetStatement -> 'return' & <Expression>
    ExpressionLeft-> <Number> | <Identifier> | <Bool> | <UnaryOperation> | <FunCall>
    Expression -> <Expression> | <ExpressionLeft> | <BinaryOperation>
    Number -> /[0-9]+/
    String -> '\'' & /[^']*/ & '\''
    Bool -> 'true' | 'false'
    BinaryOperation -> <ExpressionLeft> & <Operation> & <Expression>
    UnaryOperation -> <Operation> & <Expression>
    FunCall -> <Identifier> & '(' & <Empty> | <Params> & ')'
    Params -> <Param>+
    Param -> (<Expression> & ',') | <Expression>
    Operation -> '+' | '-' | '*' | '/' | '==' | '!=' | '<' | '>' | '<=' | '>='";

var result = Parser.ParseGrammer(fullGrammar, out var def);
Console.WriteLine(def);

var analyzer = new AnalyzerDispatcher(def);
var errors = await analyzer.Analyze();

Console.WriteLine(errors?.Message);

Console.Read();