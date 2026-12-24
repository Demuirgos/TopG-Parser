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
            var collected = new List<SyntaxAnalyzerError>();

            foreach (var analyzer in analyzers.Values)
            {
                var syntaxAnalyzerErrors = await Task.WhenAll(analyzer.Select(a => a.Analyze()));
                var found = syntaxAnalyzerErrors.Where(error => error is not null).Cast<SyntaxAnalyzerError>().ToArray();
                collected.AddRange(found);

                if (found.Any(error => error.Severity == AnalyzerSeverity.Error))
                {
                    // Stop here: later analyzers assume a grammar this broken is already ruled out
                    // (e.g. FirstSetAnalyzer indexes Grammar.Rules by name and would throw on an
                    // undefined reference instead of reporting it cleanly).
                    break;
                }
            }

            return collected.Count == 0 ? null : new CompoundError(collected.ToArray());
        }
    }
}