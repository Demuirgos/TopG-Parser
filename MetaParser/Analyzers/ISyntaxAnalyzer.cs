
using System;
using System.Collections.Generic;
using System.Linq;
using MetaParser.Analyzers.Errors;
using MetaParser.SyntaxTree.Types;

namespace MetaParser.Analyzers
{
    public interface ISyntaxAnalyzer
    {
        public Task<SyntaxAnalyzerError?> Analyze();
    }
}