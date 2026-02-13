using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MetaParser.SyntaxTree.Types;
using String = MetaParser.SyntaxTree.Types.String;

namespace MetaParser.SyntaxTree.Parser
{
    public static class Parser
    {
        public static bool ParseIdentifier(string code, ref int index, out Identifier identifier)
        {
            // '<' name '>'
            int start = index;
            if (index == code.Length || code[index] != '<')
            {
                identifier = null;
                index = start;
                return false;
            }
            index++;
            while (index < code.Length && code[index] != '>')
            {
                index++;
            }
            if (index == code.Length)
            {
                identifier = null;
                index = start;
                return false;
            }
            index++;
            identifier = new Identifier(code.Substring(start + 1, index - start - 2));
            return true;
        }

        public static bool ParseString(string code, ref int index, out String str)
        {
            if (code[index] != '\'')
            {
                str = null;
                return false;
            }
            int start = index + 1;
            index++;
            while (index < code.Length && code[index] != '\'')
            {
                index++;
            }
            if (index == code.Length)
            {
                str = null;
                index = start;
                return false;
            }
            str = new String(code.Substring(start, index - start));
            index++;
            return true;
        }

        public static bool ParseRegex(string code, ref int index, out Regex regex)
        {
            if (code[index] != '/')
            {
                regex = null;
                return false;
            }
            int start = index + 1;
            index++;
            while (index < code.Length && code[index] != '/')
            {
                index++;
            }
            if (index == code.Length)
            {
                regex = null;
                index = start;
                return false;
            }
            regex = new Regex(code.Substring(start, index - start));
            index++;
            return true;
        }

        public static bool ParseAtom(string code, ref int index, out Atom atom)
        {
            if (ParseString(code, ref index, out String str))
            {
                atom = str;
                return true;
            }
            if (ParseRegex(code, ref index, out Regex regex))
            {
                atom = regex;
                return true;
            }
            if (ParseIdentifier(code, ref index, out Identifier identifier))
            {
                atom = identifier;
                return true;
            }
            atom = null;
            return false;
        }

        public static bool ParseOperation(string code, ref int index, out Operation operation)
        {
            int start = index;
            List<TreeNode> operands = new List<TreeNode>();
            Operator? @operator = null;

            bool parseOperation = false;
            while(ParseExpression(code, ref index, out TreeNode operand, true))// , excludeOperation: !parseOperation))
            {
                operands.Add(operand);
                if (index == code.Length)
                {
                    break;
                }

                if(!ParseOperator(code, ref index, out Operator? op) || (@operator is not null && op != @operator))
                {
                    break;
                } else
                {
                    @operator = op;
                }
                parseOperation = true;
            }

            if (operands.Count < 2)
            {
                index = start;
                operation = null;
                return false;
            }

            operation = new Operation(operands.ToArray(), @operator.Value);
            return true;

        }

        public static bool ParseOperator(string code, ref int index, out Operator? op)
        {
            char[] ops = { '&', '|'};
            if (index == code.Length || !ops.Contains(code[index]))
            {
                op = null;
                return false;
            }


            op = code[index] switch
            {
                '&' => Operator.And,
                '|' => Operator.Or,
                _ => throw new InvalidOperationException("Invalid operator")
            };

            index++;
            return true;
        }

        public static bool ParseParentheses(string code, ref int index, out Parentheses parentheses)
        {
            int start = index;
            if (code[index] != '(')
            {
                parentheses = null;
                return false;
            }
            index++;
            if (!ParseExpression(code, ref index, out TreeNode operand))
            {
                parentheses = null;
                index = start;
                return false;
            }
            if (code[index] != ')')
            {
                parentheses = null;
                index = start;
                return false;
            }
            index++;
            parentheses = new Parentheses(operand);
            return true;
        }

        public static bool ParseQuantifier(string code, ref int index, out Quantifier? quantifier)
        {
            char[] quants = { '*', '+', '?' };
            if (index == code.Length || !quants.Contains(code[index]))
            {
                quantifier = null;
                return false;
            }

            quantifier = code[index] switch
            {
                '*' => Quantifier.ZeroOrMore,
                '+' => Quantifier.OneOrMore,
                '?' => Quantifier.OneOrZero,
                _ => throw new InvalidOperationException("Invalid quantifier")
            };

            index++;
            return true;
        }

        public static bool ParseQuantification(string code, ref int index, out Quantification quantification)
        {
            int start = index;
            if(ParseExpression(code, ref index, out TreeNode operand, excludeQuantifier: true, excludeOperation: true))
            {
                if(ParseQuantifier(code, ref index, out Quantifier? quantifier))
                {
                    quantification = new Quantification(operand, quantifier.Value);
                    return true;
                }
            }
            quantification = null;
            index = start;
            return false;
        }

        private static bool ParseExpression(string code, ref int index, out TreeNode operand, bool excludeOperation = false, bool excludeQuantifier = false)
        {
            if (!excludeOperation && ParseOperation(code, ref index, out Operation operation))
            {
                operand = operation;
                return true;
            }

            if (!excludeQuantifier && ParseQuantification(code, ref index, out Quantification quantification))
            {
                operand = quantification;
                return true;
            }

            if (ParseParentheses(code, ref index, out Parentheses parentheses))
            {
                operand = parentheses;
                return true;
            }
            
            if (ParseAtom(code, ref index, out Atom atom))
            {
                operand = atom;
                return true;
            }
            operand = null;
            return false;
        }

        public static bool ParseName(string code, ref int index, out string name)
        {
            int start = index;
            while (index < code.Length && char.IsLetter(code[index]))
            {
                index++;
            }
            if (index == start)
            {
                name = null;
                return false;
            }
            name = code.Substring(start, index - start);
            return true;
        }

        public static bool ParseDefinition(string code, ref int index, out Definition definition)
        {
            int start = index;
            if (!ParseName(code, ref index, out string identifier))
            {
                definition = null;
                index = start;
                return false;
            }
            // parse '->'
            if (index == code.Length || (code[index] != '-' || code[index + 1] != '>'))
            {
                definition = null;
                index = start;
                return false;
            }
            index +=2;

            if (!ParseExpression(code, ref index, out TreeNode value))
            {
                definition = null;
                index = start;
                return false;
            }
            definition = new Definition(identifier, value);
            return true;
        }

        public static bool ParseGrammer(string code, out Grammar grammar)
        {
            Dictionary<string, TreeNode> rules = new();
            List<string> lines = code.Split('\n')
                .Select(line => line.Replace(" ", string.Empty)
                                    .Replace("\r", string.Empty)
                                    .Replace("\n", string.Empty))
                .Where(line => line.Length > 0)
                .ToList();
            foreach (var line in lines)
            {
                int index = 0;
                if(ParseDefinition(line, ref index, out Definition definition))
                {
                    rules.Add(definition.Name, definition.Value);
                } else
                {
                    grammar = null;
                    return false;
                }
            }

            grammar = new Grammar(rules);
            return true;
        }
    }
}
