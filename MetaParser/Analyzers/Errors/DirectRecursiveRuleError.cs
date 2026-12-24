using System;
using System.Collections.Generic;
using System.Text;

namespace MetaParser.Analyzers.Errors
{
    internal class DirectRecursiveRuleError(string ruleName)
        : SyntaxAnalyzerError($"Direct recursion detected in rule {ruleName}")
    {
        public string RuleName { get; } = ruleName;
    }
}
