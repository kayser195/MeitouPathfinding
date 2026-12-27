using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// What the mod reads of the running MeitouClient at start (2.3.0: none of it asks for a checked version or turns a part off because code changed):
/// <list type="bullet">
/// <item>the <b>link check</b> (<see cref="MissingFrom"/>): whether the game still has every member a part's hooks use;</item>
/// <item>the <b>readers</b> (<see cref="Reading"/>): the game's methods that read the search scratch, so that one the guards do not know is hooked
/// too;</item>
/// <item>a method's <b>canonical fingerprint</b>: its whole instruction list, each operand resolved to a name (types, members and strings by
/// name, branch targets as instruction numbers), with the compiler's closure and state-machine numbers dropped, hashed. Two versions give the
/// same fingerprint exactly when the method does the same thing with the same members. It tells whether code changed, which decides whether the
/// guards check their answers while running, and fills the log.</item>
/// </list>
/// </summary>
public static class Gate
{
    #region Fingerprints

    /// <summary>The running MeitouClient's version ("0.49.1"), from its simulation assembly.</summary>
    public static string GameVersion => typeof(NavQuery).Assembly.GetName().Version?.ToString(3) ?? "?";

    static readonly Dictionary<MethodBase, string> s_prints = [];
    static readonly Lock s_lock = new();
    static readonly Regex Generated = new(@"(<>c__DisplayClass|<>9__|b__|d__|g__[A-Za-z0-9_]+\|)\d+(_\d+)?", RegexOptions.Compiled);
    static long s_printTicks, s_readerTicks;
    static int s_printed, s_scanned;

    /// <summary>The fingerprint of <paramref name="method"/>'s body (computed once per method and process).</summary>
    public static string Fingerprint(MethodBase method)
    {
        lock (s_lock)
        {
            if (s_prints.TryGetValue(method, out var known)) return known;
        }
        long t0 = Stopwatch.GetTimestamp();
        string print = Fingerprint(method.GetMethodBody()?.GetILAsByteArray(), method);
        lock (s_lock)
        {
            s_prints[method] = print;
            s_printTicks += Stopwatch.GetTimestamp() - t0;
            s_printed++;
        }
        return print;
    }

    /// <summary>
    /// The fingerprint of the IL <paramref name="il"/> read as <paramref name="context"/>'s body (its module and generic context resolve the
    /// tokens): tests give it changed bytes. Unreadable IL gives "unreadable:" and the reason, which matches no set.
    /// </summary>
    public static string Fingerprint(byte[]? il, MethodBase context)
    {
        if (il is null) return "unreadable: no body";
        try
        {
            return Hash(Canonical(il, context));
        }
        catch (Exception e)
        {
            return "unreadable: " + e.GetType().Name;
        }
    }

    /// <summary>The canonical instruction lines of <paramref name="il"/> (for the log and the lab).</summary>
    public static List<string> Canonical(byte[] il, MethodBase context)
    {
        var raw = Decode(il, context);
        var index = new Dictionary<int, int>();
        for (int i = 0; i < raw.Count; i++) index[raw[i].At] = i;
        string Target(int at) => index.TryGetValue(at, out int i) ? "#" + i.ToString(CultureInfo.InvariantCulture) : "#?" + at.ToString(CultureInfo.InvariantCulture);
        var lines = new List<string>(raw.Count);
        foreach (var x in raw)
        {
            string operand = x.Targets is { } t ? string.Join(",", t.Select(Target)) : x.Operand;
            lines.Add(Generated.Replace(x.Op + " " + operand, "$1#"));
        }
        return lines;
    }

