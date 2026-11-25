using System;
using System.Linq;
using ProjectLC.Battle;

// Run via: unity command script run --file AgentScripts/BattleTargetingChecks.cs --entry BattleTargetingChecks.Rules
public static class BattleTargetingChecks
{
    static int assertions;
    static void Check(bool value, string description)
    {
        if (!value) throw new InvalidOperationException(description);
        assertions++;
    }
    static int[] Sample(BattleState state, int turns)
    {
        foreach (var enemy in state.Enemies) enemy.Attack = 0;
        var counts = new int[state.Heroes.Length];
        for (int turn = 0; turn < turns; turn++)
        {
            state.EndTurn();
            foreach (var enemy in state.Enemies)
            {
                Check(state.Heroes[enemy.Target].IsAlive, "Only living heroes receive intents.");
                counts[enemy.Target]++;
            }
        }
        return counts;
    }
    static void Distribution(int[] counts, params double[] expected)
    {
        double total = counts.Sum();
        for (int i = 0; i < counts.Length; i++)
            Check(Math.Abs(counts[i] / total - expected[i]) < .02, "Target frequency follows threat at slot " + i);
    }
    public static object Rules()
    {
        assertions = 0;
        Check(BattleSetup.Characters.All(c => c.Threat == (c.Role == BattleRole.Tank ? 150 : 100)), "Both tanks get a modest threat bonus.");
        var state = new BattleState(731);
        Check(state.Heroes.Select(h => h.Threat).SequenceEqual(new[] { 150, 100, 100 }), "Character threat is copied into battle.");
        var standard = Sample(state, 10000);
        Distribution(standard, 3.0 / 7, 2.0 / 7, 2.0 / 7);

        var loadout = new BattleLoadout(); loadout.MoveMember(0, 2);
        var reordered = Sample(new BattleState(732, loadout), 10000);
        Distribution(reordered, 2.0 / 7, 2.0 / 7, 3.0 / 7);
        loadout = new BattleLoadout(); loadout.ReplaceMember(0, "bram"); loadout.ReplaceMember(2, "kael");
        Distribution(Sample(new BattleState(733, loadout), 10000), .375, .25, .375);
        loadout = new BattleLoadout(); loadout.ReplaceMember(0, "iris");
        Distribution(Sample(new BattleState(734, loadout), 10000), 1.0 / 3, 1.0 / 3, 1.0 / 3);

        state = new BattleState(735); state.Heroes[0].Health = 0;
        Distribution(Sample(state, 5000), 0, .5, .5);
        state.Heroes[1].Health = 0;
        Check(Sample(state, 20)[2] == 40, "The last surviving hero always receives single-target attacks.");
        state = new BattleState(736); state.Heroes[1].Threat = 300;
        Distribution(Sample(state, 10000), 150.0 / 550, 300.0 / 550, 100.0 / 550);

        // Repeated forecasts must neither reroll announced targets nor consume battle RNG.
        var left = new BattleState(737); var right = new BattleState(737);
        foreach (var enemy in left.Enemies.Concat(right.Enemies)) enemy.Attack = 0;
        for (int turn = 0; turn < 40; turn++)
        {
            new BattleForecast(left, Array.Empty<QueuedCard>());
            Check(left.Enemies.Select(e => e.Target).SequenceEqual(right.Enemies.Select(e => e.Target)), "Seeded intents survive preview rendering.");
            left.EndTurn(); right.EndTurn();
            Check(left.Hands.SelectMany(h => h).SequenceEqual(right.Hands.SelectMany(h => h)), "Preview leaves the seeded deck RNG unchanged.");
        }

        // A lethal earlier attack forces later enemies to choose again from the living party.
        state = new BattleState(738);
        var fallback = new int[3];
        for (int sample = 0; sample < 5000; sample++)
        {
            foreach (var hero in state.Heroes) { hero.Health = 100; hero.Counter = 0; }
            state.Heroes[2].Health = 1;
            foreach (var enemy in state.Enemies) { enemy.Target = 2; enemy.Attack = 1; }
            state.EndTurn();
            var attacks = state.DrainActions().Where(a => a.EnemyActor).ToArray();
            Check(attacks.Length == 2 && attacks[0].TargetIndex == 2 && attacks[1].TargetIndex != 2, "Announced attacks stay fixed until their target falls.");
            fallback[attacks[1].TargetIndex]++;
        }
        Distribution(fallback, .6, .4, 0);

        state = new BattleState(739);
        state.Enemies[0].AttacksAll = true; state.Enemies[0].Attack = 10; state.Enemies[1].Health = 0;
        state.EndTurn();
        var area = state.DrainActions().Where(a => a.EnemyActor).ToArray();
        Check(area.Length == 3 && area.Select(a => a.TargetIndex).Distinct().Count() == 3 && area.All(a => a.Damage == 7), "Area attacks still hit every living hero at the original damage.");
        return new { suite = "Threat weighted targeting", passed = assertions, standard, reordered, fallback };
    }
}
