using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The start check (2.3.0): the canonical fingerprint tells every behaviour-changing change of a target's IL (the durable-gates report's mutation
/// test, as a test), the link check finds a missing member, the notice says what is off and that the rest runs on, and the walker fixes'
/// look-ups are recognised.
/// </summary>
static class GateTests
{
    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("gate: every behaviour-changing IL mutation of this version's targets is seen", Mutations),
        ("gate: the link check: the hooks' members are all there, a missing one is named", LinkCheck),
        ("gate: the Guards row keeps every part within its length", Row),
        ("gate: the fingerprint is the same for one method every time, and measured once", Stable),
        ("gate: the walker fixes' look-ups are those of the checked version, and a changed one is named", WalkerCode),
    ];

    /// <summary>The set with <paramref name="target"/>'s fingerprint changed (as on a version whose method differs).</summary>
    internal static TargetSet Reprinted(TargetSet set, TargetSpec target) =>
        set with { Prints = new Dictionary<string, string>(set.Prints) { [target.ToString()] = "0000000000000000" } };

    /// <summary>Whether <paramref name="notice"/> says that <paramref name="what"/> does not fit this MeitouClient: both versions named, the rest runs on, short.</summary>
    internal static bool DoesNotFit(string? notice, string what) =>
        notice is not null && notice.StartsWith($"Pathfinding {typeof(PathfindingMod).Assembly.GetName().Version!.ToString(3)}: {what} off, ")
        && notice.Contains($"because MeitouClient {Gate.GameVersion} no longer has something") && notice.Contains("the rest of the mod runs on")
        && !notice.Contains("checked") && !notice.Contains("update") && notice.Length <= 300;

    static void Mutations(Checks c)
    {
        var guards = Targets.Current;
        var hazard = HazardTargets.Current;
        var specs = guards.All.Concat(hazard.All).DistinctBy(s => s.ToString()).ToList();
        int mutants = 0, rejected = 0, same = 0;
        foreach (var spec in specs)
        {
            var method = Targets.Check(spec).Method!;
            var il = method.GetMethodBody()!.GetILAsByteArray()!;
            string print = Gate.Fingerprint(method);
            foreach (var (kind, at, bytes) in IlMutations.Of(il))
            {
                mutants++;
                if (Gate.Fingerprint(bytes, method) != print)
                {
                    rejected++;
                    continue;
                }
                // Let through: only a mutant that changed no byte may be (the report's one: ldc.r4 infinity "doubled plus one").
                bool unchanged = bytes.AsSpan().SequenceEqual(il);
                if (unchanged) same++;
                c.That(unchanged, $"{spec} {kind} at {at}: let through and changes bytes");
            }
        }
        Console.WriteLine($"  mutations ({guards.Versions}): {specs.Count} targets, {mutants} mutants, {rejected} rejected, {same} let through changing no byte");
        c.That(mutants > 400 && rejected + same == mutants, $"{mutants} mutants of {specs.Count} targets: {rejected} rejected, {same} change no byte");
    }

    static void LinkCheck(Checks c)
    {
        foreach (var (type, hooks) in new (Type, string[])[] { (typeof(EngineGuards), ["CorridorPrefix", "CorridorPostfix", "Hopeless"]), (typeof(HazardLayer), ["CorridorPrefix", "ScaleRelax"]),
            (typeof(Walkers), ["PlacePrefix", "BlockedPrefix", "NoPathPostfix", "SlidePrefix"]) })
        {
            foreach (string hook in hooks)
                c.That(type.GetMethod(hook, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static) is not null, $"{type.Name}.{hook} is there to check");
            string? missing = Gate.MissingFrom(type, hooks);
            c.That(missing is null, $"{type.Name}: every member its hooks use is in this MeitouClient", missing);
        }
    }

    static void Row(Checks c)
    {
        const string why = "one of its answers was not the game's own after a MeitouClient change";
        var faulted = new InForceTexts();
        Ui.EngineRows.Fill(faulted, EngineGuards.Counters with { Faults = 3, Checked = 1234 }, (GuardState.Faulted, why), (GuardState.Faulted, why));
        c.That(faulted.Engine.Length <= 300 && faulted.Engine.EndsWith("; 3 faults; 1,234 answers checked"), "both turned off: the faults and checks too", faulted.Engine);
        Console.WriteLine("  Guards row: " + faulted.Engine);
    }

    static void Stable(Checks c)
    {
        var spec = Targets.FindCorridor;
        var m = Targets.Check(spec).Method!;
        string a = Gate.Fingerprint(m), b = Gate.Fingerprint(m.GetMethodBody()!.GetILAsByteArray(), m);
        c.That(a == b && a.Length == 16, "the same from the cache and from the bytes", $"{a} / {b}");
        c.That(Gate.Fingerprint([0xFE], m).StartsWith("unreadable"), "cut-off IL is unreadable, never a match");
        c.That(Gate.Readers.Count > 20 && ReferenceEquals(Gate.Readers, Gate.Readers), "the reader list is read once");
        c.That(Gate.Cost().StartsWith("start check: ") && Gate.Cost().Contains(" ms"), "the cost is reported", Gate.Cost());
        Console.WriteLine("  " + Gate.Cost());
    }

    static void WalkerCode(Checks c)
    {
        Walkers.Install(new Harmony("tests.gate.walkers"), _ => { });
        var looked = Walkers.LookedUp;
        c.That(looked.Count == 15 && looked.Values.All(v => v.Length == 16), "15 look-ups, each fingerprinted", string.Join(", ", looked.Keys));
        string match = Walkers.CodeMatch(looked);
        c.That(match.StartsWith("the 15 methods they look up are as on MeitouClient "), "recognised", match);
        var changed = new Dictionary<string, string>(looked) { ["MovementSystem.TakePath"] = "0000000000000000" };
        string other = Walkers.CodeMatch(changed);
        c.That(other.StartsWith("1 of the 15 methods they look up changed") && other.Contains("MovementSystem.TakePath") && other.EndsWith("the fixes run as installed"),
            "a changed one is named, the fixes stay", other);
    }
}

