using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The version gate (2.1.1): the canonical fingerprint rejects every behaviour-changing change of a target's IL (the durable-gates report's
/// mutation test, as a test), a changed reader list refuses the guards and the hazard layer, the notice names both versions and says what to do,
/// the "Guards" row keeps both guards and the faults within its 300 characters, and the walker fixes' look-ups are recognised.
/// </summary>
static class GateTests
{
    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("gate: every behaviour-changing IL mutation of this version's targets is rejected (set D: 695 of 696)", Mutations),
        ("gate: a changed reader list turns the guards and the hazard layer off", ReaderList),
        ("gate: an unknown fingerprint turns the guards off; the notice names both versions, the row keeps every part", Notice),
        ("gate: the fingerprint is the same for one method every time, and measured once", Stable),
        ("gate: the walker fixes' look-ups are those of a checked version, and a changed one is named", WalkerCode),
    ];

    /// <summary>The set with <paramref name="target"/>'s fingerprint changed (as on a version whose method differs).</summary>
    internal static TargetSet Reprinted(TargetSet set, TargetSpec target) =>
        set with { Prints = new Dictionary<string, string>(set.Prints) { [target.ToString()] = "0000000000000000" } };

    /// <summary>Whether <paramref name="notice"/> is the 2.1.1 unknown-version notice for <paramref name="what"/>: both versions, not checked,
    /// nothing broken, an update needed, short.</summary>
    internal static bool NamesBothVersions(string? notice, string what) =>
        notice is not null && notice.StartsWith($"Pathfinding {typeof(PathfindingMod).Assembly.GetName().Version!.ToString(3)}: {what}, ")
        && notice.Contains($"because MeitouClient {Gate.GameVersion} has not been checked") && notice.Contains("nothing is broken")
        && notice.Contains("an updated MeitouPathfinding is needed to turn") && notice.Length <= 260;

    /// <summary>The versions with the set the report's mutation test ran on (set D).</summary>
    static bool SetD => EngineGuards.Set?.Versions == "0.46.1, 0.46.2, 0.47.1" || Targets.Resolve().Set?.Versions == "0.46.1, 0.46.2, 0.47.1";

    static void Mutations(Checks c)
    {
        var guards = Targets.Resolve().Set;
        var hazard = HazardTargets.Resolve().Set;
        c.That(guards is not null && hazard is not null, "this version has both sets");
        if (guards is null || hazard is null) return;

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
        if (SetD) c.That(specs.Count == 35 && mutants == 696 && rejected == 695 && same == 1, "set D: 35 targets, 696 mutants, 695 rejected, 1 unchanged",
            $"{specs.Count} targets, {mutants} mutants, {rejected} rejected, {same} unchanged");
    }

    static void ReaderList(Checks c)
    {
        var current = Targets.Resolve().Set!;
        var hazard = HazardTargets.Resolve().Set!;
        c.That(Gate.ReadersDiffer(current.Readers) is null && current.Readers.Count > 20, "this version's reader list is its set's", current.Readers.Count.ToString());
        // The set's list without its first line: the running game has a reader the set does not know; with an extra line: one is gone.
        var added = current with { Readers = [.. current.Readers.Skip(1)] };
        var gone = current with { Readers = [.. current.Readers, "Meitou.Simulation.Navigation.Gone.Reader() -> NavQuery.LastSearchReached"] };
        foreach (var (what, set) in new[] { ("a new reader", added), ("a reader gone", gone) })
        {
            var (resolved, _, problem) = Targets.Resolve([set]);
            c.That(resolved is null && problem?.Contains("the methods that read the search scratch differ") == true, $"{what}: no set", problem);
            var (h, _, hp) = HazardTargets.Resolve([hazard with { Readers = set.Readers }]);
            c.That(h is null && hp?.Contains("read the search scratch") == true, $"{what}: no hazard set", hp);

            var log = new List<string>();
            EngineGuards.ResetForTests();
            EngineGuards.Install(new Harmony("tests.gate.readers"), new EngineOptions(), log.Add, [set]);
            c.That(EngineGuards.Guard.State == GuardState.Refused && EngineGuards.Remember.State == GuardState.Refused && EngineGuards.UnknownVersion
                && !EngineGuards.Running.Guard && !EngineGuards.Running.Memo, $"{what}: both guards refused");
            c.That(NamesBothVersions(Ui.EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember), "engine guards off"), $"{what}: the notice",
                Ui.EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember));
            c.That(log.Count(l => l.Contains("left out") && l.Contains("read the search scratch")) == 1, $"{what}: the log names the reader list",
                string.Join(" / ", log));
        }
        EngineGuards.ResetForTests();
    }

    static void Notice(Checks c)
    {
        var current = Targets.Resolve().Set!;
        var log = new List<string>();
        EngineGuards.ResetForTests();
        EngineGuards.Install(new Harmony("tests.gate.notice"), new EngineOptions(), log.Add, [Reprinted(current, current.Search)]);
        string? notice = Ui.EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember);
        Console.WriteLine("  notice (unknown version): " + notice);
        c.That(NamesBothVersions(notice, "engine guards off") && !notice!.Contains("IL") && !notice.Contains("fingerprint"),
            "names both versions, no IL detail", notice);
        c.That(log.Single().Contains("fingerprint") && log.Single().Contains(current.Search.ToString()), "the detail is in the log", log.Single());

        var shown = new InForceTexts();
        Ui.EngineRows.Fill(shown, EngineGuards.Counters with { Faults = 0 }, EngineGuards.Guard, EngineGuards.Remember);
        Console.WriteLine("  Guards row (unknown version): " + shown.Engine);
        c.That(shown.Engine == "skip hopeless searches off: this MeitouClient version is not checked; remember repeated requests off: this MeitouClient "
            + "version is not checked; 0 faults" && shown.Engine.Length <= 300, "the row: both guards and the faults, within 300", shown.Engine);
        var faulted = new InForceTexts();
        Ui.EngineRows.Fill(faulted, EngineGuards.Counters with { Faults = 3 }, (GuardState.Faulted, "3 faults, the last in CorridorPrefix: NullReferenceException"),
            (GuardState.Faulted, "3 faults, the last in CorridorPrefix: NullReferenceException"));
        c.That(faulted.Engine.Length <= 300 && faulted.Engine.EndsWith("; 3 faults"), "a faulted row keeps the faults too", faulted.Engine);

        EngineGuards.ResetForTests();
        EngineGuards.Install(new Harmony("tests.gate.notice"), new EngineOptions(), _ => { });
        var known = new InForceTexts();
        Ui.EngineRows.Fill(known, EngineGuards.Counters, EngineGuards.Guard, EngineGuards.Remember);
        Console.WriteLine("  Guards row (known version): " + known.Engine);
        c.That(Ui.EngineRows.Notice(EngineGuards.Guard, EngineGuards.Remember) is null && !EngineGuards.UnknownVersion
            && known.Engine.StartsWith("skip hopeless searches active; remember repeated requests active; "), "a known version: no notice, both active",
            known.Engine);
    }

    static void Stable(Checks c)
    {
        var spec = Targets.Resolve().Set!.FindCorridor;
        var m = Targets.Check(spec).Method!;
        string a = Gate.Fingerprint(m), b = Gate.Fingerprint(m.GetMethodBody()!.GetILAsByteArray(), m);
        c.That(a == b && a.Length == 16, "the same from the cache and from the bytes", $"{a} / {b}");
        c.That(Gate.Fingerprint([0xFE], m).StartsWith("unreadable"), "cut-off IL is unreadable, never a match");
        c.That(Gate.Readers.Count > 20 && ReferenceEquals(Gate.Readers, Gate.Readers), "the reader list is read once");
        c.That(Gate.Cost().StartsWith("version gate: ") && Gate.Cost().Contains(" ms"), "the cost is reported", Gate.Cost());
        Console.WriteLine("  " + Gate.Cost());
    }

    static void WalkerCode(Checks c)
    {
        Walkers.Install(new Harmony("tests.gate.walkers"), _ => { });
        var looked = Walkers.LookedUp;
        c.That(looked.Count == 15 && looked.Values.All(v => v.Length == 16), "15 look-ups, each fingerprinted", string.Join(", ", looked.Keys));
        string match = Walkers.CodeMatch(looked);
        c.That(match.StartsWith("the 15 methods they look up are as on the checked MeitouClient "), "recognised", match);
        var changed = new Dictionary<string, string>(looked) { ["MovementSystem.TakePath"] = "0000000000000000" };
        string other = Walkers.CodeMatch(changed);
        c.That(other.StartsWith("1 of the 15 methods they look up differ") && other.Contains("MovementSystem.TakePath") && other.EndsWith("the fixes run as installed"),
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
