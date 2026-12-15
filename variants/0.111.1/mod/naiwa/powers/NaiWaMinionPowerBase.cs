using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using NaiWa.minions;

namespace NaiWa.powers;

/// <summary>
/// 随从 Power 基类：沿用瓦皮和奥斯提的死亡处理，让随从死亡后尸体留场可复活。
/// 缺了这些，死亡时 KillWithoutCheckingWinCondition 会销毁 NCreature 节点并把宠物移出 _pets，
/// 之后再怎么 Heal 都只是改数据，屏幕上永远没有随从。
///
/// 承伤优先级：奶蛋优先，其余随从后召唤先挡。
/// </summary>
public abstract class NaiWaMinionPowerBase : PowerModel
{
    /// <summary>
    /// 触发一次该随从的每回合效果（奶脚"触发所有随从的效果各1次"调用）。
    /// 奶鲸未重写此方法：吞随从不属于可被触发的每回合效果。
    /// </summary>
    public virtual Task TriggerTurnEffect(PlayerChoiceContext ctx, Player owner) => Task.CompletedTask;

    /// <summary>
    /// 当前承伤的随从：奶蛋活着时是奶蛋，否则是召唤序最大（最后召唤）的存活随从。
    /// 与 ModifyUnblockedDamageTarget 的判定规则一致，死生契阔用它选目标。
    /// </summary>
    public static Creature? GetCurrentTank(Player player)
    {
        var allies = player?.Creature?.CombatState?.Allies;
        if (allies == null) return null;
        Creature? tank = null;
        int highestOrder = int.MinValue;
        foreach (var ally in allies)
        {
            if (!ally.IsAlive || ally.PetOwner != player || ally.Monster is not MinionModel minion)
                continue;
            if (minion is NaiWaEggMinion)
                return ally;
            if (minion.SummonOrder <= highestOrder)
                continue;
            tank = ally;
            highestOrder = minion.SummonOrder;
        }
        return tank;
    }

    /// <summary>否决"死亡后从战斗移除"：尸体节点留场（死亡动画 shouldRemove=false），宠物保留在 _pets。</summary>
    public override bool ShouldCreatureBeRemovedFromCombatAfterDeath(Creature creature)
        => creature != base.Owner;

    /// <summary>Power 不随 Owner 死亡移除，否则复活后第二次死亡没人否决移除。</summary>
    public override bool ShouldPowerBeRemovedAfterOwnerDeath() => false;

    /// <summary>死亡状态下不接受新 Power（官方注释：so Osty won't receive powers while it is dead）。</summary>
    public override bool ShouldAllowHitting(Creature creature) => creature.IsAlive;

    /// <summary>
    /// 替主人挡格挡结算后剩余的攻击伤害。使用和死生契阔相同的随从优先级。
    /// </summary>
    public override Creature ModifyUnblockedDamageTarget(Creature target, decimal damage, ValueProp props, Creature? dealer)
    {
        var owner = Owner;
        var player = owner?.PetOwner;
        if (owner == null || player == null || owner.IsDead || target != player.Creature || !props.IsPoweredAttack())
            return target;
        return GetCurrentTank(player) == owner ? owner : target;
    }

    [HarmonyPatch(typeof(CombatManager), nameof(CombatManager.HandlePlayerDeath))]
    private static class PlayerDeathMinionCleanup
    {
        static void Postfix(Player player, ref Task __result)
        {
            __result = FinishPlayerDeath(__result, player);
        }

        private static async Task FinishPlayerDeath(Task original, Player player)
        {
            var combat = player.Creature.CombatState;
            await original;
            if (combat == null || player.Creature.CombatState != combat || player.Creature.IsAlive)
                return;

            // 先让奶鲸放出吞下的随从，再按登记顺序清理；原版宠物由原版管理。
            var minions = player.PlayerCombatState?.Pets
                .Where(pet => pet.IsAlive && pet.Monster is MinionModel)
                .OrderByDescending(pet => pet.Monster is NaiWaJingMinion)
                .ToArray();
            if (minions == null)
                return;
            foreach (var minion in minions)
            {
                if (minion.IsAlive && minion.CombatState == combat)
                    await CreatureCmd.Kill(minion);
            }
        }
    }
}
