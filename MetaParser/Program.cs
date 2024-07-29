using MetaParser.SyntaxTree.Parser;
using MetaParser.SyntaxTree.Types;

var definition = @"
    Program -> <Empty> | <Function>+
    Function -> ""function"" & <Identifier> & ""("" & (<Args> |  <Empty>) & "")"" & <Block>
";
var result = Parser.ParseGrammer(definition, out var def);
Console.WriteLine(def);
Console.ReadKey();