    static string Hash(List<string> lines) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines))))[..16];

    #endregion

    #region Decoding

    static readonly Dictionary<short, OpCode> Ops = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(o => o.Value, o => o);

    readonly record struct Instruction(int At, string Op, string Operand, int[]? Targets);

    /// <summary>One instruction's place, opcode and operand kind, without resolving its token (the reader list's fast scan).</summary>
    readonly record struct Raw(int At, OpCode Op, int OperandAt, int Length);

    static List<Raw> Walk(byte[] il)
    {
        var list = new List<Raw>();
        int i = 0;
        while (i < il.Length)
        {
            int at = i;
            short v = il[i++];
            if (v == 0xFE) v = unchecked((short)(0xFE00 | il[i++]));
            if (!Ops.TryGetValue(v, out var op)) throw new InvalidProgramException($"no opcode {v:x} at {at}");
            int size = op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, i),
                _ => 4,
            };
            if (i + size > il.Length) throw new InvalidProgramException($"operand past the end at {at}");
            list.Add(new Raw(at, op, i, size));
            i += size;
        }
        return list;
    }

    static List<Instruction> Decode(byte[] il, MethodBase context)
    {
        var module = context.Module;
        var typeArgs = context.DeclaringType is { IsGenericType: true } dt ? dt.GetGenericArguments() : null;
        var methodArgs = context.IsGenericMethod ? context.GetGenericArguments() : null;
        var list = new List<Instruction>();
        foreach (var x in Walk(il))
        {
            int o = x.OperandAt;
            string operand = "";
            int[]? targets = null;
            switch (x.Op.OperandType)
            {
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget: targets = [o + 1 + (sbyte)il[o]]; break;
                case OperandType.InlineBrTarget: targets = [o + 4 + BitConverter.ToInt32(il, o)]; break;
                case OperandType.InlineSwitch:
                    int n = BitConverter.ToInt32(il, o);
                    int baseAt = o + 4 + 4 * n;
                    targets = [.. Enumerable.Range(0, n).Select(k => baseAt + BitConverter.ToInt32(il, o + 4 + 4 * k))];
                    break;
                case OperandType.ShortInlineI: operand = (x.Op == OpCodes.Ldc_I4_S ? (int)(sbyte)il[o] : il[o]).ToString(CultureInfo.InvariantCulture); break;
                case OperandType.ShortInlineVar: operand = il[o].ToString(CultureInfo.InvariantCulture); break;
                case OperandType.InlineVar: operand = BitConverter.ToUInt16(il, o).ToString(CultureInfo.InvariantCulture); break;
                case OperandType.InlineI: operand = BitConverter.ToInt32(il, o).ToString(CultureInfo.InvariantCulture); break;
                case OperandType.InlineI8: operand = BitConverter.ToInt64(il, o).ToString(CultureInfo.InvariantCulture); break;
                case OperandType.ShortInlineR: operand = BitConverter.ToSingle(il, o).ToString("R", CultureInfo.InvariantCulture); break;
                case OperandType.InlineR: operand = BitConverter.ToDouble(il, o).ToString("R", CultureInfo.InvariantCulture); break;
                case OperandType.InlineString: operand = "\"" + module.ResolveString(BitConverter.ToInt32(il, o)) + "\""; break;
                case OperandType.InlineSig: operand = "sig " + Convert.ToHexString(module.ResolveSignature(BitConverter.ToInt32(il, o))); break;
                default: operand = Name(module.ResolveMember(BitConverter.ToInt32(il, o), typeArgs, methodArgs)); break;
            }
            list.Add(new Instruction(x.At, x.Op.Name!, operand, targets));
        }
        return list;
    }

    #endregion

    #region Names

    /// <summary>A member by name, independent of assembly versions: "Type::Name(parameters)" for a method, "Type::Name" for a field.</summary>
    public static string Name(MemberInfo? member) => member switch
    {
        null => "?",
        Type t => TypeName(t),
        MethodBase m => $"{TypeName(m.DeclaringType)}::{m.Name}{GenericArgs(m)}({string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType)))})",
        FieldInfo f => $"{TypeName(f.DeclaringType)}::{f.Name}",
        _ => $"{TypeName(member.DeclaringType)}::{member.Name}",
    };

    static string GenericArgs(MethodBase m) =>
        m.IsGenericMethod ? "<" + string.Join(",", m.GetGenericArguments().Select(TypeName)) + ">" : "";

    /// <summary>A type as namespace, declaring types and name, with its generic arguments (never an assembly name or version).</summary>
    public static string TypeName(Type? t)
    {
        if (t is null) return "?";
        if (t.IsGenericParameter) return (t.DeclaringMethod is null ? "!" : "!!") + t.GenericParameterPosition.ToString(CultureInfo.InvariantCulture);
        if (t.IsByRef) return TypeName(t.GetElementType()) + "&";
        if (t.IsPointer) return TypeName(t.GetElementType()) + "*";
        if (t.IsArray) return TypeName(t.GetElementType()) + "[" + new string(',', t.GetArrayRank() - 1) + "]";
        string own = t.IsNested ? TypeName(t.DeclaringType is { IsGenericType: true } d ? d.GetGenericTypeDefinition() : t.DeclaringType) + "+" + t.Name
            : string.IsNullOrEmpty(t.Namespace) ? t.Name : t.Namespace + "." + t.Name;
        return t.IsConstructedGenericType ? own + "<" + string.Join(",", t.GetGenericArguments().Select(TypeName)) + ">" : own;
    }

    /// <summary>A method of the game as the reader list names it: "Type.Name(parameters)", closure numbers dropped.</summary>
    static string Caller(MethodBase m) =>
        Generated.Replace($"{TypeName(m.DeclaringType)}.{m.Name}({string.Join(",", m.GetParameters().Select(p => TypeName(p.ParameterType)))})", "$1#");

    #endregion

    #region Reader list

    static string[]? s_readers;
    static List<(MethodBase Method, string Member)> s_reading = [];

    /// <summary>The methods behind <see cref="Readers"/>, each with the member it touches ("NavQuery.LastSearchReached").</summary>
    public static IReadOnlyList<(MethodBase Method, string Member)> Reading
    {
        get
        {
            _ = Readers;
            return s_reading;
        }
    }

    /// <summary>The key of <paramref name="m"/>'s line for <paramref name="member"/> in the reader list.</summary>
    public static string Line(MethodBase m, string member) => $"{Caller(m)} -> {member}";

    /// <summary>The game's methods that call one of <paramref name="methods"/>.</summary>
    public static List<MethodBase> Callers(IEnumerable<MethodBase> methods)
    {
        var tokens = methods.ToDictionary(m => m.MetadataToken, _ => "");
        return [.. Touching(tokens, out _).Select(t => t.Method).Distinct()];
    }

    /// <summary>The members the reader list watches: NavQuery's search entries and scratch readers, the scratch and its flags, the memory.</summary>
    static readonly (Type Type, string Name, bool Field)[] Watched =
    [
        (typeof(NavQuery), "LastSearchReached", false), (typeof(NavQuery), "LastSearchReachedRanges", false),
        (typeof(NavQuery), "get_LastSearchExhaustive", false), (typeof(NavQuery), "AddReachedByFailed", false),
        (typeof(NavQuery), "AddZonesOfLastSearch", false), (typeof(NavQuery), "FindCorridor", false), (typeof(NavQuery), "TryFindCorridor", false),
        (typeof(NavQuery), "FindPathToward", false), (typeof(NavQuery), "FindPath", false), (typeof(NavQuery), "Search", false),
        (typeof(NavQuery), "s_searchScratch", true), (typeof(NavmeshWalkability), "_unreachable", true), (typeof(NavmeshWalkability), "Remember", false),
    ];

    /// <summary>
    /// The reader list of the running game, sorted: one "Caller -> Member" line per method of the game's simulation that calls, loads or takes
    /// the address of a watched member (the scratch's Exhaustive and HitLimit fields included). Read once per process; an error gives
    /// ["unreadable: ..."], which no set has.
    /// </summary>
    public static IReadOnlyList<string> Readers
    {
        get
        {
            lock (s_lock)
            {
                if (s_readers is not null) return s_readers;
            }
            long t0 = Stopwatch.GetTimestamp();
            string[] readers;
            int scanned = 0;
            try
            {
                readers = ScanReaders(out scanned);
            }
            catch (Exception e)
            {
                readers = ["unreadable: " + e.GetType().Name];
            }
            lock (s_lock)
            {
                s_readers ??= readers;
                s_readerTicks = Stopwatch.GetTimestamp() - t0;
                s_scanned = scanned;
                return s_readers;
            }
        }
    }

    static string[] ScanReaders(out int scanned)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var module = typeof(NavQuery).Module;
        var watched = new Dictionary<int, string>();
        foreach (var (type, name, field) in Watched)
        {
            if (field) { if (type.GetField(name, all) is { } f) watched[f.MetadataToken] = $"{type.Name}::{name}"; }
            else foreach (var m in type.GetMethods(all).Where(m => m.Name == name)) watched[m.MetadataToken] = $"{type.Name}.{name}";
        }
        if (typeof(NavQuery).GetNestedType("CorridorSearch", all) is { } scratch)
            foreach (var f in scratch.GetFields(all).Where(f => f.Name is "Exhaustive" or "HitLimit")) watched[f.MetadataToken] = $"CorridorSearch::{f.Name}";

        var touching = Touching(watched, out scanned);
        s_reading = touching;
        return [.. new SortedSet<string>(touching.Select(t => Line(t.Method, t.Member)), StringComparer.Ordinal)];
    }

    static List<(MethodBase Method, string Member)> Touching(Dictionary<int, string> watched, out int scanned)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var found = new List<(MethodBase, string)>();
        scanned = 0;
        foreach (var type in typeof(NavQuery).Module.GetTypes())
            foreach (var m in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
            {
                if (m.GetMethodBody()?.GetILAsByteArray() is not { } il) continue;
                scanned++;
                foreach (var x in Walk(il))
                {
                    if (x.Op.OperandType is not (OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineTok)) continue;
                    if (watched.TryGetValue(BitConverter.ToInt32(il, x.OperandAt), out var member)) found.Add((m, member));
                }
            }
        return found;
    }

    #endregion

    #region Link check

    /// <summary>
    /// The game members that <paramref name="methods"/> of <paramref name="type"/>, and every method of this assembly they lead to, use and the
    /// running MeitouClient does not have; null when it has them all (2.3.0). Without this a member that is gone would throw out of a hook when it
    /// is first compiled, inside the game's own code. <paramref name="except"/>: methods of the type not to follow (checked on their own).
    /// </summary>
    public static string? MissingFrom(Type type, string[] methods, params string[] except)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<MethodBase>();
        var open = new Queue<MethodBase>();
        void Add(MethodBase m)
        {
            if (m.Module != typeof(Gate).Module || m.DeclaringType == type && except.Contains(m.Name)) return;
            if (!seen.Add(m)) return;
            open.Enqueue(m);
            // A type made here can be called through an interface or an override (a dictionary's key): all of it, but not a closure class.
            if (m is ConstructorInfo { DeclaringType: { } made } && !made.Name.StartsWith('<'))
                foreach (var own in made.GetMethods(all)) Add(own);
        }
        foreach (string name in methods)
            foreach (var m in type.GetMethods(all).Where(m => m.Name == name)) Add(m);
        while (open.TryDequeue(out var m))
            try
            {
                foreach (var p in m.GetParameters()) _ = p.ParameterType.Name;
                var body = m.GetMethodBody();
                if (body?.GetILAsByteArray() is not { } il) continue;
                _ = body.LocalVariables.Count;
                var typeArgs = m.DeclaringType is { IsGenericType: true } dt ? dt.GetGenericArguments() : null;
                var methodArgs = m.IsGenericMethod ? m.GetGenericArguments() : null;
                foreach (var x in Walk(il))
                    if (x.Op.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok)
                        try
                        {
                            if (m.Module.ResolveMember(BitConverter.ToInt32(il, x.OperandAt), typeArgs, methodArgs) is MethodBase next) Add(next);
                        }
                        catch (Exception e)
                        {
                            missing.Add(e.Message);
                        }
            }
            catch (Exception e)
            {
                missing.Add($"{m.Name}: {e.Message}");
            }
        return missing.Count == 0 ? null : string.Join("; ", missing.Take(3)) + (missing.Count > 3 ? $"; and {missing.Count - 3} more" : "");
    }

    #endregion

    #region Cost

    /// <summary>What the gate measured so far and the time it took: for the log line at start.</summary>
    public static string Cost()
    {
        lock (s_lock)
        {
            double ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
            return $"start check: {s_printed} methods fingerprinted in {ms(s_printTicks).ToString("0.0", CultureInfo.InvariantCulture)} ms, "
                + $"{s_scanned} methods scanned for the reader list ({s_readers?.Length ?? 0} lines) in "
                + $"{ms(s_readerTicks).ToString("0.0", CultureInfo.InvariantCulture)} ms";
        }
    }

    #endregion
}
