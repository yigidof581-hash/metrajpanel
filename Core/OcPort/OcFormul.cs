// ocERP portu: modules/measurement/formula.py + modules/boq/quantity_formula.py
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Guvenli aritmetik evaluator. Python "ast" yerine yazilmis tokenizer + recursive-descent
// parser kullanir; eval/exec YOKTUR. Sadece: sayilar, degiskenler, + - * / % ^,
// parantez ve whitelist fonksiyonlar (min, max, abs, round, sqrt).
// Tum matematik decimal ile; miktarlar tam kalir. Sifira bolme / bilinmeyen degisken hata verir.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Formul gecersiz veya hesaplanamazsa firlatilir.</summary>
    public class MeasurementError : Exception
    {
        public MeasurementError(string message) : base(message) { }
    }

    /// <summary>Guvenli olcum formulu evaluator (measurement + BOQ subset).</summary>
    public static class OcFormul
    {
        private const int MaxFormulaLen = 512;
        private const int MaxDepth = 64;

        private static readonly HashSet<string> Funcs = new HashSet<string>(StringComparer.Ordinal)
        { "min", "max", "abs", "round", "sqrt" };

        /// <summary>Formulu degiskenlere karsi hesaplar, decimal dondurur.</summary>
        public static decimal SafeEval(string expr, IDictionary<string, object> variables = null)
        {
            var text = StripLead(expr);
            if (text.Length == 0) throw new MeasurementError("empty formula");
            if (text.Length > MaxFormulaLen) throw new MeasurementError("formula too long (>" + MaxFormulaLen + " chars)");

            var tokens = Tokenize(text);
            var parser = new Parser(tokens);
            var node = parser.ParseExpression();
            parser.ExpectEnd();

            var vars = NormVars(variables);
            var result = Eval(node, vars, 0);
            return result;
        }

        /// <summary>Formulun ihtiyac duydugu degisken adlari (ilk gorulme sirasiyla).</summary>
        public static IList<string> ListVariables(string expr)
        {
            var text = StripLead(expr);
            if (text.Length == 0) throw new MeasurementError("empty formula");
            var tokens = Tokenize(text);
            var parser = new Parser(tokens);
            parser.ParseExpression();
            parser.ExpectEnd();

            var seen = new List<string>();
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in tokens)
            {
                if (t.Kind == TokenKind.Identifier && !Funcs.Contains(t.Text))
                {
                    if (set.Add(t.Text)) seen.Add(t.Text);
                }
            }
            return seen;
        }

        // ── Tokenizer ────────────────────────────────────────────────────
        private enum TokenKind { Number, Identifier, Plus, Minus, Star, Slash, Percent, Caret, LParen, RParen, Comma, End }

        private sealed class Token
        {
            public TokenKind Kind;
            public string Text;
            public decimal Num;
        }

        private static List<Token> Tokenize(string s)
        {
            var list = new List<Token>();
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (char.IsDigit(c) || (c == '.' && i + 1 < s.Length && char.IsDigit(s[i + 1])))
                {
                    int start = i;
                    while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                    // bilimsel notasyon: 1e-3
                    if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
                    {
                        int save = i;
                        i++;
                        if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                        if (i < s.Length && char.IsDigit(s[i])) { while (i < s.Length && char.IsDigit(s[i])) i++; }
                        else i = save;
                    }
                    var txt = s.Substring(start, i - start);
                    if (!decimal.TryParse(txt, NumberStyles.Any, CultureInfo.InvariantCulture, out var num))
                        throw new MeasurementError("not a number: " + txt);
                    list.Add(new Token { Kind = TokenKind.Number, Num = num, Text = txt });
                    continue;
                }
                if (char.IsLetter(c) || c == '_')
                {
                    int start = i;
                    while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_')) i++;
                    list.Add(new Token { Kind = TokenKind.Identifier, Text = s.Substring(start, i - start) });
                    continue;
                }
                switch (c)
                {
                    case '+': list.Add(new Token { Kind = TokenKind.Plus, Text = "+" }); break;
                    case '-': list.Add(new Token { Kind = TokenKind.Minus, Text = "-" }); break;
                    case '*': list.Add(new Token { Kind = TokenKind.Star, Text = "*" }); break;
                    case '/': list.Add(new Token { Kind = TokenKind.Slash, Text = "/" }); break;
                    case '%': list.Add(new Token { Kind = TokenKind.Percent, Text = "%" }); break;
                    case '^': list.Add(new Token { Kind = TokenKind.Caret, Text = "^" }); break;
                    case '(': list.Add(new Token { Kind = TokenKind.LParen, Text = "(" }); break;
                    case ')': list.Add(new Token { Kind = TokenKind.RParen, Text = ")" }); break;
                    case ',': list.Add(new Token { Kind = TokenKind.Comma, Text = "," }); break;
                    default: throw new MeasurementError("unexpected character: " + c);
                }
                i++;
            }
            list.Add(new Token { Kind = TokenKind.End, Text = "<end>" });
            return list;
        }

        // ── Parser (recursive descent) ───────────────────────────────────
        // expr   := term (('+'|'-') term)*
        // term   := power (('*'|'/'|'%') power)*
        // power  := unary ('^' power)?        (sag bagli)
        // unary  := ('+'|'-') unary | primary
        // primary:= number | func '(' args ')' | '(' expr ')' | identifier
        private sealed class Parser
        {
            private readonly List<Token> _t;
            private int _p;
            public Parser(List<Token> t) { _t = t; }

            public Node ParseExpression() => ParseExpr(0);
            public void ExpectEnd()
            {
                if (_t[_p].Kind != TokenKind.End)
                    throw new MeasurementError("unexpected token: " + _t[_p].Text);
            }

            private Node ParseExpr(int depth)
            {
                if (++depth > MaxDepth) throw new MeasurementError("formula nested too deeply");
                var left = ParseTerm(depth);
                while (_t[_p].Kind == TokenKind.Plus || _t[_p].Kind == TokenKind.Minus)
                {
                    var op = _t[_p].Kind;
                    _p++;
                    var right = ParseTerm(depth);
                    left = new BinNode(op, left, right);
                }
                return left;
            }

            private Node ParseTerm(int depth)
            {
                var left = ParsePower(depth);
                while (_t[_p].Kind == TokenKind.Star || _t[_p].Kind == TokenKind.Slash || _t[_p].Kind == TokenKind.Percent)
                {
                    var op = _t[_p].Kind;
                    _p++;
                    var right = ParsePower(depth);
                    left = new BinNode(op, left, right);
                }
                return left;
            }

            private Node ParsePower(int depth)
            {
                var left = ParseUnary(depth);
                if (_t[_p].Kind == TokenKind.Caret)
                {
                    _p++;
                    var right = ParsePower(depth); // sag bagli
                    left = new BinNode(TokenKind.Caret, left, right);
                }
                return left;
            }

            private Node ParseUnary(int depth)
            {
                if (_t[_p].Kind == TokenKind.Plus) { _p++; return new UnaryNode(TokenKind.Plus, ParseUnary(depth)); }
                if (_t[_p].Kind == TokenKind.Minus) { _p++; return new UnaryNode(TokenKind.Minus, ParseUnary(depth)); }
                return ParsePrimary(depth);
            }

            private Node ParsePrimary(int depth)
            {
                var tok = _t[_p];
                if (tok.Kind == TokenKind.Number) { _p++; return new NumNode(tok.Num); }
                if (tok.Kind == TokenKind.LParen)
                {
                    _p++;
                    var inner = ParseExpr(depth);
                    if (_t[_p].Kind != TokenKind.RParen) throw new MeasurementError("missing )");
                    _p++;
                    return inner;
                }
                if (tok.Kind == TokenKind.Identifier)
                {
                    _p++;
                    if (_t[_p].Kind == TokenKind.LParen)
                    {
                        if (!Funcs.Contains(tok.Text)) throw new MeasurementError("unsupported function: " + tok.Text);
                        _p++;
                        var args = new List<Node>();
                        if (_t[_p].Kind != TokenKind.RParen)
                        {
                            while (true)
                            {
                                args.Add(ParseExpr(depth));
                                if (_t[_p].Kind == TokenKind.Comma) { _p++; continue; }
                                break;
                            }
                        }
                        if (_t[_p].Kind != TokenKind.RParen) throw new MeasurementError("missing ) after function args");
                        _p++;
                        return new CallNode(tok.Text, args);
                    }
                    return new VarNode(tok.Text);
                }
                throw new MeasurementError("unexpected token: " + tok.Text);
            }
        }

        // ── AST ──────────────────────────────────────────────────────────
        private abstract class Node { }
        private sealed class NumNode : Node { public decimal V; public NumNode(decimal v) { V = v; } }
        private sealed class VarNode : Node { public string Name; public VarNode(string n) { Name = n; } }
        private sealed class UnaryNode : Node { public TokenKind Op; public Node X; public UnaryNode(TokenKind op, Node x) { Op = op; X = x; } }
        private sealed class BinNode : Node { public TokenKind Op; public Node L, R; public BinNode(TokenKind op, Node l, Node r) { Op = op; L = l; R = r; } }
        private sealed class CallNode : Node { public string Name; public List<Node> Args; public CallNode(string n, List<Node> a) { Name = n; Args = a; } }

        // ── Eval ─────────────────────────────────────────────────────────
        private static decimal Eval(Node n, Dictionary<string, decimal> vars, int depth)
        {
            if (++depth > MaxDepth) throw new MeasurementError("formula nested too deeply");
            switch (n)
            {
                case NumNode num: return num.V;
                case VarNode v:
                    if (vars.TryGetValue(v.Name, out var dv)) return dv;
                    if (vars.TryGetValue(v.Name.ToLowerInvariant(), out var lv)) return lv;
                    throw new MeasurementError("unknown variable: " + v.Name);
                case UnaryNode u:
                    var uv = Eval(u.X, vars, depth);
                    return u.Op == TokenKind.Plus ? uv : -uv;
                case BinNode b:
                    var l = Eval(b.L, vars, depth);
                    var r = Eval(b.R, vars, depth);
                    return ApplyBin(b.Op, l, r);
                case CallNode c:
                    var args = new List<decimal>();
                    foreach (var a in c.Args) args.Add(Eval(a, vars, depth));
                    return CallFunc(c.Name, args);
                default:
                    throw new MeasurementError("unsupported expression");
            }
        }

        private static decimal ApplyBin(TokenKind op, decimal l, decimal r)
        {
            try
            {
                switch (op)
                {
                    case TokenKind.Plus: return l + r;
                    case TokenKind.Minus: return l - r;
                    case TokenKind.Star: return l * r;
                    case TokenKind.Slash:
                        if (r == 0) throw new MeasurementError("division by zero");
                        return l / r;
                    case TokenKind.Percent:
                        if (r == 0) throw new MeasurementError("division by zero");
                        return l % r;
                    case TokenKind.Caret:
                        if (r != Math.Truncate(r)) throw new MeasurementError("only integer powers are allowed");
                        return PowInt(l, (int)r);
                }
            }
            catch (MeasurementError) { throw; }
            catch (OverflowException) { throw new MeasurementError("arithmetic overflow"); }
            catch (DivideByZeroException) { throw new MeasurementError("division by zero"); }
            throw new MeasurementError("unsupported operator");
        }

        private static decimal PowInt(decimal baseVal, int exp)
        {
            // Decimal ancak negatif olmayan tamsayi uslu tam sayi tabani destekler guvenli sekilde.
            if (exp < 0) return 1m / PowInt(baseVal, -exp);
            decimal result = 1m;
            for (int i = 0; i < exp; i++) result *= baseVal;
            return result;
        }

        private static decimal CallFunc(string name, List<decimal> args)
        {
            switch (name)
            {
                case "min":
                    if (args.Count == 0) throw new MeasurementError("min needs at least one argument");
                    var mn = args[0]; foreach (var a in args) if (a < mn) mn = a; return mn;
                case "max":
                    if (args.Count == 0) throw new MeasurementError("max needs at least one argument");
                    var mx = args[0]; foreach (var a in args) if (a > mx) mx = a; return mx;
                case "abs":
                    if (args.Count != 1) throw new MeasurementError("abs takes 1 argument");
                    return Math.Abs(args[0]);
                case "round":
                    if (args.Count != 1 && args.Count != 2) throw new MeasurementError("round takes 1 or 2 arguments");
                    int n = args.Count == 2 ? (int)args[1] : 0;
                    if (n < 0) throw new MeasurementError("round digits must be >= 0");
                    return Math.Round(args[0], n, MidpointRounding.AwayFromZero);
                case "sqrt":
                    if (args.Count != 1) throw new MeasurementError("sqrt takes 1 argument");
                    if (args[0] < 0) throw new MeasurementError("sqrt of a negative number");
                    return Sqrt(args[0]);
                default:
                    throw new MeasurementError("unsupported function: " + name);
            }
        }

        // Decimal icin Newton-Raphson karekok.
        private static decimal Sqrt(decimal value)
        {
            if (value == 0) return 0;
            decimal guess = value / 2m;
            for (int i = 0; i < 60; i++)
            {
                var next = (guess + value / guess) / 2m;
                if (next == guess) break;
                guess = next;
            }
            return guess;
        }

        private static Dictionary<string, decimal> NormVars(IDictionary<string, object> variables)
        {
            var outp = new Dictionary<string, decimal>(StringComparer.Ordinal);
            if (variables == null) return outp;
            foreach (var kv in variables)
            {
                var key = kv.Key ?? string.Empty;
                var dec = ToDec(kv.Value);
                outp[key] = dec;
                outp[key.ToLowerInvariant()] = dec;
            }
            return outp;
        }

        private static decimal ToDec(object value)
        {
            if (value is decimal d) return d;
            try
            {
                var s = Convert.ToString(value, CultureInfo.InvariantCulture);
                if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r)) return r;
            }
            catch { }
            throw new MeasurementError("not a number: " + (value ?? "null"));
        }

        private static string StripLead(string expr)
        {
            var text = (expr ?? string.Empty).Trim();
            if (text.StartsWith("=")) text = text.Substring(1).Trim();
            return text;
        }
    }
}