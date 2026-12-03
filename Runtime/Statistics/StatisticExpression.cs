using System;
using System.Collections.Generic;
using System.Globalization;

namespace BBUnity.Statistics {

    /// <summary>
    /// A small arithmetic expression such as <c>strength * 2 + level</c>, parsed once into a tree and then evaluated with no
    /// parsing, reflection or allocation. It has numbers, names, <c>+ - * / % ^</c>, brackets, unary minus, and the functions
    /// <c>min max abs floor ceil round sqrt pow clamp lerp</c>. It has no conditionals. Dividing by zero, a remainder by zero and
    /// the square root of a negative number give 0, so a formula never produces a non-number.
    /// </summary>
    public sealed class StatisticExpression {

        private abstract class Node {
            public abstract float Eval(IStatisticFormulaContext context);
            public virtual void Names(List<string> into) { }
        }

        private sealed class Number : Node {
            private readonly float _value;
            public Number(float value) { _value = value; }
            public override float Eval(IStatisticFormulaContext context) { return _value; }
        }

        private sealed class Name : Node {
            private readonly string _name;
            public Name(string name) { _name = name; }
            public override float Eval(IStatisticFormulaContext context) { return context.Named(_name); }
            public override void Names(List<string> into) { if (!into.Contains(_name)) into.Add(_name); }
        }

        private sealed class Negate : Node {
            private readonly Node _inner;
            public Negate(Node inner) { _inner = inner; }
            public override float Eval(IStatisticFormulaContext context) { return -_inner.Eval(context); }
            public override void Names(List<string> into) { _inner.Names(into); }
        }

        private sealed class Binary : Node {
            private readonly char _operator;
            private readonly Node _left;
            private readonly Node _right;

            public Binary(char op, Node left, Node right) { _operator = op; _left = left; _right = right; }

            public override float Eval(IStatisticFormulaContext context) {
                var a = _left.Eval(context);
                var b = _right.Eval(context);
                switch (_operator) {
                    case '+': return a + b;
                    case '-': return a - b;
                    case '*': return a * b;
                    case '/': return b == 0f ? 0f : a / b;
                    case '%': return b == 0f ? 0f : a % b;
                    default: return Safe((float)Math.Pow(a, b));
                }
            }

            public override void Names(List<string> into) { _left.Names(into); _right.Names(into); }
        }

        private enum Function { Min, Max, Abs, Floor, Ceil, Round, Sqrt, Pow, Clamp, Lerp }

        private sealed class Call : Node {
            private readonly Function _function;
            private readonly Node[] _args;

            public Call(Function function, Node[] args) { _function = function; _args = args; }

            public override float Eval(IStatisticFormulaContext context) {
                switch (_function) {
                    case Function.Min: {
                        var result = _args[0].Eval(context);
                        for (var i = 1; i < _args.Length; i++) result = Math.Min(result, _args[i].Eval(context));
                        return result;
                    }
                    case Function.Max: {
                        var result = _args[0].Eval(context);
                        for (var i = 1; i < _args.Length; i++) result = Math.Max(result, _args[i].Eval(context));
                        return result;
                    }
                    case Function.Abs: return Math.Abs(_args[0].Eval(context));
                    case Function.Floor: return (float)Math.Floor(_args[0].Eval(context));
                    case Function.Ceil: return (float)Math.Ceiling(_args[0].Eval(context));
                    case Function.Round: return (float)Math.Round(_args[0].Eval(context), MidpointRounding.AwayFromZero);
                    case Function.Sqrt: { var v = _args[0].Eval(context); return v < 0f ? 0f : (float)Math.Sqrt(v); }
                    case Function.Pow: return Safe((float)Math.Pow(_args[0].Eval(context), _args[1].Eval(context)));
                    case Function.Clamp: {
                        var v = _args[0].Eval(context);
                        var low = _args[1].Eval(context);
                        var high = _args[2].Eval(context);
                        return v < low ? low : (v > high ? high : v);
                    }
                    default: {
                        var a = _args[0].Eval(context);
                        var b = _args[1].Eval(context);
                        var t = _args[2].Eval(context);
                        return a + (b - a) * (t < 0f ? 0f : (t > 1f ? 1f : t));
                    }
                }
            }

            public override void Names(List<string> into) { foreach (var arg in _args) arg.Names(into); }
        }

        private readonly Node _root;

        private StatisticExpression(Node root) {
            _root = root;
        }

        private static float Safe(float value) {
            return float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
        }

        public float Evaluate(IStatisticFormulaContext context) {
            return Safe(_root.Eval(context));
        }

        /// <summary>Adds the names the expression reads (statistics or variables), once each. Functions are not names.</summary>
        public void CollectNames(List<string> into) {
            _root.Names(into);
        }

        /// <summary>Parses the text. On failure returns false with a message that says what is wrong and where.</summary>
        public static bool TryParse(string text, out StatisticExpression expression, out string error) {
            expression = null;
            if (string.IsNullOrWhiteSpace(text)) {
                error = "The expression is empty.";
                return false;
            }
            var parser = new Parser(text);
            try {
                var root = parser.ParseAll();
                expression = new StatisticExpression(root);
                error = null;
                return true;
            }
            catch (FormatException exception) {
                error = exception.Message;
                return false;
            }
        }

