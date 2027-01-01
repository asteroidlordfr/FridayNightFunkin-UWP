using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace FNF
{
    public delegate object Fn(object[] args);

    public abstract class Obj
    {
        public virtual object Get(string name) { return null; }
        public virtual bool Set(string name, object value) { return false; }
        public virtual bool Has(string name) { return Get(name) != null; }
        public virtual object Call(string name, object[] args)
        {
            var f = Get(name) as Fn;
            if (f == null && name.StartsWith("set_") && args != null && args.Length == 1) { Set(name.Substring(4), args[0]); return args[0]; }
            return f == null ? null : f(args);
        }
    }

    public class Bag : Obj
    {
        public readonly Dictionary<string, object> Fields = new Dictionary<string, object>();
        public object this[string name] { get { object v; return Fields.TryGetValue(name, out v) ? v : null; } set { Fields[name] = value; } }
        public override object Get(string name) { return this[name]; }
        public override bool Set(string name, object value) { Fields[name] = value; return true; }
        public override bool Has(string name) { return Fields.ContainsKey(name); }
        public Bag With(string name, object value) { Fields[name] = value; return this; }
    }

    public class MapObj : Obj
    {
        public readonly Dictionary<object, object> Items = new Dictionary<object, object>();
        public override object Call(string name, object[] a)
        {
            object v;
            switch (name)
            {
                case "get": return Items.TryGetValue(a[0], out v) ? v : null;
                case "set": Items[a[0]] = a[1]; return a[1];
                case "exists": return Items.ContainsKey(a[0]);
                case "remove": return Items.Remove(a[0]);
                case "clear": Items.Clear(); return null;
                case "keys": return Items.Keys.ToList();
                case "iterator": return Items.Values.ToList();
            }
            return null;
        }
    }

    public class ScriptError : Exception { public ScriptError(string text) : base(text) { } }

    public class Node
    {
        public Func<Scope, object> Get;
        public Action<Scope, object> Set;
        public string Name;
        public Node(Func<Scope, object> get, Action<Scope, object> set = null) { Get = get; Set = set; }
    }

    public enum Flow { Next, Break, Continue, Return }

    public class CallFrame { public Flow Flow; public object Result; }

    public class Scope
    {
        public readonly Scope Parent;
        public readonly Instance Self;
        public readonly ClassDecl Class;
        public readonly CallFrame Frame;
        private Dictionary<string, object> vars;

        public Scope(Instance self, ClassDecl from) { Self = self; Class = from; Frame = new CallFrame(); }
        public Scope(Scope parent, bool call = false) { Parent = parent; Self = parent.Self; Class = parent.Class; Frame = call ? new CallFrame() : parent.Frame; }

        public void Declare(string name, object value) { if (vars == null) vars = new Dictionary<string, object>(); vars[name] = value; }

        private Scope Find(string name)
        {
            for (var s = this; s != null; s = s.Parent) if (s.vars != null && s.vars.ContainsKey(name)) return s;
            return null;
        }

        public object Read(string name)
        {
            var s = Find(name);
            if (s != null) return s.vars[name];
            if (Self != null && Self.Has(name)) return Self.Get(name);
            for (var c = Class; c != null; c = c.Base) if (c.Statics.ContainsKey(name)) return c.Statics[name];
            return Script.Global(name);
        }

        public object Run(string name, object[] args)
        {
            var s = Find(name);
            if (s != null) return Script.Call(s.vars[name], args);
            if (Self != null && Self.Own(name)) return Self.Call(name, args);
            for (var c = Class; c != null; c = c.Base) if (c.Statics.ContainsKey(name)) return Script.Call(c.Statics[name], args);
            var known = Script.Global(name);
            if (known is Fn) return ((Fn)known)(args);
            return Self == null || Self.Parent == null ? null : Self.Parent.Call(name, args);
        }

        public void Write(string name, object value)
        {
            var s = Find(name);
            if (s != null) { s.vars[name] = value; return; }
            for (var c = Class; c != null; c = c.Base) if (c.Statics.ContainsKey(name)) { c.Statics[name] = value; return; }
            if (Self != null) Self.Set(name, value); else Declare(name, value);
        }
    }

    public class Method
    {
        public string Name;
        public List<string> Params = new List<string>();
        public List<Node> Defaults = new List<Node>();
        public Node Body;

        public object Run(Scope outer, object[] args)
        {
            var s = new Scope(outer, true);
            for (int i = 0; i < Params.Count; i++)
                s.Declare(Params[i], i < args.Length ? args[i] : Defaults[i] == null ? null : Defaults[i].Get(s));
            object last = Body == null ? null : Body.Get(s);
            return s.Frame.Flow == Flow.Return ? s.Frame.Result : Name == null ? last : null;
        }
    }

    public class ClassDecl : Obj
    {
        public string Name, BaseName;
        public readonly List<KeyValuePair<string, Node>> Fields = new List<KeyValuePair<string, Node>>();
        public readonly List<KeyValuePair<string, Node>> StaticFields = new List<KeyValuePair<string, Node>>();
        public readonly Dictionary<string, Method> Methods = new Dictionary<string, Method>();
        public readonly Dictionary<string, object> Statics = new Dictionary<string, object>();

        public ClassDecl Base { get { ClassDecl c; return BaseName != null && Script.Classes.TryGetValue(BaseName, out c) && c != this ? c : null; } }
        public string Root { get { return Base == null ? BaseName : Base.Root; } }

        public void Start()
        {
            foreach (var m in Methods.Where(m => !Statics.ContainsKey(m.Key) && m.Value.Name == "static").ToList())
            {
                var method = m.Value;
                Statics[m.Key] = (Fn)(a => method.Run(new Scope(null, this), a));
            }
            foreach (var f in StaticFields) Statics[f.Key] = f.Value == null ? null : f.Value.Get(new Scope(null, this));
        }

        public Method Find(string name, out ClassDecl where)
        {
            for (where = this; where != null; where = where.Base)
            {
                Method m;
                if (where.Methods.TryGetValue(name, out m) && m.Name != "static") return m;
            }
            return null;
        }

        public override object Get(string name) { object v; return Statics.TryGetValue(name, out v) ? v : null; }
        public override bool Set(string name, object value) { Statics[name] = value; return true; }
        public override object Call(string name, object[] args)
        {
            if (name == "init" && !Statics.ContainsKey(name)) return Script.Make(Name, args);
            return base.Call(name, args);
        }
    }

    public class Instance : Obj
    {
        public readonly ClassDecl Class;
        public Obj Parent;
        private string setting;
        private readonly Dictionary<string, object> fields = new Dictionary<string, object>();

        public Instance(ClassDecl from, Obj parent = null) { Class = from; Parent = parent; }

        public void Construct(object[] args)
        {
            var chain = new List<ClassDecl>();
            for (var c = Class; c != null; c = c.Base) chain.Insert(0, c);
            foreach (var c in chain)
                foreach (var f in c.Fields) fields[f.Key] = f.Value == null ? null : f.Value.Get(new Scope(this, c));
            ClassDecl where;
            var made = Class.Find("new", out where);
            if (made != null) made.Run(new Scope(this, where), args);
            else Super("new", Class, args);
        }

        public bool Overrides(string name) { ClassDecl where; return Class.Find(name, out where) != null; }

        public bool Own(string name) { return fields.ContainsKey(name) || Overrides(name); }
        public override bool Has(string name)
        {
            return Own(name) || (Parent != null && Parent.Has(name));
        }

        public override object Get(string name)
        {
            object v;
            if (fields.TryGetValue(name, out v)) return v;
            ClassDecl where;
            var m = Class.Find(name, out where);
            if (m != null) return (Fn)(a => m.Run(new Scope(this, where), a));
            return Parent == null ? null : Parent.Get(name);
        }

        public override bool Set(string name, object value)
        {
            if (setting != name && Overrides("set_" + name))
            {
                string was = setting;
                setting = name;
                try { Call("set_" + name, new[] { value }); } finally { setting = was; }
                return true;
            }
            if (!fields.ContainsKey(name) && Parent != null && Parent.Set(name, value)) return true;
            fields[name] = value;
            return true;
        }

        public override object Call(string name, object[] args)
        {
            object v;
            if (name == "scriptCall") return Call((string)args[0], args.Length > 1 && args[1] is List<object> ? ((List<object>)args[1]).ToArray() : new object[0]);
            if (name == "scriptGet") return Get((string)args[0]);
            if (name == "scriptSet") { Set((string)args[0], args[1]); return null; }
            if (fields.TryGetValue(name, out v) && v is Fn) return ((Fn)v)(args);
            ClassDecl where;
            var m = Class.Find(name, out where);
            if (m != null) return m.Run(new Scope(this, where), args);
            return Parent == null ? null : Parent.Call(name, args);
        }

        public object Super(string name, ClassDecl from, object[] args)
        {
            ClassDecl where = null;
            var m = from.Base == null ? null : from.Base.Find(name, out where);
            if (m != null) return m.Run(new Scope(this, where), args);
            if (name != "new") return Parent == null ? null : Parent.Call(name, args);
            if (Parent == null) Parent = Script.MakeNative(Class.Root, args);
            return null;
        }
    }

    public static class Script
    {
        public static readonly Dictionary<string, ClassDecl> Classes = new Dictionary<string, ClassDecl>();
        public static Func<string, object> Lookup = n => null;
        public static Func<string, object[], Obj> MakeNative = (n, a) => null;
        private static readonly HashSet<string> complained = new HashSet<string>();
        private static bool loaded;

        public static void Complain(string text) { if (complained.Add(text)) Platform.I.Log("Script: " + text); }

        public static void Reset() { Classes.Clear(); loaded = false; }

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            foreach (var end in new[] { ".hxc", ".hxs", ".hscript" })
                foreach (var name in Platform.I.Names("assets/scripts/", end))
                    try { Read(Platform.I.ReadText("assets/scripts/" + name + end)); }
                    catch (Exception e) { Complain(name + end + ": " + e.Message); }
            foreach (var c in Classes.Values)
                try { c.Start(); } catch (Exception e) { Complain(c.Name + ": " + e.Message); }
        }

        public static void Read(string text)
        {
            foreach (var c in new Parser(text).File()) Classes[c.Name] = c;
        }

        public static Instance Make(string name, params object[] args)
        {
            ClassDecl c;
            if (!Classes.TryGetValue(name, out c)) return null;
            var i = new Instance(c);
            i.Construct(args);
            return i;
        }

        private class Package : Obj
        {
            public override object Get(string name) { return char.IsUpper(name[0]) ? Global(name) : this; }
        }
        private class Nothing : Obj { public string Name; }

        private static readonly HashSet<string> Packages = new HashSet<string> { "flixel", "funkin", "openfl", "lime", "haxe" };

        public static object Global(string name)
        {
            ClassDecl c;
            if (Classes.TryGetValue(name, out c)) return c;
            var known = Lookup(name);
            if (known != null) return known;
            if (Packages.Contains(name)) return new Package();
            if (!char.IsUpper(name[0])) return null;
            Complain("no " + name);
            return new Nothing { Name = name };
        }

        public static object New(string name, object[] args)
        {
            if (Classes.ContainsKey(name)) return Make(name, args);
            if (name == "Array") return new List<object>();
            if (name == "Map" || name.EndsWith("Map")) return new MapObj();
            var made = MakeNative(name, args);
            if (made == null) Complain("cannot make " + name);
            return made;
        }

        public static bool True(object v) { return v is bool && (bool)v; }
        public static double Num(object v, double fallback = 0) { return v is double ? (double)v : v is bool ? ((bool)v ? 1 : 0) : fallback; }

        public static string Str(object v)
        {
            if (v == null) return "null";
            if (v is bool) return (bool)v ? "true" : "false";
            if (v is double) return ((double)v).ToString("R", CultureInfo.InvariantCulture);
            if (v is List<object>) return "[" + string.Join(",", ((List<object>)v).Select(Str)) + "]";
            return v.ToString();
        }

        public static bool Same(object a, object b)
        {
            if (a == null || b == null) return a == b;
            return a.Equals(b);
        }

        public static object Call(object f, params object[] args)
        {
            if (f is Fn) return ((Fn)f)(args);
            if (f != null) Complain("not a function");
            return null;
        }

        public static object Member(object target, string name)
        {
            if (target is Obj) return ((Obj)target).Get(name);
            if (target is string || target is List<object>)
            {
                if (name == "length") return (double)(target is string ? ((string)target).Length : ((List<object>)target).Count);
                return (Fn)(a => CallMember(target, name, a));
            }
            if (target == null) Complain("." + name + " of null");
            return null;
        }

        public static object CallMember(object target, string name, object[] a)
        {
            if (target is Obj) return ((Obj)target).Call(name, a);
            if (target is string) return OfString((string)target, name, a);
            if (target is List<object>) return OfList((List<object>)target, name, a);
            if (target is double) return name == "toString" ? Str(target) : null;
            if (target == null) Complain("." + name + "() of null");
            return null;
        }

        private static int Clamp(object v, int length, int fallback)
        {
            int i = (int)Num(v, fallback);
            if (i < 0) i += length;
            return Math.Max(0, Math.Min(length, i));
        }

        public static object OfString(string s, string name, object[] a)
        {
            object x = a.Length > 0 ? a[0] : null, y = a.Length > 1 ? a[1] : null;
            switch (name)
            {
                case "toString": return s;
                case "toLowerCase": return s.ToLowerInvariant();
                case "toUpperCase": return s.ToUpperInvariant();
                case "charAt": return Num(x) >= 0 && Num(x) < s.Length ? s[(int)Num(x)].ToString() : "";
                case "charCodeAt": return Num(x) >= 0 && Num(x) < s.Length ? (object)(double)s[(int)Num(x)] : null;
                case "indexOf": return (double)s.IndexOf(Str(x), Clamp(y, s.Length, 0), StringComparison.Ordinal);
                case "lastIndexOf": return (double)s.LastIndexOf(Str(x), StringComparison.Ordinal);
                case "split": return Str(x) == "" ? s.Select(c => (object)c.ToString()).ToList() : s.Split(new[] { Str(x) }, StringSplitOptions.None).Cast<object>().ToList();
                case "substr": { int from = Clamp(x, s.Length, 0); return s.Substring(from, Math.Max(0, Math.Min(s.Length - from, (int)Num(y, s.Length)))); }
                case "substring": { int i = Math.Max(0, Math.Min(s.Length, (int)Num(x))), j = Math.Max(0, Math.Min(s.Length, (int)Num(y, s.Length))); return s.Substring(Math.Min(i, j), Math.Abs(j - i)); }
                case "startsWith": return s.StartsWith(Str(x), StringComparison.Ordinal);
                case "endsWith": return s.EndsWith(Str(x), StringComparison.Ordinal);
                case "contains": return s.Contains(Str(x));
                case "replace": return Str(x) == "" ? s : s.Replace(Str(x), Str(y));
                case "trim": return s.Trim();
                case "ltrim": return s.TrimStart();
                case "rtrim": return s.TrimEnd();
                case "lpad": return s.PadLeft((int)Num(y), Str(x)[0]);
                case "rpad": return s.PadRight((int)Num(y), Str(x)[0]);
            }
            Complain("String." + name);
            return null;
        }

        public static object OfList(List<object> l, string name, object[] a)
        {
            object x = a.Length > 0 ? a[0] : null, y = a.Length > 1 ? a[1] : null;
            switch (name)
            {
                case "push": case "add": l.Add(x); return (double)l.Count;
                case "pop": { if (l.Count == 0) return null; var v = l[l.Count - 1]; l.RemoveAt(l.Count - 1); return v; }
                case "shift": { if (l.Count == 0) return null; var v = l[0]; l.RemoveAt(0); return v; }
                case "unshift": l.Insert(0, x); return null;
                case "insert": l.Insert(Clamp(x, l.Count, 0), y); return null;
                case "remove": { int i = l.FindIndex(v => Same(v, x)); if (i >= 0) l.RemoveAt(i); return i >= 0; }
                case "contains": return l.Any(v => Same(v, x));
                case "indexOf": return (double)l.FindIndex(v => Same(v, x));
                case "copy": case "iterator": return l.ToList();
                case "concat": return l.Concat((List<object>)x).ToList();
                case "join": return string.Join(Str(x), l.Select(Str));
                case "slice": { int from = Clamp(x, l.Count, 0), to = Clamp(y, l.Count, l.Count); return l.Skip(from).Take(Math.Max(0, to - from)).ToList(); }
                case "splice": { int from = Clamp(x, l.Count, 0), n = Math.Max(0, Math.Min(l.Count - from, (int)Num(y))); var cut = l.GetRange(from, n); l.RemoveRange(from, n); return cut; }
                case "reverse": l.Reverse(); return null;
                case "map": return l.Select(v => Call(x, v)).ToList();
                case "filter": return l.Where(v => True(Call(x, v))).ToList();
                case "sort": { var sorted = l.OrderBy(v => v, Comparer<object>.Create((p, q) => (int)Num(Call(x, p, q)))).ToList(); l.Clear(); l.AddRange(sorted); return null; }
                case "resize": if (l.Count > Num(x)) l.RemoveRange((int)Num(x), l.Count - (int)Num(x)); while (l.Count < Num(x)) l.Add(null); return null;
                case "forEach": foreach (var v in l.ToList()) Call(x, v); return null;
            }
            Complain("Array." + name);
            return null;
        }

        public static object At(object target, object key)
        {
            var l = target as List<object>;
            if (l != null) { int i = (int)Num(key, -1); return i >= 0 && i < l.Count ? l[i] : null; }
            return target is MapObj ? ((MapObj)target).Call("get", new[] { key }) : target is Obj ? ((Obj)target).Get(Str(key)) : null;
        }

        public static void PutAt(object target, object key, object value)
        {
            var l = target as List<object>;
            if (l != null)
            {
                int i = (int)Num(key, -1);
                if (i < 0) return;
                while (l.Count <= i) l.Add(null);
                l[i] = value;
            }
            else if (target is MapObj) ((MapObj)target).Items[key] = value;
            else if (target is Obj) ((Obj)target).Set(Str(key), value);
        }

        public static object Math2(string op, object a, object b)
        {
            switch (op)
            {
                case "+": return a is string || b is string ? Str(a) + Str(b) : (object)(Num(a) + Num(b));
                case "-": return Num(a) - Num(b);
                case "*": return Num(a) * Num(b);
                case "/": return Num(a) / Num(b);
                case "%": return Num(a) % Num(b);
                case "==": return Same(a, b);
                case "!=": return !Same(a, b);
                case "<": return a is string ? string.CompareOrdinal((string)a, b as string) < 0 : Num(a, double.NaN) < Num(b, double.NaN);
                case ">": return a is string ? string.CompareOrdinal((string)a, b as string) > 0 : Num(a, double.NaN) > Num(b, double.NaN);
                case "<=": return Num(a, double.NaN) <= Num(b, double.NaN);
                case ">=": return Num(a, double.NaN) >= Num(b, double.NaN);
                case "&": return (double)((long)Num(a) & (long)Num(b));
                case "|": return (double)((long)Num(a) | (long)Num(b));
                case "^": return (double)((long)Num(a) ^ (long)Num(b));
                case "<<": return (double)((long)Num(a) << (int)Num(b));
                case ">>": case ">>>": return (double)((long)Num(a) >> (int)Num(b));
                case "...": return Enumerable.Range((int)Num(a), Math.Max(0, (int)Num(b) - (int)Num(a))).Select(i => (object)(double)i).ToList();
            }
            throw new ScriptError("operator " + op);
        }
    }
}
