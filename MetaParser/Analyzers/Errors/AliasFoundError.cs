namespace MetaParser.Analyzers.Errors
{
    internal class AliasFoundError(string aliasName) : SyntaxAnalyzerError($"Alias found: {aliasName}")
    {
        public string AliasName { get; set; } = aliasName;
    }
}