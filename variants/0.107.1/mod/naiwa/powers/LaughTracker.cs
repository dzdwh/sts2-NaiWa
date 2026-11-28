using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using NaiWa.powers;

namespace NaiWa;

/// <summary>
/// Tracks laugh events per combat.
/// - Global counter for cards like 呐喊 ("每有一个生物大笑一次")
/// - Per-player flag for cards like 断臂奶龙 ("如果你大笑过")
/// </summary>
public static class LaughTracker
{
    private static readonly HashSet<Player> _laughedThisTurn = new();

    public static async Task RecordLaugh(PlayerChoiceContext context, Creature creature)
    {
        var combat = creature.CombatState;
        if (combat == null) return;
        decimal nextCount = GetLaughCount(combat) + 1m;
        // Store the shared count on player creatures, not on disposable enemies/pets.
        // Power amounts participate in battle saves and deterministic multiplayer state.
        foreach (var playerCreature in combat.PlayerCreatures.ToList())
        {
            if (!playerCreature.CanReceivePowers) continue;
            decimal current = playerCreature.GetPower<NaiWaLaughCountPower>()?.Amount ?? 0m;
            await PowerCmd.Apply<NaiWaLaughCountPower>(context, playerCreature,
                nextCount - current, null, null, silent: true);
        }
    }

    /// <summary>Record that a specific player laughed this turn.</summary>
    public static void RecordPlayerLaugh(Player player)
    {
        if (player != null) _laughedThisTurn.Add(player);
    }

    /// <summary>Has this player laughed this turn?</summary>
    public static bool HasPlayerLaughedThisTurn(Player player)
    {
        return _laughedThisTurn.Contains(player);
    }

    public static decimal GetLaughCount(ICombatState? combat)
        => combat?.PlayerCreatures.Select(c => c.GetPower<NaiWaLaughCountPower>()?.Amount ?? 0m)
            .DefaultIfEmpty(0m).Max() ?? 0m;

    public static void ClearCombat()
    {
        _laughedThisTurn.Clear();
    }

    public static void ClearForNewCombat()
    {
        _laughedThisTurn.Clear();
    }

    /// <summary>Reset per-player laugh flags at turn start.</summary>
    public static void ClearTurn()
    {
        _laughedThisTurn.Clear();
    }
}
