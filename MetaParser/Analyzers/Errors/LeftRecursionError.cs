namespace MetaParser.Analyzers.Errors
{
    internal class LeftRecursionError(string ruleName, List<string> path) : SyntaxAnalyzerError($"Left recursion found: {ruleName}, Path: {string.Join(" -> ", path)}")
    {
        public string RuleName { get; set; } = ruleName;
        public List<string> Path { get; set; } = path;
    }
}