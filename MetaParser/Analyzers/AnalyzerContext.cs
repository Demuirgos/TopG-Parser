using MetaParser.SyntaxTree.Types;
using System;
using System.Collections.Generic;
using System.Text;

namespace MetaParser.Analyzers
{
    public class AnalyzerContext(Grammar grammar)
    {
        public Grammar Grammar = grammar;
        
        public Dictionary<string, List<string>> GraphRules = new Dictionary<string, List<string>>();
        public Dictionary<string, List<string>> LeftRecursivePaths = new Dictionary<string, List<string>>();

    }
}
