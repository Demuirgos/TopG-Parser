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
        private Dictionary<string, List<string>> _graphRules = new Dictionary<string, List<string>>();
        private Dictionary<string, bool> _nullableNodes = new Dictionary<string, bool>();
        private Dictionary<string, List<string>> _leftRecursivePaths = new Dictionary<string, List<string>>();

        private Grammar _grammar;

        public LeftRecursionAnalyzer(Grammar grammar)
        {
            _grammar = grammar;
            BuildGraph(grammar);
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
                case Operation op:
                    foreach (var operand in op.Operands)
                    {
                        references.AddRange(ExtractReferences(operand));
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
            foreach (var rule in _grammar.Rules)
            {
                IsNullable(rule.Key); // Precompute nullability for all rules
            }

            foreach (var rule in _grammar.Rules)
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


        private bool IsNullable(string ruleName)
        {
            if (_nullableNodes.ContainsKey(ruleName))
            {
                return _nullableNodes[ruleName]; // Avoid infinite recursion in case of cycles
            }

            _nullableNodes[ruleName] = false;
            if (_grammar.TryGetValue(ruleName, out TreeNode definition))
            {
                var result = _nullableNodes[ruleName] = IsNullableNode(definition);
                return result;
            }

            return false;
        }

        private bool IsNullableNode(TreeNode definition)
        {

            switch (definition)
            {
                case Operation op:
                    return op.Operands.All(IsNullableNode);
                case Quantification quant:
                    return true; // Quantifiers can be empty
                case Parentheses paren:
                    return IsNullableNode(paren.Operand);
                case Atom atom:
                    switch (atom)
                    {
                        case Identifier id:
                            return IsNullable(id.Value);
                        case SyntaxTree.Types.String str:
                            return string.IsNullOrEmpty(str.Value);
                        case Regex regex:
                            return regex.Value == "^$"; // A regex that matches only the empty string
                        default:
                            return false; // Other atoms are not nullable
                    }
                default:
                    throw new InvalidOperationException($"Unknown node type: {definition.GetType()}");
            }
        }

        public void BuildLeftDependencyGraph(string grammarName) 
        {
            if (_graphRules.TryGetValue(grammarName, out List<string> dependencies))
            {
                if(_grammar.Rules.TryGetValue(grammarName, out TreeNode definition))
                {
                    if(definition.IsTerminal())
                    {
                        return; // Terminal rules cannot be left recursive
                    }
                }

                for(int i = 0; i < dependencies.Count; i++)
                {
                    var dependencyName = dependencies[i];

                    if(_grammar.Rules.TryGetValue(dependencyName, out TreeNode dependencyDefinition))
                    {
                        if(!dependencyDefinition.IsTerminal())
                        {
                            if(_leftRecursivePaths.ContainsKey(dependencyName))
                            {
                                _leftRecursivePaths[dependencyName].Add(grammarName);
                            } else
                            {
                                _leftRecursivePaths[dependencyName] = new List<string> { grammarName };
                            }
                        } else
                        {
                            break; // Terminal dependencies cannot lead to left recursion
                        }
                    }

                    
                    if(!_nullableNodes[dependencyName])
                    {
                        break; 
                    } else
                    {
                        continue;
                    }
                }
            }
        }
    }
}