using HarmonyLib;
using Meitou.Simulation;
using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Tests;

/// <summary>
/// The walker fixes (1.3.0): they install on this MeitouClient, and with every switch off they leave the game's values. They run before the engine
/// tests, so the guards' tests of identical answers run with the walker patches in place.
/// </summary>
static class WalkerTests
{
    public static readonly (string Name, Action<Checks> Run)[] All =
    [
        ("walkers: install on this version", c =>
        {
            var log = new List<string>();
            var available = Walkers.Install(new Harmony("tests.walkers"), log.Add);
            c.That(available.BackOff, "back-off installed", Walkers.Missing);
            c.That(available.Recover, "off-mesh recovery installed", Walkers.Missing);
            c.That(available.LongSteps, "long steps installed", Walkers.Missing);
            c.That(available.FloorBand, "floor band installed", Walkers.Missing);
            c.That(Walkers.Missing is null, "nothing left out", Walkers.Missing);
            c.That(Walkers.Install(new Harmony("tests.walkers.again"), log.Add) == available && log.Count == 1, "installed once per process");
            c.That(log[0].StartsWith("walker fixes installed: ") && log[0].Contains("; the 15 methods they look up are as on MeitouClient "),
                "one line: what was installed, and that the code they patch is a checked version's (2.1.1)", log[0]);
        }),
        ("walkers: a fix that keeps failing turns off alone, with a notice (2.3.0)", c =>
        {
            var before = Walkers.Available;
            var want = new WalkerTuning(true, true, true, true);
            c.That(Ui.InForce.WalkerNotice(want, before) is null, "no notice while every fix is there");
            for (int i = 0; i < Walkers.FaultLimit - 1; i++) Walkers.FaultForTests(new InvalidOperationException("made up"));
            c.That(Walkers.Available == before, "two faults: still on");
            Walkers.FaultForTests(new InvalidOperationException("made up"));
            c.That(Walkers.Available == before with { Recover = false }, "three: that fix off, the others on", Walkers.Available.ToString());
            string? notice = Ui.InForce.WalkerNotice(want, Walkers.Available);
            Console.WriteLine("  notice (walker fix): " + notice);
            c.That(notice?.Contains("walker fix off (off-mesh recovery): it does not fit") == true && notice.EndsWith("The rest of the mod runs on."), "the notice", notice);
            c.That(Ui.InForce.WalkerNotice(want with { Recover = false }, Walkers.Available) is null, "no notice for a fix the settings have off");
            Walkers.RestoreForTests(before);
        }),
        ("walkers: off leaves the game's values", c =>
        {
            c.Equal(5f, Walkers.HeightGap(-5f), "the wall height test is the game's |dy| outside an NPC's move");
            c.That(!default(WalkerTuning).Any && default(WalkerTuning).Describe() == "walker fixes off", "the default tuning is off");
            c.That(new WalkerTuning(true, false, false, true).Describe() == "walker fixes: back-off, wall floor band", "described");
            c.That(Walkers.Counters.Faults == 0, "no faults");
        }),
        ("walkers: repeated Provisional answers back off (1.3.1)", c =>
        {
            using var world = new World(new WorldSettings { Seed = 1, Threads = 1 }, new OpenGroundWalkability((_, _) => 0f));
            var provisional = new PathResult([new(0, 0, 0), new(10, 0, 0), new(20, 0, 0)]) { Exact = 1 };
            var full = new PathResult([new(0, 0, 0), new(10, 0, 0), new(20, 0, 0)]);
            c.That(provisional.IsProvisional && !full.IsProvisional, "the answers are what they say");
            float tick = world.TickSeconds;
            long Wait(long seconds) => world.Tick + (long)MathF.Ceiling(seconds / tick);

            void Answer(CharacterCold cold, ref CharacterHot hot, PathResult path, bool inAnswers = true)
            {
                if (inAnswers) Walkers.AnswersPrefix(world);
                Walkers.TakePathPostfix(ref hot, cold, path);
                Walkers.AnswersFinalizer(null);
            }

            Walkers.SetTuning(world, new WalkerTuning(true, false, false, false));
            long before = Walkers.Counters.ProvisionalBackOffs;
            var npc = new CharacterCold();
            var hot = new CharacterHot { Position = new(0, 0, 0), Goal = new(500, 0) };
            Answer(npc, ref hot, provisional);
            c.That(Walkers.BackOffOf(npc) is (0, _, true), "the first Provisional answer is the game's own: no wait", Walkers.BackOffOf(npc)?.ToString());
            Answer(npc, ref hot, provisional);
            c.That(Walkers.BackOffOf(npc) is (1, var n1, true) && n1 == Wait(2), "the second: 2 s", Walkers.BackOffOf(npc)?.ToString());
            Answer(npc, ref hot, provisional);
            Answer(npc, ref hot, provisional);
            c.That(Walkers.BackOffOf(npc) is (3, var n3, _) && n3 == Wait(8), "then 4, then 8 s", Walkers.BackOffOf(npc)?.ToString());
            for (int i = 0; i < 10; i++) Answer(npc, ref hot, provisional);
            c.That(Walkers.BackOffOf(npc) is (_, var n60, _) && n60 == Wait(60), "at most 60 s", Walkers.BackOffOf(npc)?.ToString());
            c.That(Walkers.Counters.ProvisionalBackOffs - before == 13, "counted as Provisional waits (14 answers, the first free)", (Walkers.Counters.ProvisionalBackOffs - before).ToString());
            Answer(npc, ref hot, full);
            c.That(Walkers.BackOffOf(npc) is (0, _, false), "a full path ends the run");

            Answer(npc, ref hot, provisional);
            Answer(npc, ref hot, provisional);
            hot.Position = new(9, 0, 0);
            Answer(npc, ref hot, provisional);
            c.That(Walkers.BackOffOf(npc) is (0, _, true), "a move of more than 8 ends the run (this answer is a first again)", Walkers.BackOffOf(npc)?.ToString());
            Answer(npc, ref hot, provisional);
            hot.Goal = new(-500, 0);
            Answer(npc, ref hot, provisional);
            c.That(Walkers.BackOffOf(npc) is (0, _, true), "another goal ends the run", Walkers.BackOffOf(npc)?.ToString());

            var player = new CharacterCold { IsPlayer = true };
            var phot = new CharacterHot { Goal = new(500, 0) };
            for (int i = 0; i < 4; i++) Answer(player, ref phot, provisional);
            c.That(Walkers.BackOffOf(player) is null, "never a player character");

            var outside = new CharacterCold();
            for (int i = 0; i < 4; i++) Answer(outside, ref hot, provisional, inAnswers: false);
            c.That(Walkers.BackOffOf(outside) is null, "only answers the movement applies (ApplyAnswers)");

            Walkers.SetTuning(world, default);
            var off = new CharacterCold();
            for (int i = 0; i < 4; i++) Answer(off, ref hot, provisional);
            c.That(Walkers.BackOffOf(off) is null, "the switch off: nothing");
            c.That(Walkers.Counters.BackOffFaults == 0, "no faults");
        }),
    ];
}
