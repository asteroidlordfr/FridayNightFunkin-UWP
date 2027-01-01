using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace FNF
{
    public class Parser
    {
        private enum Kind { Word, Number, Text, Sign, End }
        private class Token { public Kind Kind; public string Text; public double Value; public int Line; public Node Node; }

        private static readonly string[] Signs =
        {
            ">>>=", "...", "<<=", ">>=", ">>>", "??=", "?.", "??", "=>", "->", "==", "!=", "<=", ">=", "&&", "||", "++", "--",
            "+=", "-=", "*=", "/=", "%=", "|=", "&=", "^=", "<<", ">>"
        };
        private static readonly string[][] Levels =
        {
            new[] { "??" }, new[] { "||" }, new[] { "&&" }, new[] { "..." }, new[] { "==", "!=", "<", ">", "<=", ">=" },
            new[] { "|", "&", "^" }, new[] { "<<", ">>", ">>>" }, new[] { "+", "-" }, new[] { "*", "/", "%" }
        };
        private static readonly HashSet<string> Modifiers = new HashSet<string> { "public", "private", "static", "override", "inline", "final", "dynamic", "extern", "macro" };

        private readonly List<Token> tokens = new List<Token>();
        private int at;

        public Parser(string text) { Split(text); }

        private void Split(string s)
        {
            int i = 0, line = 1;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\n') line++;
                if (char.IsWhiteSpace(c) || c == '\uFEFF') { i++; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
                {
                    int end = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    if (end < 0) end = s.Length - 2;
                    line += s.Substring(i, end - i).Count(x => x == '\n');
                    i = end + 2;
                    continue;
                }
                var t = new Token { Line = line };
                tokens.Add(t);
                int from = i;
                if (char.IsLetter(c) || c == '_' || c == '$')
                {
                    while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_' || s[i] == '$')) i++;
                    t.Kind = Kind.Word;
                }
                else if (char.IsDigit(c) || (c == '.' && i + 1 < s.Length && char.IsDigit(s[i + 1])))
                {
                    t.Kind = Kind.Number;
                    if (c == '0' && i + 1 < s.Length && (s[i + 1] == 'x' || s[i + 1] == 'X'))
                    {
                        i += 2;
                        while (i < s.Length && Uri.IsHexDigit(s[i])) i++;
                        t.Value = long.Parse(s.Substring(from + 2, i - from - 2), NumberStyles.HexNumber);
                    }
                    else
                    {
                        while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '_' || (s[i] == '.' && i + 1 < s.Length && s[i + 1] != '.' && !char.IsLetter(s[i + 1])))) i++;
                        if (i < s.Length && (s[i] == 'e' || s[i] == 'E')) { i++; if (s[i] == '-' || s[i] == '+') i++; while (i < s.Length && char.IsDigit(s[i])) i++; }
                        t.Value = double.Parse(s.Substring(from, i - from).Replace("_", ""), CultureInfo.InvariantCulture);
                    }
                }
                else if (c == '"' || c == '\'') { i = Quote(s, i, t, ref line); continue; }
                else
                {
                    string sign = Signs.FirstOrDefault(x => string.CompareOrdinal(s, from, x, 0, x.Length) == 0) ?? c.ToString();
                    t.Kind = Kind.Sign;
                    i += sign.Length;
                }
                t.Text = s.Substring(from, i - from);
            }
            tokens.Add(new Token { Kind = Kind.End, Text = "the end", Line = line });
        }

        private static int Quote(string s, int i, Token t, ref int line)
        {
            char q = s[i++];
            var text = new StringBuilder();
            var parts = new List<Node>();
            t.Kind = Kind.Text;
            while (i < s.Length && s[i] != q)
            {
                char c = s[i++];
                if (c == '\n') line++;
                if (c == '\\' && i < s.Length)
                {
                    char e = s[i++];
                    text.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'r' ? '\r' : e);
                    continue;
                }
                if (c != '$' || q != '\'' || i >= s.Length) { text.Append(c); continue; }
                if (s[i] == '$') { text.Append('$'); i++; continue; }
                string inner;
                if (s[i] == '{')
                {
                    int depth = 1, from = ++i;
                    while (i < s.Length && (depth += s[i] == '{' ? 1 : s[i] == '}' ? -1 : 0) > 0) i++;
                    inner = s.Substring(from, i - from);
                    i++;
                }
                else if (char.IsLetter(s[i]) || s[i] == '_')
                {
                    int from = i;
                    while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_')) i++;
                    inner = s.Substring(from, i - from);
                }
                else { text.Append(c); continue; }
                string before = text.ToString();
                text.Clear();
                parts.Add(new Node(x => before));
                parts.Add(new Parser(inner).Expr());
            }
            string rest = text.ToString();
            t.Text = rest;
            if (parts.Count > 0) { parts.Add(new Node(x => rest)); t.Node = new Node(x => string.Concat(parts.Select(p => Script.Str(p.Get(x))))); }
            return i + 1;
        }

        private Token Now { get { return tokens[at]; } }
        private Token Ahead(int by) { return tokens[Math.Min(tokens.Count - 1, at + by)]; }
        private bool Is(string text) { return Now.Text == text && Now.Kind != Kind.Text; }
        private bool Take(string text) { if (!Is(text)) return false; at++; return true; }
        private void Need(string text) { if (!Take(text)) throw new ScriptError("line " + Now.Line + ": expected " + text + " but found " + Now.Text); }
        private string Word()
        {
            if (Now.Kind != Kind.Word) throw new ScriptError("line " + Now.Line + ": unexpected " + Now.Text);
            return tokens[at++].Text;
        }

        private void Type()
        {
            do
            {
                while (Take("?")) { }
                if (Is("(") || Is("{")) SkipPair(Now.Text, Now.Text == "(" ? ")" : "}");
                else
                {
                    Word();
                    while (Take(".")) Word();
                    if (Is("<")) Generic();
                }
            } while (Take("->"));
        }

        private void Generic()
        {
            int depth = 0;
            do
            {
                if (Now.Kind == Kind.End) throw new ScriptError("line " + Now.Line + ": unclosed <");
                if (Is("->")) { at++; continue; }
                if (Is("<")) depth++;
                else if (Is(">")) depth--;
                else if (Is(">>")) depth -= 2;
                else if (Is(">>>")) depth -= 3;
                at++;
            } while (depth > 0);
        }

        private void SkipPair(string open, string close)
        {
            int depth = 0;
            do
            {
                if (Now.Kind == Kind.End) throw new ScriptError("line " + Now.Line + ": unclosed " + open);
                if (Is(open)) depth++;
                else if (Is(close)) depth--;
                at++;
            } while (depth > 0);
        }

        private void Meta()
        {
            while (Take("@"))
            {
                Take(":");
                Word();
                while (Take(".")) Word();
                if (Is("(")) SkipPair("(", ")");
            }
        }

        public List<ClassDecl> File()
        {
            var all = new List<ClassDecl>();
            while (Now.Kind != Kind.End)
            {
                Meta();
                while (Modifiers.Contains(Now.Text)) at++;
                if (Is("class")) { at++; all.Add(Class()); }
                else if (Is("import") || Is("using") || Is("package")) { while (!Take(";") && Now.Kind != Kind.End) at++; }
                else if (Is("typedef") || Is("enum") || Is("interface") || Is("abstract")) { while (!Is("{") && Now.Kind != Kind.End) at++; SkipPair("{", "}"); Take(";"); }
                else at++;
            }
            return all;
        }

        private ClassDecl Class()
        {
            var c = new ClassDecl { Name = Word() };
            if (Is("<")) Generic();
            while (!Is("{"))
            {
                bool extends = Take("extends");
                if (!extends) Need("implements");
                string name = Word();
                while (Take(".")) name = Word();
                if (Is("<")) Generic();
                if (extends) c.BaseName = name;
            }
            Need("{");
            while (!Take("}")) Part(c);
            return c;
        }

        private void Part(ClassDecl c)
        {
            Meta();
            bool isStatic = false, isFinal = false;
            while (Modifiers.Contains(Now.Text)) { isStatic |= Is("static"); isFinal |= Is("final"); at++; }
            Meta();
            if (Take("function"))
            {
                string name = Word();
                var m = Function();
                m.Name = isStatic ? "static" : name;
                c.Methods[name] = m;
                Take(";");
                return;
            }
            if (!Take("var") && !isFinal) throw new ScriptError("line " + Now.Line + ": unexpected " + Now.Text);
            string field = Word();
            if (Is("(")) SkipPair("(", ")");
            if (Take(":")) Type();
            var value = Take("=") ? Expr() : null;
            (isStatic ? c.StaticFields : c.Fields).Add(new KeyValuePair<string, Node>(field, value));
            Need(";");
        }

        private Method Function()
        {
            var m = new Method();
            if (Is("<")) Generic();
            Need("(");
            Parameters(m);
            if (Take(":")) Type();
            m.Body = Is(";") ? null : Statement();
            return m;
        }

        private void Parameters(Method m)
        {
            while (!Take(")"))
            {
                while (Take("?") || Take("...")) { }
                m.Params.Add(Word());
                if (Take(":")) Type();
                m.Defaults.Add(Take("=") ? Expr() : null);
                if (!Is(")")) Need(",");
            }
        }

        private static Node Lambda(Method m) { return new Node(s => (Fn)(a => m.Run(s, a))); }

        private Node Statement()
        {
            Meta();
            if (Is("{") && !LooksLikeObject()) return Block();
            if (Take(";")) return new Node(s => null);
            var e = Expr();
            Take(";");
            return e;
        }

        private bool LooksLikeObject()
        {
            var a = Ahead(1); var b = Ahead(2);
            return (a.Kind == Kind.Word || a.Kind == Kind.Text) && b.Kind == Kind.Sign && b.Text == ":";
        }

        private Node Block()
        {
            Need("{");
            var list = new List<Node>();
            while (!Take("}"))
            {
                if (Now.Kind == Kind.End) throw new ScriptError("line " + Now.Line + ": unclosed {");
                list.Add(Statement());
            }
            return Run(list);
        }

        private static Node Run(List<Node> list)
        {
            return new Node(s =>
            {
                var inner = new Scope(s);
                object last = null;
                foreach (var n in list)
                {
                    last = n.Get(inner);
                    if (s.Frame.Flow != Flow.Next) return null;
                }
                return last;
            });
        }

        public Node Expr()
        {
            var left = Ternary();
            if (Now.Kind != Kind.Sign) return left;
            string op = Now.Text;
            if (op == "=")
            {
                at++;
                var right = Expr();
                CheckSet(left);
                return new Node(s => { var v = right.Get(s); left.Set(s, v); return v; });
            }
            if (op == "??=")
            {
                at++;
                var right = Expr();
                CheckSet(left);
                return new Node(s => { var v = left.Get(s); if (v == null) left.Set(s, v = right.Get(s)); return v; });
            }
            if (op.Length > 1 && op.EndsWith("=") && !new[] { "==", "!=", "<=", ">=" }.Contains(op))
            {
                at++;
                var right = Expr();
                CheckSet(left);
                string plain = op.Substring(0, op.Length - 1);
                return new Node(s => { var v = Script.Math2(plain, left.Get(s), right.Get(s)); left.Set(s, v); return v; });
            }
            return left;
        }

        private void CheckSet(Node n) { if (n.Set == null) throw new ScriptError("line " + Now.Line + ": cannot assign to that"); }

        private Node Ternary()
        {
            var test = Binary(0);
            if (!Take("?")) return test;
            var yes = Expr();
            Need(":");
            var no = Expr();
            return new Node(s => Script.True(test.Get(s)) ? yes.Get(s) : no.Get(s));
        }

        private Node Binary(int level)
        {
            if (level == Levels.Length) return Unary();
            var left = Binary(level + 1);
            while (true)
            {
                if (level == 4 && Is("is")) { at++; left = TypeTest(left); continue; }
                if (Now.Kind != Kind.Sign || !Levels[level].Contains(Now.Text)) return left;
                string op = tokens[at++].Text;
                var a = left;
                var b = Binary(level + 1);
                if (op == "??") left = new Node(s => a.Get(s) ?? b.Get(s));
                else if (op == "||") left = new Node(s => Script.True(a.Get(s)) || Script.True(b.Get(s)));
                else if (op == "&&") left = new Node(s => Script.True(a.Get(s)) && Script.True(b.Get(s)));
                else left = new Node(s => Script.Math2(op, a.Get(s), b.Get(s)));
            }
        }

        private Node TypeTest(Node value)
        {
            string name = Word();
            while (Take(".")) name = Word();
            return new Node(s =>
            {
                var v = value.Get(s);
                if (name == "String") return v is string;
                if (name == "Array") return v is List<object>;
                if (name == "Float" || name == "Int") return v is double;
                if (name == "Bool") return v is bool;
                return v is Instance && ((Instance)v).Class.Name == name;
            });
        }

        private Node Unary()
        {
            if (Now.Kind == Kind.Sign)
            {
                string op = Now.Text;
                if (op == "!") { at++; var e = Unary(); return new Node(s => !Script.True(e.Get(s))); }
                if (op == "-") { at++; var e = Unary(); return new Node(s => -Script.Num(e.Get(s))); }
                if (op == "~") { at++; var e = Unary(); return new Node(s => (double)~(long)Script.Num(e.Get(s))); }
                if (op == "++" || op == "--")
                {
                    at++;
                    var e = Unary();
                    CheckSet(e);
                    double by = op == "++" ? 1 : -1;
                    return new Node(s => { object v = Script.Num(e.Get(s)) + by; e.Set(s, v); return v; });
                }
            }
            return After(Primary());
        }

        private Node[] Arguments()
        {
            Need("(");
            var list = new List<Node>();
            while (!Take(")")) { list.Add(Expr()); if (!Is(")")) Need(","); }
            return list.ToArray();
        }

        private static object[] Values(Node[] list, Scope s)
        {
            var v = new object[list.Length];
            for (int i = 0; i < v.Length; i++) v[i] = list[i].Get(s);
            return v;
        }

        private Node After(Node e)
        {
            while (true)
            {
                var on = e;
                if (Is(".") || Is("?."))
                {
                    bool careful = Now.Text == "?.";
                    at++;
                    string name = Word();
                    if (Is("("))
                    {
                        var args = Arguments();
                        if (on.Name == "super") { e = new Node(s => s.Self.Super(name, s.Class, Values(args, s))); continue; }
                        e = new Node(s => { var o = on.Get(s); return o == null && careful ? null : Script.CallMember(o, name, Values(args, s)); });
                        continue;
                    }
                    e = new Node(s => { var o = on.Get(s); return o == null && careful ? null : Script.Member(o, name); },
                                 (s, v) =>
                                 {
                                     var o = on.Get(s);
                                     if (o is Obj) ((Obj)o).Set(name, v);
                                     else if (!careful) Script.Complain("." + name + " = on " + (o == null ? "null" : o.GetType().Name));
                                 });
                }
                else if (Is("("))
                {
                    var args = Arguments();
                    if (on.Name == "super") e = new Node(s => s.Self.Super("new", s.Class, Values(args, s)));
                    else if (on.Name != null && on.Name != "list") e = new Node(s => s.Run(on.Name, Values(args, s)));
                    else e = new Node(s => Script.Call(on.Get(s), Values(args, s)));
                }
                else if (Is("["))
                {
                    at++;
                    var key = Expr();
                    Need("]");
                    e = new Node(s => Script.At(on.Get(s), key.Get(s)), (s, v) => Script.PutAt(on.Get(s), key.Get(s), v));
                }
                else if ((Is("++") || Is("--")) && on.Set != null)
                {
                    double by = tokens[at++].Text == "++" ? 1 : -1;
                    e = new Node(s => { object old = Script.Num(on.Get(s)); on.Set(s, (double)old + by); return old; });
                }
                else return e;
            }
        }

        private bool ArrowAhead()
        {
            int i = at, depth = 0;
            do
            {
                var t = tokens[i++];
                if (t.Kind == Kind.End) return false;
                if (t.Kind != Kind.Sign) continue;
                if (t.Text == "(") depth++;
                else if (t.Text == ")") depth--;
            } while (depth > 0);
            return tokens[i].Kind == Kind.Sign && tokens[i].Text == "->";
        }

        private Node Primary()
        {
            var t = Now;
            if (t.Kind == Kind.Number) { at++; object v = t.Value; return new Node(s => v); }
            if (t.Kind == Kind.Text) { at++; if (t.Node != null) return t.Node; string v = t.Text; return new Node(s => v); }
            if (t.Kind == Kind.Sign)
            {
                if (t.Text == "(")
                {
                    if (ArrowAhead())
                    {
                        var m = new Method();
                        at++;
                        Parameters(m);
                        Need("->");
                        m.Body = Statement2();
                        return Lambda(m);
                    }
                    at++;
                    var e = Expr();
                    if (Take(":")) Type();
                    Need(")");
                    return new Node(e.Get);
                }
                if (t.Text == "[") return ListOrMap();
                if (t.Text == "{") return LooksLikeObject() || Ahead(1).Text == "}" ? Structure() : Block();
                throw new ScriptError("line " + t.Line + ": unexpected " + t.Text);
            }
            return FromWord();
        }

        private Node Statement2() { return Is("{") && !LooksLikeObject() ? Block() : Expr(); }

        private Node ListOrMap()
        {
            Need("[");
            if (Is("for") || Is("while"))
            {
                var loop = Loop(true);
                Need("]");
                return loop;
            }
            var keys = new List<Node>();
            var values = new List<Node>();
            while (!Take("]"))
            {
                var e = Expr();
                if (Take("=>")) { keys.Add(e); e = Expr(); }
                values.Add(e);
                if (!Is("]")) Need(",");
            }
            if (keys.Count == 0) return new Node(s => values.Select(v => v.Get(s)).ToList());
            return new Node(s =>
            {
                var m = new MapObj();
                for (int i = 0; i < keys.Count; i++) m.Items[keys[i].Get(s)] = values[i].Get(s);
                return m;
            });
        }

        private Node Structure()
        {
            Need("{");
            var parts = new List<KeyValuePair<string, Node>>();
            while (!Take("}"))
            {
                string name = tokens[at++].Text;
                Need(":");
                parts.Add(new KeyValuePair<string, Node>(name, Expr()));
                if (!Is("}")) Need(",");
            }
            return new Node(s =>
            {
                var b = new Bag();
                foreach (var p in parts) b[p.Key] = p.Value.Get(s);
                return b;
            });
        }

        private Node FromWord()
        {
            string w = Word();
            switch (w)
            {
                case "true": return new Node(s => true);
                case "false": return new Node(s => false);
                case "null": return new Node(s => null);
                case "this": return new Node(s => s.Self);
                case "super": return new Node(s => s.Self) { Name = "super" };
                case "untyped": case "inline": return Expr();
                case "function":
                    if (Now.Kind == Kind.Word)
                    {
                        string called = Word();
                        var inner = Lambda(Function());
                        return new Node(s => { var f = inner.Get(s); s.Declare(called, f); return f; });
                    }
                    return Lambda(Function());
                case "cast":
                    if (!Take("(")) return Unary();
                    var cast = Expr();
                    if (Take(",")) Type();
                    Need(")");
                    return cast;
                case "new": return Make();
                case "var": case "final": return Variables();
                case "if": return If();
                case "switch": return Switch();
                case "for": case "while": at--; return Loop(false);
                case "do": return DoWhile();
                case "try": return Try();
                case "throw": { var e = Expr(); return new Node(s => { throw new ScriptError(Script.Str(e.Get(s))); }); }
                case "break": return new Node(s => { s.Frame.Flow = Flow.Break; return null; });
                case "continue": return new Node(s => { s.Frame.Flow = Flow.Continue; return null; });
                case "return":
                    var result = Is(";") || Is("}") ? null : Expr();
                    return new Node(s =>
                    {
                        var v = result == null ? null : result.Get(s);
                        s.Frame.Result = v;
                        s.Frame.Flow = Flow.Return;
                        return null;
                    });
            }
            if (Is("->"))
            {
                at++;
                var m = new Method();
                m.Params.Add(w);
                m.Defaults.Add(null);
                m.Body = Statement2();
                return Lambda(m);
            }
            return new Node(s => s.Read(w), (s, v) => s.Write(w, v)) { Name = w };
        }

        private Node Make()
        {
            string name = Word();
            while (Take(".")) name = Word();
            if (Is("<")) Generic();
            var args = Arguments();
            return new Node(s => Script.New(name, Values(args, s)));
        }

        private Node Variables()
        {
            var list = new List<KeyValuePair<string, Node>>();
            do
            {
                string name = Word();
                if (Take(":")) Type();
                list.Add(new KeyValuePair<string, Node>(name, Take("=") ? Expr() : null));
            } while (Take(","));
            return new Node(s => { foreach (var v in list) s.Declare(v.Key, v.Value == null ? null : v.Value.Get(s)); return null; });
        }

        private Node If()
        {
            Need("(");
            var test = Expr();
            Need(")");
            var yes = Statement();
            var no = Take("else") ? Statement() : null;
            return new Node(s => Script.True(test.Get(s)) ? yes.Get(s) : no == null ? null : no.Get(s));
        }

        private class Case { public List<Node> Values; public Node Guard, Body; }

        private Node Switch()
        {
            var value = Ternary();
            Need("{");
            var cases = new List<Case>();
            while (!Take("}"))
            {
                var c = new Case { Values = new List<Node>() };
                cases.Add(c);
                if (Take("default")) c.Values = null;
                else
                {
                    Need("case");
                    do
                    {
                        if (Is("_")) { at++; c.Values = null; }
                        else
                        {
                            var v = Binary(6);
                            if (c.Values != null) c.Values.Add(v);
                        }
                    } while (Take(",") || Take("|"));
                    if (Take("if")) { Need("("); c.Guard = Expr(); Need(")"); }
                }
                Need(":");
                var body = new List<Node>();
                while (!Is("case") && !Is("default") && !Is("}")) body.Add(Statement());
                c.Body = Run(body);
            }
            return new Node(s =>
            {
                var v = value.Get(s);
                foreach (var c in cases)
                    if ((c.Values == null || c.Values.Any(x => Script.Same(x.Get(s), v))) && (c.Guard == null || Script.True(c.Guard.Get(s)))) return c.Body.Get(s);
                return null;
            });
        }

        private Node Loop(bool gather)
        {
            bool isFor = Word() == "for";
            Need("(");
            string name = null, second = null;
            if (isFor)
            {
                name = Word();
                if (Take("=>")) second = Word();
                Need("in");
            }
            var over = Expr();
            Need(")");
            var body = Is("for") && gather ? Loop(true) : Statement();
            bool nested = gather && body.Name == "list";
            return new Node(s =>
            {
                var found = gather ? new List<object>() : null;
                IEnumerator each = isFor ? Items(over.Get(s), second != null).GetEnumerator() : null;
                int turns = 0;
                while (isFor ? each.MoveNext() : Script.True(over.Get(s)))
                {
                    if (++turns > 1000000) throw new ScriptError("loop never ends");
                    var inner = new Scope(s);
                    if (second != null)
                    {
                        var pair = (KeyValuePair<object, object>)each.Current;
                        inner.Declare(name, pair.Key);
                        inner.Declare(second, pair.Value);
                    }
                    else if (isFor) inner.Declare(name, each.Current);
                    var v = body.Get(inner);
                    if (nested) found.AddRange((List<object>)v);
                    else if (gather && s.Frame.Flow == Flow.Next) found.Add(v);
                    if (s.Frame.Flow == Flow.Return) return null;
                    bool stop = s.Frame.Flow == Flow.Break;
                    s.Frame.Flow = Flow.Next;
                    if (stop) break;
                }
                return found;
            }) { Name = gather ? "list" : null };
        }

        private static IEnumerable Items(object from, bool pairs)
        {
            if (from is MapObj) return pairs ? (IEnumerable)((MapObj)from).Items.ToList() : ((MapObj)from).Items.Values.ToList();
            var l = from as List<object> ?? (from is Obj ? ((Obj)from).Call("iterator", new object[0]) as List<object> ?? ((Obj)from).Get("members") as List<object> : null) ?? new List<object>();
            return pairs ? (IEnumerable)l.Select((v, i) => new KeyValuePair<object, object>((double)i, v)).ToList() : l.ToList();
        }

        private Node DoWhile()
        {
            var body = Statement();
            Need("while");
            Need("(");
            var test = Expr();
            Need(")");
            return new Node(s =>
            {
                int turns = 0;
                do
                {
                    if (++turns > 1000000) throw new ScriptError("loop never ends");
                    body.Get(s);
                    if (s.Frame.Flow == Flow.Return) return null;
                    bool stop = s.Frame.Flow == Flow.Break;
                    s.Frame.Flow = Flow.Next;
                    if (stop) break;
                } while (Script.True(test.Get(s)));
                return null;
            });
        }

        private Node Try()
        {
            var body = Statement();
            string name = null;
            Node handler = null;
            while (Take("catch"))
            {
                Need("(");
                string n = Word();
                if (Take(":")) Type();
                Need(")");
                var h = Statement();
                if (handler == null) { name = n; handler = h; }
            }
            return new Node(s =>
            {
                try { return body.Get(s); }
                catch (Exception e)
                {
                    if (handler == null) return null;
                    var inner = new Scope(s);
                    inner.Declare(name, e.Message);
                    return handler.Get(inner);
                }
            });
        }
    }
}
