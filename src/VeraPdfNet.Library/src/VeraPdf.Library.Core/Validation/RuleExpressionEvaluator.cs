using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.RegularExpressions;
using VeraPdf.Model.BaseLayer;

namespace VeraPdf.Library.Validation;

public interface IModelPropertyProvider
{
    object? GetModelProperty(string name);
}

internal static class RuleExpressionEvaluator
{
    private const int DefaultOperationBudget = 100_000;

    public static bool Evaluate(string expression, IModelObject model, IReadOnlyDictionary<string, object?>? variables = null)
        => Evaluate(expression, model, variables, DefaultOperationBudget);

    internal static bool Evaluate(
        string expression,
        IModelObject model,
        IReadOnlyDictionary<string, object?>? variables,
        int operationBudget)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        ArgumentNullException.ThrowIfNull(model);
        var parser = new Parser(expression, model, variables, operationBudget);
        var result = parser.ParseConditional();
        if (parser.Position < parser.Length)
            throw new NotSupportedException($"Unsupported expression syntax at '{parser.Remaining}'.");
        return result switch
        {
            null => false,
            bool value => value,
            double value => value != 0,
            long value => value != 0,
            string value => value.Length != 0,
            _ => throw new NotSupportedException($"Expression returned unsupported type '{result.GetType().Name}'.")
        };
    }

    private sealed class Parser
    {
        private readonly string text;
        private readonly IModelObject model;
        private readonly Dictionary<string, object?> variables;
        private readonly int operationBudget;
        private int position;
        private int operations;

        public Parser(
            string text,
            IModelObject model,
            IReadOnlyDictionary<string, object?>? variables,
            int operationBudget = DefaultOperationBudget)
        {
            this.text = text;
            this.model = model;
            this.operationBudget = operationBudget;
            this.variables = variables is null
                ? new Dictionary<string, object?>(StringComparer.Ordinal)
                : new Dictionary<string, object?>(variables, StringComparer.Ordinal);
        }

        public int Position => position;
        public int Length => text.Length;
        public string Remaining => text[position..];

        public object? ParseConditional()
        {
            var condition = ParseOr();
            SkipWhitespace();
            if (Match('?'))
            {
                var whenTrue = ParseConditional();
                SkipWhitespace();
                if (!Match(':'))
                    throw new NotSupportedException("Ternary expression is missing ':'.");
                var whenFalse = ParseConditional();
                return Truth(condition) ? whenTrue : whenFalse;
            }

            return condition;
        }

        private object? ParseOr()
        {
            var left = ParseAnd();
            while (MatchWord("||"))
            {
                if (Truth(left))
                {
                    ParseAnd();
                    left = true;
                }
                else
                    left = Truth(ParseAnd());
            }

            return left;
        }

        private object? ParseAnd()
        {
            var left = ParseBitwiseOr();
            while (MatchWord("&&"))
            {
                if (!Truth(left))
                {
                    ParseBitwiseOr();
                    left = false;
                }
                else
                    left = Truth(ParseBitwiseOr());
            }

            return left;
        }

        private object? ParseBitwiseOr()
        {
            var left = ParseBitwiseAnd();
            while (true)
            {
                SkipWhitespace();
                if (position >= text.Length || text[position] != '|' ||
                    position + 1 < text.Length && text[position + 1] == '|')
                    break;
                position++;
                left = BitwiseOr(left, ParseBitwiseAnd());
            }

            return left;
        }

        private object? ParseBitwiseAnd()
        {
            var left = ParseEquality();
            while (true)
            {
                SkipWhitespace();
                if (position >= text.Length || text[position] != '&' ||
                    position + 1 < text.Length && text[position + 1] == '&')
                    break;
                position++;
                left = BitwiseAnd(left, ParseEquality());
            }

            return left;
        }

        private object? ParseEquality()
        {
            var left = ParseComparison();
            while (true)
            {
                SkipWhitespace();
                if (Match("==="))
                    left = StrictEqual(left, ParseComparison());
                else if (Match("=="))
                    left = Equal(left, ParseComparison());
                else if (Match("!=="))
                    left = !StrictEqual(left, ParseComparison());
                else if (Match("!="))
                    left = !Equal(left, ParseComparison());
                else
                    break;
            }

            return left;
        }

        private object? ParseComparison()
        {
            var left = ParseAdditive();
            while (true)
            {
                SkipWhitespace();
                if (Match("<=")) left = Compare(left, ParseAdditive()) <= 0;
                else if (Match(">=")) left = Compare(left, ParseAdditive()) >= 0;
                else if (Match("<")) left = Compare(left, ParseAdditive()) < 0;
                else if (Match(">")) left = Compare(left, ParseAdditive()) > 0;
                else break;
            }

            return left;
        }

        private object? ParseAdditive()
        {
            var left = ParseMultiplicative();
            while (true)
            {
                SkipWhitespace();
                if (Match('+')) left = Add(left, ParseMultiplicative());
                else if (Match('-')) left = Subtract(left, ParseMultiplicative());
                else break;
            }

            return left;
        }

        private object? ParseMultiplicative()
        {
            var left = ParseUnary();
            while (true)
            {
                SkipWhitespace();
                if (Match('*')) left = Multiply(left, ParseUnary());
                else if (Match('/')) left = Divide(left, ParseUnary());
                else if (Match('%')) left = Modulo(left, ParseUnary());
                else break;
            }

            return left;
        }

        private object? ParseUnary()
        {
            SkipWhitespace();
            if (Match('!')) return !Truth(ParseUnary());
            if (Match('+')) return Numeric(ParseUnary());
            if (Match('-')) return -Numeric(ParseUnary());
            return ParsePrimary();
        }

        private object? ParsePrimary()
        {
            SkipWhitespace();
            if (position >= text.Length)
                throw new NotSupportedException("Expression is missing an operand.");
            Tick();
            if (Match('('))
            {
                var value = ParseConditional();
                SkipWhitespace();
                if (!Match(')')) throw new NotSupportedException("Expression is missing ')'.");
                return value;
            }

            if (Match('['))
            {
                var values = new List<object?>();
                SkipWhitespace();
                if (Match(']'))
                    return FollowProperty(new ExpressionList(values));
                while (true)
                {
                    values.Add(ParseConditional());
                    SkipWhitespace();
                    if (Match(']'))
                        break;
                    if (!Match(','))
                        throw new NotSupportedException("Array literal is missing ',' or ']'.");
                }

                return FollowProperty(new ExpressionList(values));
            }

            if (text[position] == '/')
            {
                position++;
                var start = position;
                var escaped = false;
                while (position < text.Length)
                {
                    var character = text[position++];
                    if (character == '/' && !escaped) break;
                    escaped = character == '\\' && !escaped ? true : false;
                }

                var pattern = text[start..(position - 1)];
                SkipWhitespace();
                if (Match('.') && ReadWord(out var word))
                {
                    SkipWhitespace();
                    if (!Match('(')) throw new NotSupportedException("Regex test requires ().");
                    var value = ParseConditional();
                    if (!Match(')')) throw new NotSupportedException("Regex test is missing ')'.");
                    var source = value?.ToString() ?? "";
                    if (word == "test")
                        return RegexTest(source, pattern);
                    if (word == "search")
                    {
                        var match = RegexSearch(source, pattern);
                        return match.Success ? (long) match.Index : -1L;
                    }

                    throw new NotSupportedException($"Unsupported regex method '{word}'.");
                }

                throw new NotSupportedException("Unsupported regular-expression syntax.");
            }

            if (text[position] is '"' or '\'')
            {
                var quote = text[position++];
                var value = new StringBuilder();
                while (position < text.Length)
                {
                    var character = text[position++];
                    if (character == quote) return value.ToString();
                    if (character == '\\' && position < text.Length)
                    {
                        character = text[position++];
                        value.Append(character switch {'n' => '\n', 'r' => '\r', 't' => '\t', _ => character});
                    }
                    else value.Append(character);
                }

                throw new NotSupportedException("Expression has an unterminated string.");
            }

            if (char.IsDigit(text[position]) || text[position] == '.')
            {
                var start = position;
                while (position < text.Length && (char.IsDigit(text[position]) || text[position] is '.' or '-' or '+' or 'e' or 'E'))
                    position++;
                var number = text[start..position];
                if (long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
                    return integer;
                if (double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var real))
                    return real;
                throw new NotSupportedException($"Invalid numeric literal '{number}'.");
            }

            if (ReadWord(out var identifier))
            {
                if (identifier == "true") return true;
                if (identifier == "false") return false;
                if (identifier == "null") return null;
                if (identifier == "Math") return FollowProperty(ExpressionMath.Instance);
                if (variables.TryGetValue(identifier, out var variable))
                    return FollowProperty(variable);
                return FollowProperty(GetModelProperty(identifier));
            }

            throw new NotSupportedException($"Unsupported expression token at '{Remaining}'.");
        }

        private object? FollowProperty(object? value)
        {
            while (true)
            {
                SkipWhitespace();
                if (!Match('.')) break;
                if (!ReadWord(out var name)) throw new NotSupportedException("Property name is missing.");
                SkipWhitespace();
                if (Match('('))
                {
                    value = InvokeMethod(value, name);
                    continue;
                }

                if (name == "length" && value is string textValue)
                    value = (long) textValue.Length;
                else if (name == "length" && value is ExpressionList list)
                    value = (long) list.Values.Count;
                else if (name == "length" && value is IReadOnlyList<string> strings)
                    value = (long) strings.Count;
                else if (name == "length" && value is IReadOnlySet<string> set)
                    value = (long) set.Count;
                else if (value is IModelObject modelObject)
                    value = GetProperty(modelObject, name);
                else
                    throw new NotSupportedException($"Cannot access '{name}'.");
            }

            return value;
        }

        private object? InvokeMethod(object? value, string name)
        {
            if (value is string text)
            {
                if (name == "length")
                {
                    if (!Match(')')) throw new NotSupportedException("String length call is missing ')'.");
                    return (long) text.Length;
                }

                if (name == "contains")
                {
                    var needle = ParseConditional();
                    if (!Match(')')) throw new NotSupportedException("String contains is missing ')'.");
                    return text.Contains(needle?.ToString() ?? "", StringComparison.Ordinal);
                }

                if (name == "split")
                {
                    var separator = ParseConditional();
                    if (!Match(')')) throw new NotSupportedException("String split is missing ')'.");
                    var textSeparator = separator?.ToString();
                    if (textSeparator is null)
                        throw new NotSupportedException("String split requires a separator.");
                    return new ExpressionList(text.Split(textSeparator, StringSplitOptions.None));
                }

                if (name == "indexOf")
                {
                    var needle = ParseConditional();
                    if (!Match(')')) throw new NotSupportedException("String indexOf is missing ')'.");
                    var index = text.IndexOf(needle?.ToString() ?? "", StringComparison.Ordinal);
                    return (long) index;
                }

                if (name == "search")
                {
                    var pattern = ParseConditional();
                    if (!Match(')')) throw new NotSupportedException("String search is missing ')'.");
                    if (pattern is not string patternText)
                        throw new NotSupportedException("String search requires a regex string.");
                    var match = RegexSearch(text, patternText);
                    return match.Success ? (long) match.Index : -1L;
                }
            }

            if (value is ExpressionMath)
            {
                if (name == "abs")
                {
                    var argument = ParseConditional();
                    if (!Match(')')) throw new NotSupportedException("Math.abs is missing ')'.");
                    return (double) Math.Abs(Numeric(argument));
                }
            }

            if (value is IReadOnlySet<string> set)
            {
                if (name == "length")
                {
                    if (!Match(')')) throw new NotSupportedException("Set length call is missing ')'.");
                    return (long) set.Count;
                }

                if (name == "contains")
                {
                    var needle = ParseConditional();
                    if (!Match(')')) throw new NotSupportedException("Set contains is missing ')'.");
                    return set.Contains(needle?.ToString() ?? "");
                }
            }

            if (value is IReadOnlyList<string> stringList)
            {
                if (name == "length")
                {
                    if (!Match(')')) throw new NotSupportedException("List length call is missing ')'.");
                    return (long) stringList.Count;
                }

                if (name == "contains")
                {
                    var needle = ParseConditional();
                    if (!Match(')')) throw new NotSupportedException("List contains is missing ')'.");
                    return stringList.Contains(needle?.ToString() ?? "", StringComparer.Ordinal);
                }
            }

            if (value is ExpressionList expressionList)
            {
                if (name == "length")
                {
                    if (!Match(')')) throw new NotSupportedException("Array length call is missing ')'.");
                    return (long) expressionList.Values.Count;
                }

                if (name == "contains")
                {
                    var needle = ParseConditional();
                    if (!Match(')')) throw new NotSupportedException("Array contains is missing ')'.");
                    return expressionList.Values.Any(item =>
                        item is null
                            ? needle is null
                            : needle is not null && item.ToString() == needle.ToString());
                }

                if (name == "toString")
                {
                    if (!Match(')')) throw new NotSupportedException("Array toString is missing ')'.");
                    return string.Join(",", expressionList.Values.Select(item => item?.ToString() ?? ""));
                }

                if (name == "slice")
                {
                    var startValue = ParseConditional();
                    if (!Match(')')) throw new NotSupportedException("Array slice is missing ')'.");
                    var start = (int) Numeric(startValue);
                    if (start < 0) start = Math.Max(0, expressionList.Values.Count + start);
                    if (start >= expressionList.Values.Count) return new ExpressionList([]);
                    return new ExpressionList(expressionList.Values.Skip(start).ToArray());
                }

                if (name == "filter")
                {
                    var parameter = ReadLambdaParameter();
                    var predicateText = ReadLambdaPredicate();
                    var filtered = new List<object?>();
                    foreach (var item in expressionList.Values)
                    {
                        variables[parameter] = item;
                        var predicate = new Parser(predicateText, model, variables).ParseConditional();
                        if (Truth(predicate))
                            filtered.Add(item);
                    }

                    variables.Remove(parameter);
                    return new ExpressionList(filtered.ToArray());
                }

                if (name == "findIndex")
                {
                    var parameter = ReadLambdaParameter();
                    var predicateText = ReadLambdaPredicate();
                    for (var index = 0; index < expressionList.Values.Count; index++)
                    {
                        variables[parameter] = expressionList.Values[index];
                        var predicate = new Parser(predicateText, model, variables).ParseConditional();
                        if (Truth(predicate))
                        {
                            variables.Remove(parameter);
                            return (long) index;
                        }
                    }

                    variables.Remove(parameter);
                    return -1L;
                }
            }

            throw new NotSupportedException($"Unsupported method '{name}' on expression value.");
        }

        private string ReadLambdaParameter()
        {
            if (!ReadWord(out var parameter))
                throw new NotSupportedException("Array lambda parameter is missing.");
            SkipWhitespace();
            if (position + 1 >= text.Length ||
                text[position] != '=' || text[position + 1] != '>')
                throw new NotSupportedException("Array lambda must use =>.");
            position += 2;
            return parameter;
        }

        private string ReadLambdaPredicate()
        {
            SkipWhitespace();
            var start = position;
            var depth = 0;
            var quote = '\0';
            while (position < text.Length)
            {
                var character = text[position++];
                if (quote != '\0')
                {
                    if (character == '\\' && position < text.Length)
                    {
                        position++;
                    }
                    else if (character == quote)
                    {
                        quote = '\0';
                    }

                    continue;
                }

                if (character is '"' or '\'')
                {
                    quote = character;
                    continue;
                }

                if (character == '(')
                {
                    depth++;
                }
                else if (character == ')')
                {
                    if (depth == 0)
                    {
                        position--;
                        var predicate = text[start..position];
                        position++;
                        return predicate;
                    }

                    depth--;
                }
            }

            throw new NotSupportedException("Array lambda predicate is missing ')'.");
        }

        private sealed record ExpressionList(IReadOnlyList<object?> Values);

        private sealed record ExpressionMath
        {
            public static ExpressionMath Instance { get; } = new();
        }

        private object? GetModelProperty(string name) =>
            GetProperty(model, name);

        private static object? GetProperty(IModelObject model, string name)
        {
            if (model is IModelPropertyProvider provider)
                return provider.GetModelProperty(name);
            var methods = model.GetType().GetMethods(
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic);
            var method = methods.FirstOrDefault(candidate =>
                candidate.Name.Equals("Get" + name, StringComparison.Ordinal) &&
                candidate.GetParameters().Length == 0);
            if (method is null)
                return null;
            try
            {
                return method.Invoke(model, null);
            }
            catch (System.Reflection.TargetInvocationException exception)
                when (exception.InnerException is NotSupportedException notSupported)
            {
                ExceptionDispatchInfo.Capture(notSupported).Throw();
                throw;
            }
        }

        private bool ReadWord(out string word)
        {
            SkipWhitespace();
            var start = position;
            if (position >= text.Length ||
                (!char.IsLetter(text[position]) && text[position] != '_' && text[position] != '$'))
            {
                word = "";
                return false;
            }

            position++;
            while (position < text.Length &&
                   (char.IsLetterOrDigit(text[position]) || text[position] is '_' or '$'))
                position++;
            word = text[start..position];
            return true;
        }

        private void SkipWhitespace()
        {
            while (position < text.Length && char.IsWhiteSpace(text[position]))
                position++;
        }

        private void Tick()
        {
            if (++operations > operationBudget)
                throw new NotSupportedException($"Expression exceeded the operation budget ({operationBudget}).");
        }

        private bool Match(string value)
        {
            SkipWhitespace();
            if (!text.AsSpan(position).StartsWith(value, StringComparison.Ordinal))
                return false;
            position += value.Length;
            return true;
        }

        private bool Match(char value)
        {
            SkipWhitespace();
            if (position >= text.Length || text[position] != value)
                return false;
            position++;
            return true;
        }

        private bool MatchWord(string word)
        {
            SkipWhitespace();
            if (!text.AsSpan(position).StartsWith(word, StringComparison.Ordinal))
                return false;
            position += word.Length;
            return true;
        }

        private static bool RegexTest(string source, string pattern)
        {
            try
            {
                return Regex.IsMatch(
                    source,
                    pattern,
                    RegexOptions.CultureInvariant,
                    TimeSpan.FromMilliseconds(100));
            }
            catch (RegexMatchTimeoutException)
            {
                throw new NotSupportedException("Expression regex evaluation exceeded its timeout.");
            }
            catch (ArgumentException exception)
            {
                throw new NotSupportedException($"Invalid regular expression: {exception.Message}");
            }
        }

        private static Match RegexSearch(string source, string pattern)
        {
            try
            {
                return Regex.Match(
                    source,
                    pattern,
                    RegexOptions.CultureInvariant,
                    TimeSpan.FromMilliseconds(100));
            }
            catch (RegexMatchTimeoutException)
            {
                throw new NotSupportedException("Expression regex evaluation exceeded its timeout.");
            }
            catch (ArgumentException exception)
            {
                throw new NotSupportedException($"Invalid regular expression: {exception.Message}");
            }
        }

        private static bool Truth(object? value) => value switch
        {
            null => false,
            bool boolean => boolean,
            double number => number != 0,
            decimal number => number != 0,
            long number => number != 0,
            int number => number != 0,
            string text => text.Length != 0,
            _ => true
        };

        private static bool Equal(object? left, object? right)
        {
            if (left is null || right is null) return ReferenceEquals(left, right);
            if (IsNumber(left) && IsNumber(right))
                return Convert.ToDecimal(left, CultureInfo.InvariantCulture) ==
                       Convert.ToDecimal(right, CultureInfo.InvariantCulture);
            return left.Equals(right);
        }

        private static bool StrictEqual(object? left, object? right)
        {
            if (left is null || right is null)
                return ReferenceEquals(left, right);
            if (IsNumber(left) && IsNumber(right))
                return left.GetType() == right.GetType() &&
                       Convert.ToDecimal(left, CultureInfo.InvariantCulture) ==
                       Convert.ToDecimal(right, CultureInfo.InvariantCulture);
            return left.GetType() == right.GetType() && left.Equals(right);
        }

        private static bool IsNumber(object value) =>
            value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

        private static long BitwiseAnd(object? left, object? right) =>
            checked((long) Numeric(left) & checked((long) Numeric(right)));

        private static long BitwiseOr(object? left, object? right) =>
            checked((long) Numeric(left) | checked((long) Numeric(right)));

        private static int Compare(object? left, object? right)
        {
            if (IsNumber(left!) && IsNumber(right!))
                return Convert.ToDecimal(left, CultureInfo.InvariantCulture)
                    .CompareTo(Convert.ToDecimal(right, CultureInfo.InvariantCulture));
            if (left is string leftText && right is string rightText)
                return string.CompareOrdinal(leftText, rightText);
            throw new NotSupportedException("Comparison operands must be numbers or strings.");
        }

        private static double Numeric(object? value) => value switch
        {
            long number => number,
            int number => number,
            double number => number,
            decimal number => (double) number,
            _ => throw new NotSupportedException("Unary numeric operation requires a number.")
        };

        private static object Add(object? left, object? right)
        {
            if (left is string leftText || right is string rightText)
                return (left?.ToString() ?? "") + (right?.ToString() ?? "");
            return Numeric(left) + Numeric(right);
        }

        private static object Subtract(object? left, object? right) => Numeric(left) - Numeric(right);
        private static object Multiply(object? left, object? right) => Numeric(left) * Numeric(right);

        private static object Divide(object? left, object? right)
        {
            var denominator = Numeric(right);
            if (denominator == 0) throw new DivideByZeroException();
            return Numeric(left) / denominator;
        }

        private static object Modulo(object? left, object? right)
        {
            var denominator = Numeric(right);
            if (denominator == 0) throw new DivideByZeroException();
            return Numeric(left) % denominator;
        }
    }
}