#if STS2_0113
global using NaiWa.compat;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Random;

namespace NaiWa.compat;

internal static class NaiWa113Compatibility
{
    // Preserve the existing deterministic input order; the new API shuffles lists.
    internal static void Shuffle<T>(this Rng rng, IList<T> values)
    {
        var shuffled = values.ToList();
        shuffled.UnstableShuffle(rng);
        for (int i = 0; i < values.Count; i++) values[i] = shuffled[i];
    }
}
#endif
