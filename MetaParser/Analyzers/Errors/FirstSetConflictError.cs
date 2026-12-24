using MetaParser.SyntaxTree.Types;
using System.Security.Cryptography.X509Certificates;

namespace MetaParser.Analyzers.Errors
{
    public class FirstSetConflictError(string ruleName, TreeNode left, TreeNode right) 
        : SyntaxAnalyzerError($"First-Set conflict found in rule {ruleName}, between {left} and {right}")
    {
        public string RuleName { get; } = ruleName;
        public TreeNode Left { get; } = left;
        public TreeNode Right { get; } = right;
    }
}