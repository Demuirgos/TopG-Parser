namespace MetaParser.Analyzers.Errors
{
    public class RecursiveGrammarError(string[] path, string rule)
        : SyntaxAnalyzerError($"Recursion detected: {string.Join(" -> ", path)} -> {rule}")
    {
        public string Rule { get; set; } = rule;
        public string[] Path { get; set; } = path;
        
    }
}