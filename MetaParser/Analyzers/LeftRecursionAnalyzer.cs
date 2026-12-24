using System;
using System.Collections.Generic;
using System.Linq;
using MetaParser.Analyzers.Errors;
using MetaParser.SyntaxTree.Types;

namespace MetaParser.Analyzers
{
    [AnalyzerOrder(3)]
    public class LeftRecursionAnalyzer : ISyntaxAnalyzer
    {

        private readonly AnalyzerContext _context;

        private Dictionary<string, List<string>> _graphRules = new Dictionary<string, List<string>>();
        private Dictionary<string, List<string>> _leftRecursivePaths = new Dictionary<string, List<string>>();

        public LeftRecursionAnalyzer(AnalyzerContext ctx)
        {
            _context = ctx;
            BuildGraph(_context.Grammar);
        }

        private void BuildGraph(Grammar grammar)
        {
            foreach (var rule in grammar.Rules)
            {
                _graphRules[rule.Key] = ExtractReferences(rule.Value);
            }
        }

        private List<string> ExtractReferences(TreeNode node)
        {
            var references = new List<string>();

            switch (node)
            {
                case Operation op when op.Operator == Operator.Or :
                    foreach (var operand in op.Operands)
                    {
                        references.AddRange(ExtractReferences(operand));
                    }
                    break;

                case Operation op when op.Operator == Operator.And :
                    foreach (var operand in op.Operands)
                    {
                        references.AddRange(ExtractReferences(operand)); // Only the first operand can lead to left recursion
                        if (!operand.IsNullable(_context))
                        {
                            break; // If the operand is not nullable, we can stop checking further operands
                        }
                    }
                    break;
                case Quantification quant:
                    references.AddRange(ExtractReferences(quant.Operand));
                    break;
                case Parentheses paren:
                    references.AddRange(ExtractReferences(paren.Operand));
                    break;
                case Atom atom:
                    if (atom is Identifier id)
                    {
                        references.Add(id.Value);
                    }
                    break;
                default:
                    throw new InvalidOperationException($"Unknown node type: {node.GetType()}");
            }

            return references;
        }

        public async Task<SyntaxAnalyzerError?> Analyze()
        {
            foreach (var rule in _context.Grammar.Rules)
            {
                BuildLeftDependencyGraph(rule.Key);
            }

            if (_leftRecursivePaths.Count > 0)
            {
                return FindCycles();
            }

            return null;
        }

        private SyntaxAnalyzerError? FindCycles()
        {
            Dictionary<string, bool?> visited = new Dictionary<string, bool?>();
            foreach (var rule in _leftRecursivePaths.Keys)
            {
                if (!visited.ContainsKey(rule))
                {
                    var cycleFoundError = HasCycle(new List<string>(), rule, visited);
                    if (cycleFoundError is not null)
                    {
                        return cycleFoundError;
                    }
                }
            }
            return null;
        }

        private SyntaxAnalyzerError? HasCycle(List<string> path, string rule, Dictionary<string, bool?> visited)
        {
            if(visited.TryGetValue(rule, out var isVisited))
            {
                if(isVisited == true)
                {
                    return new LeftRecursionError(rule, [..path, rule]); // Cycle detected
                } else
                {
                    return null; // Already analyzed this rule and it's not part of a cycle
                }
            }
            visited[rule] = true;

            if (_leftRecursivePaths.TryGetValue(rule, out var dependencies))
            {
                path.Add(rule);
                foreach (var dependency in dependencies)
                {
                    var cycleFoundError = HasCycle(path, dependency, visited);
                    if (cycleFoundError is not null)
                    {
                        return cycleFoundError;
                    }
                }
                path.RemoveAt(path.Count - 1);
            }

            visited[rule] = false; // Mark this rule as fully analyzed and not part of a cycle
            return null;
        }


        public void BuildLeftDependencyGraph(string grammarName)
        {
            if (_graphRules.TryGetValue(grammarName, out List<string>? dependencies))
            {
                if(_context.Grammar.Rules.TryGetValue(grammarName, out TreeNode? definition))
                {
                    if(definition.IsTerminal(_context))
                    {
                        return; // Terminal rules cannot be left recursive
                    }
                }

                // `dependencies` is already the fully-resolved set of rule names reachable in
                // leftmost position from `grammarName` (ExtractReferences already applied the
                // nullability-gating for '&'-sequences, and includes every alternative of a
                // top-level '|' unconditionally, since each alternative is an independent
                // leftmost start). Every entry here is therefore a genuine leftmost dependency —
                // there is no further nullability check to apply, and bailing out partway
                // through the list (as a previous version of this loop did) silently drops real
                // dependencies, such as an '|' alternative that comes after one that happens to
                // be non-nullable.
                foreach (var dependencyName in dependencies)
                {
                    if(_context.Grammar.Rules.TryGetValue(dependencyName, out TreeNode? dependencyDefinition)
                        && !dependencyDefinition.IsTerminal(_context))
                    {
                        if(_leftRecursivePaths.ContainsKey(dependencyName))
                        {
                            _leftRecursivePaths[dependencyName].Add(grammarName);
                        } else
                        {
                            _leftRecursivePaths[dependencyName] = new List<string> { grammarName };
                        }
                    }
                }
            }
        }
    }
}