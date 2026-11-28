using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace NaiWa.cards;

/// <summary>
/// 往日：前五次升级降低基础费用，之后每次升级提高伤害。
/// </summary>
public sealed class NaiWaWangRi : CardModel
{
    private const int StartingEnergy = 5;
    private const decimal StartingDamage = 63m;
    private const decimal DamagePerUpgrade = 12m;

    public override int MaxUpgradeLevel => int.MaxValue;

    public override string Title => FormatTitle(TitleLocString.GetFormattedText(), CurrentUpgradeLevel);

    internal static string FormatTitle(string title, int level) => level > 0 ? $"{title}+{level}" : title;

    protected override IEnumerable<DynamicVar> CanonicalVars => new DynamicVar[]
    {
        new DamageVar(StartingDamage, ValueProp.Move),
    };

    public override string PortraitPath =>
        "res://images/card_portraits/nai_wa/nai_wa_wang_ri.png";

    public NaiWaWangRi() : base(StartingEnergy, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy) { }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        // CardModel 先递增等级，再调用 OnUpgrade。
        int level = CurrentUpgradeLevel;
        int energyChange = EnergyReductionAt(level - 1) - EnergyReductionAt(level);
        decimal damageChange = BonusDamageAt(level) - BonusDamageAt(level - 1);
        if (energyChange != 0) EnergyCost.UpgradeBy(energyChange);
        if (damageChange != 0) DynamicVars.Damage.UpgradeValueBy(damageChange);
    }

    protected override void AfterDowngraded()
    {
        // 降级补丁保留剩余等级；原版此时已重置数值，附魔/异变尚未重新应用。
        EnergyCost.UpgradeBy(-EnergyReductionAt(CurrentUpgradeLevel));
        DynamicVars.Damage.BaseValue += BonusDamageAt(CurrentUpgradeLevel);
        FinalizeUpgradeInternal();
    }

    private static int EnergyReductionAt(int level) => Math.Min(level, StartingEnergy);

    private static decimal BonusDamageAt(int level) => Math.Max(level - StartingEnergy, 0) * DamagePerUpgrade;
}
