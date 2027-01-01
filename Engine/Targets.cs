using System.Reflection;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// One method of the game the hazard layer uses: patched or an anchor (not patched, but read when the layer was made). Changed code in either turns
/// nothing off (2.3.0); it fills the log line.
/// </summary>
public sealed record TargetSpec(string Type, string Name, string[] Parameters, bool Patched)
{
    /// <summary>The method as "Type.Name(parameters)".</summary>
    public override string ToString() => $"{Type.Split('.')[^1]}.{Name}({string.Join(", ", Parameters)})";
}

/// <summary>
/// The outcome of checking one <see cref="TargetSpec"/> on the running MeitouClient.
/// </summary>
public sealed record TargetCheck(TargetSpec Spec, MethodBase? Method, int ActualIl, string? Problem, string? Fingerprint = null)
{
    /// <summary>Whether the method was found as expected.</summary>
    public bool Ok => Problem is null;
}

/// <summary>
/// How the game's methods are found: by name and by what the mod needs of them, whatever the version (2.3.0). A patched one must be too large for
/// the JIT to inline (over 100 bytes of IL, not marked AggressiveInlining: tiered compilation is off, so a caller compiled once with the original
/// inlined would never run the patch).
/// </summary>
public static class Targets
{
    /// <summary>The oldest MeitouClient the mod runs on (meitou.json's gameVersion, the reference package).</summary>
    public const string OldestGame = "0.61.0";

    /// <summary>The largest IL body RyuJIT inlines without AggressiveInlining (DEFAULT_MAX_INLINE_SIZE).</summary>
    public const int MaxInlineIl = 100;

    /// <summary>
    /// The targets of <paramref name="specs"/> whose code is not the one in <paramref name="prints"/> (or that are gone): what changed since the
    /// version they were read on. Fills the log line; turns nothing off.
    /// </summary>
    public static IReadOnlyList<string> Changed(IEnumerable<TargetSpec> specs, IReadOnlyDictionary<string, string> prints) =>
        [.. specs.Where(s => Check(s).Fingerprint != (prints.GetValueOrDefault(s.ToString()) ?? "none")).Select(s => $"{s.Type.Split('.', '+')[^1]}.{s.Name}")];

    /// <summary>"nothing changed" or "3 changed: A, B, C", for the log.</summary>
    internal static string Say(IReadOnlyList<string> changed) => changed.Count == 0 ? "the game's code is as on MeitouClient " + KnownPrints.Version
        : $"{changed.Count} of the game's methods changed since MeitouClient {KnownPrints.Version} ({string.Join(", ", changed.Take(6))}{(changed.Count > 6 ? ", ..." : "")})";

    /// <summary>
    /// <paramref name="spec"/>'s method with exactly these parameter types, and its fingerprint; a problem when it is not there or, to be patched,
    /// could be inlined.
    /// </summary>
    public static TargetCheck Check(TargetSpec spec) => Find(spec, m => m.GetParameters().Select(p => p.ParameterType.Name).SequenceEqual(spec.Parameters));

    /// <summary>
    /// The method of <paramref name="spec"/>'s name that <paramref name="fits"/> (the one with the spec's own parameters when several do): a
    /// problem when there is none, when it is unclear which, or when it is to be patched and could be inlined.
    /// </summary>
    /// <param name="anyName">When none of that name fits, take the type's only other method that does (2.4.0: the game renames its steps).</param>
    public static TargetCheck Find(TargetSpec spec, Func<MethodInfo, bool> fits, bool anyName = false)
    {
        string name = $"{spec.Type.Split('.', '+')[^1]}.{spec.Name}";
        var type = typeof(NavQuery).Assembly.GetType(spec.Type);
        if (type is null) return new(spec, null, 0, $"{name} is gone");

        var own = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsGenericMethodDefinition).ToList();
        var named = own.Where(m => m.Name == spec.Name).ToList();
        var fit = named.Where(fits).ToList();
        if (fit.Count == 0 && anyName) fit = [.. own.Where(fits)];
        if (fit.Count == 0 && named.Count == 0) return new(spec, null, 0, $"{name} is gone");
        if (fit.Count > 1 && fit.Where(m => m.GetParameters().Select(p => p.ParameterType.Name).SequenceEqual(spec.Parameters)).ToList() is { Count: 1 } exact) fit = exact;
        if (fit.Count != 1) return new(spec, null, 0, fit.Count == 0 ? $"{name} no longer fits" : $"{name}: {fit.Count} methods fit");

        var found = fit[0];
        int il = found.GetMethodBody()?.GetILAsByteArray()?.Length ?? 0;
        string print = Gate.Fingerprint(found);
        if (spec.Patched && (il <= MaxInlineIl || found.MethodImplementationFlags.HasFlag(MethodImplAttributes.AggressiveInlining)))
            return new(spec, found, il, $"{name} is small enough to be inlined, so a hook in it might not run", print);
        return new(spec, found, il, null, print);
    }

    /// <summary>The first parameter of <paramref name="m"/> of type <paramref name="type"/>, or -1.</summary>
    public static int IndexOf(MethodBase m, Type type) => Array.FindIndex(m.GetParameters(), p => p.ParameterType == type);

    /// <summary>The method of a check that passed (throws otherwise: callers check first).</summary>
    public static MethodInfo Method(TargetCheck check) => (MethodInfo)(check.Method ?? throw new InvalidOperationException(check.Spec + " not resolved"));
}
