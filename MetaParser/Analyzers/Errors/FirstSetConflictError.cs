using MetaParser.SyntaxTree.Types;
using System.Security.Cryptography.X509Certificates;

namespace MetaParser.Analyzers.Errors
{
    public class FirstSetConflictError(string ruleName) : SyntaxAnalyzerError($"First-Set conflict found in rule {ruleName}")
    {
        public string RuleName { get; } = ruleName;
    }
}