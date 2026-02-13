using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata.Ecma335;
using MetaParser.Analyzers.Errors;
using MetaParser.SyntaxTree.Types;

namespace MetaParser.Analyzers
{
    public class AnalyzerDispatcher : ISyntaxAnalyzer
    {
        private readonly Dictionary<int, List<ISyntaxAnalyzer>> analyzers;

        public AnalyzerDispatcher(Grammar grammar)
        {
            analyzers = typeof(ISyntaxAnalyzer).Assembly.GetTypes()
                .Where(t => typeof(ISyntaxAnalyzer).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
                .Where(t => t != typeof(AnalyzerDispatcher))
                .Where(t => t.GetConstructor(new[] { typeof(AnalyzerContext) }) != null)
                .Select(t => (t.GetCustomAttribute<AnalyzerOrderAttribute>()?.Value ?? 0, (ISyntaxAnalyzer)Activator.CreateInstance(t, new AnalyzerContext(grammar))!))
                .GroupBy(pair => pair.Item1)
                .OrderBy(group => group.Key)
                .SkipWhile(group => group.Key < 0)
                .ToDictionary(group => group.Key, group => group.Select(pair => pair.Item2).ToList());
        }

        public async Task<SyntaxAnalyzerError?> Analyze()
        {
            foreach (var analyzer in analyzers.Values)
            {
                var syntaxAnalyzerErrors = await Task.WhenAll(analyzer.Select(a => a.Analyze()));
                if (syntaxAnalyzerErrors.Any(error => error is not null))
                {
                    return new CompoundError(syntaxAnalyzerErrors.Where(error => error is not null).ToArray());
                }
                
            }
            return null;
        
        }
    }
}