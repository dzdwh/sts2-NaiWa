using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;

namespace NaiWa.powers;

/// <summary>Hidden battle-save counter. Keep the visible laugh keyword model unchanged.</summary>
public sealed class NaiWaLaughCountPower : PowerModel
{
    public override PowerType Type => PowerType.None;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
}