        // Recursive descent: expression, term, unary, power, primary.
        private sealed class Parser {

            private readonly string _text;
            private int _position;

            public Parser(string text) { _text = text; }

            public Node ParseAll() {
                var node = ParseExpression();
                SkipSpace();
                if (_position < _text.Length) throw Unexpected();
                return node;
            }

            private Node ParseExpression() {
                var left = ParseTerm();
                while (true) {
                    SkipSpace();
                    var c = Peek();
                    if (c != '+' && c != '-') return left;
                    _position++;
                    left = new Binary(c, left, ParseTerm());
                }
            }

            private Node ParseTerm() {
                var left = ParseUnary();
                while (true) {
                    SkipSpace();
                    var c = Peek();
                    if (c != '*' && c != '/' && c != '%') return left;
                    _position++;
                    left = new Binary(c, left, ParseUnary());
                }
            }

            private Node ParseUnary() {
                SkipSpace();
                var c = Peek();
                if (c == '-') { _position++; return new Negate(ParseUnary()); }
                if (c == '+') { _position++; return ParseUnary(); }
                return ParsePower();
            }

            // Right associative, and binds tighter than unary minus on its left: -2 ^ 2 is -4.
            private Node ParsePower() {
                var left = ParsePrimary();
                SkipSpace();
                if (Peek() != '^') return left;
                _position++;
                return new Binary('^', left, ParseUnary());
            }

            private Node ParsePrimary() {
                SkipSpace();
                var c = Peek();
                if (c == '(') {
                    _position++;
                    var inner = ParseExpression();
                    SkipSpace();
                    if (Peek() != ')') throw new FormatException("Missing ')' at position " + _position + ".");
                    _position++;
                    return inner;
                }
                if (char.IsDigit(c) || c == '.') return ParseNumber();
                if (char.IsLetter(c) || c == '_') return ParseNameOrCall();
                throw Unexpected();
            }

            private Node ParseNumber() {
                var start = _position;
                while (_position < _text.Length && (char.IsDigit(_text[_position]) || _text[_position] == '.')) _position++;
                var text = _text.Substring(start, _position - start);
                float value;
                if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) throw new FormatException("'" + text + "' is not a number (position " + start + ").");
                return new Number(value);
            }

            private Node ParseNameOrCall() {
                var start = _position;
                while (_position < _text.Length && (char.IsLetterOrDigit(_text[_position]) || _text[_position] == '_')) _position++;
                var name = _text.Substring(start, _position - start);
                SkipSpace();
                if (Peek() != '(') return new Name(name);

                Function function;
                int minimum;
                int maximum;
                if (!TryFunction(name, out function, out minimum, out maximum)) throw new FormatException("Unknown function '" + name + "' (position " + start + ").");
                _position++;

                var args = new List<Node>();
                SkipSpace();
                if (Peek() != ')') {
                    while (true) {
                        args.Add(ParseExpression());
                        SkipSpace();
                        if (Peek() == ',') { _position++; continue; }
                        break;
                    }
                }
                if (Peek() != ')') throw new FormatException("Missing ')' after the arguments of '" + name + "' (position " + _position + ").");
                _position++;
                if (args.Count < minimum || args.Count > maximum) {
                    throw new FormatException("'" + name + "' takes " + (minimum == maximum ? minimum.ToString() : minimum + " to " + (maximum == int.MaxValue ? "any number of" : maximum.ToString())) + " argument(s), not " + args.Count + ".");
                }
                return new Call(function, args.ToArray());
            }

            private static bool TryFunction(string name, out Function function, out int minimum, out int maximum) {
                minimum = 1;
                maximum = 1;
                switch (name.ToLowerInvariant()) {
                    case "min": function = Function.Min; minimum = 2; maximum = int.MaxValue; return true;
                    case "max": function = Function.Max; minimum = 2; maximum = int.MaxValue; return true;
                    case "abs": function = Function.Abs; return true;
                    case "floor": function = Function.Floor; return true;
                    case "ceil": function = Function.Ceil; return true;
                    case "round": function = Function.Round; return true;
                    case "sqrt": function = Function.Sqrt; return true;
                    case "pow": function = Function.Pow; minimum = maximum = 2; return true;
                    case "clamp": function = Function.Clamp; minimum = maximum = 3; return true;
                    case "lerp": function = Function.Lerp; minimum = maximum = 3; return true;
                    default: function = Function.Min; return false;
                }
            }

            private char Peek() {
                return _position < _text.Length ? _text[_position] : '\0';
            }

            private void SkipSpace() {
                while (_position < _text.Length && char.IsWhiteSpace(_text[_position])) _position++;
            }

            private FormatException Unexpected() {
                return _position >= _text.Length
                    ? new FormatException("The expression ends unexpectedly.")
                    : new FormatException("Unexpected '" + _text[_position] + "' at position " + _position + ".");
            }
        }
    }
}