/// <summary>
/// The durable-gates report's mutation generator (PathfindingLab Gates, Mutations.Of), unchanged: behaviour-changing mutations of one IL body,
/// at most 4 sites per kind: a constant, 0 and 1 swapped, a condition inverted, add and sub swapped, cgt and clt swapped, a field or a call
/// swapped for another the method uses with the same opcode, a short branch moved to the next instruction, a one-byte instruction removed.
/// </summary>
static class IlMutations
{
    static readonly Dictionary<ushort, OpCode> Ops = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(o => (ushort)o.Value, o => o);

    static readonly Dictionary<byte, byte> SwapShort = new()
    {
        [0x2C] = 0x2D, [0x2D] = 0x2C, [0x2E] = 0x33, [0x33] = 0x2E, [0x2F] = 0x32, [0x32] = 0x2F, [0x30] = 0x31, [0x31] = 0x30,
        [0x39] = 0x3A, [0x3A] = 0x39, [0x3B] = 0x40, [0x40] = 0x3B, [0x3C] = 0x3F, [0x3F] = 0x3C, [0x3D] = 0x3E, [0x3E] = 0x3D,
    };

    record struct Ins(int At, int Len, string Op, int TokenAt, bool ShortBranch);

    public static IEnumerable<(string Kind, int At, byte[] Bytes)> Of(byte[] il)
    {
        var ins = Walk(il);
        var count = new Dictionary<string, int>();
        bool Take(string kind)
        {
            int n = count.GetValueOrDefault(kind);
            if (n >= 4) return false;
            count[kind] = n + 1;
            return true;
        }
        byte[] Copy() => (byte[])il.Clone();
        var byOp = ins.Where(x => x.TokenAt >= 0).GroupBy(x => x.Op).ToDictionary(g => g.Key, g => g.Select(x => BitConverter.ToInt32(il, x.TokenAt)).Distinct().ToList());
        foreach (var x in ins)
        {
            byte b = il[x.At];
            if (b == 0x1F && Take("constant (ldc.i4.s +1)")) { var m = Copy(); m[x.At + 1]++; yield return ("constant (ldc.i4.s +1)", x.At, m); }
            if (b == 0x20 && Take("constant (ldc.i4 +1)"))
            {
                var m = Copy();
                BitConverter.GetBytes(BitConverter.ToInt32(il, x.At + 1) + 1).CopyTo(m, x.At + 1);
                yield return ("constant (ldc.i4 +1)", x.At, m);
            }
            if (b == 0x22 && Take("constant (ldc.r4 x2)"))
            {
                var m = Copy();
                BitConverter.GetBytes(BitConverter.ToSingle(il, x.At + 1) * 2 + 1).CopyTo(m, x.At + 1);
                yield return ("constant (ldc.r4 x2)", x.At, m);
            }
            if ((b == 0x16 || b == 0x17) && Take("0 <-> 1 (ldc.i4.0/1)")) { var m = Copy(); m[x.At] = (byte)(b == 0x16 ? 0x17 : 0x16); yield return ("0 <-> 1 (ldc.i4.0/1)", x.At, m); }
            if (SwapShort.TryGetValue(b, out byte s) && Take("condition inverted")) { var m = Copy(); m[x.At] = s; yield return ("condition inverted", x.At, m); }
            if ((b == 0x58 || b == 0x59) && Take("add <-> sub")) { var m = Copy(); m[x.At] = (byte)(b == 0x58 ? 0x59 : 0x58); yield return ("add <-> sub", x.At, m); }
            if (b == 0xFE && (il[x.At + 1] == 0x02 || il[x.At + 1] == 0x04) && Take("cgt <-> clt"))
            {
                var m = Copy();
                m[x.At + 1] = (byte)(il[x.At + 1] == 0x02 ? 0x04 : 0x02);
                yield return ("cgt <-> clt", x.At, m);
            }
            if (x.TokenAt >= 0 && (x.Op is "ldfld" or "stfld" or "ldsfld" or "ldflda") && byOp[x.Op].Count > 1 && Take("field swapped"))
            {
                var m = Copy();
                int tok = BitConverter.ToInt32(il, x.TokenAt);
                BitConverter.GetBytes(byOp[x.Op].First(t => t != tok)).CopyTo(m, x.TokenAt);
                yield return ("field swapped", x.At, m);
            }
            if (x.TokenAt >= 0 && (x.Op is "call" or "callvirt") && byOp[x.Op].Count > 1 && Take("call swapped"))
            {
                var m = Copy();
                int tok = BitConverter.ToInt32(il, x.TokenAt);
                BitConverter.GetBytes(byOp[x.Op].First(t => t != tok)).CopyTo(m, x.TokenAt);
                yield return ("call swapped", x.At, m);
            }
            if (x.ShortBranch && Take("branch moved (short +next)"))
            {
                int target = x.At + 2 + (sbyte)il[x.At + 1];
                var next = ins.FirstOrDefault(y => y.At > target);
                if (next.Len > 0 && next.At - (x.At + 2) is int d && d is >= -128 and <= 127)
                {
                    var m = Copy();
                    m[x.At + 1] = (byte)(sbyte)d;
                    yield return ("branch moved (short +next)", x.At, m);
                }
            }
            if (x.Op is "pop" or "nop" or "dup" ? false : x.Len == 1 && Take("instruction removed"))
                yield return ("instruction removed", x.At, [.. il.Take(x.At), .. il.Skip(x.At + 1)]);
        }
    }

    static List<Ins> Walk(byte[] il)
    {
        var list = new List<Ins>();
        int i = 0;
        while (i < il.Length)
        {
            int at = i;
            ushort v = il[i++];
            if (v == 0xFE) v = (ushort)(0xFE00 | il[i++]);
            var op = Ops[v];
            int tokenAt = -1;
            bool shortBranch = op.OperandType == OperandType.ShortInlineBrTarget;
            switch (op.OperandType)
            {
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineI: case OperandType.ShortInlineVar: i += 1; break;
                case OperandType.InlineVar: i += 2; break;
                case OperandType.InlineI8: case OperandType.InlineR: i += 8; break;
                case OperandType.InlineSwitch: i += 4 + 4 * BitConverter.ToInt32(il, i); break;
                case OperandType.InlineBrTarget: case OperandType.InlineI: case OperandType.ShortInlineR: case OperandType.InlineString: i += 4; break;
                default: tokenAt = i; i += 4; break;
            }
            list.Add(new Ins(at, i - at, op.Name!, tokenAt, shortBranch));
        }
        return list;
    }
}
