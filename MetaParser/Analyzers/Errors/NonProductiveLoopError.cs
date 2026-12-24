using MetaParser.SyntaxTree.Types;

namespace MetaParser.Analyzers.Errors
{
    // Warning, not Error: unlike left recursion, a naive recursive-descent parser can defend
    // itself against this at runtime (stop the loop if an iteration consumed no input), so this
    // doesn't have to block codegen the way an unresolvable infinite recursion does. It's flagged
    // because a quantified operand that can match the empty string almost certainly isn't what
    // the grammar author intended (the loop can never do more than one productive iteration).
    public class NonProductiveLoopError(string ruleName, TreeNode operand)
        : SyntaxAnalyzerError(
            $"Rule '{ruleName}' quantifies an operand that can match the empty string ({operand}); " +
            "a generated parser can only safely run this loop once before giving up, since further " +
            "iterations would never consume input",
            AnalyzerSeverity.Warning)
    {
        public string RuleName { get; } = ruleName;
        public TreeNode Operand { get; } = operand;
    }
}
