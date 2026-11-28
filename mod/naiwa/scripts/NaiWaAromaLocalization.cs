#if !TOOLS
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;

namespace NaiWa.scripts;

// Vanilla AromaOfChaos reads this character-specific key after Maintain Control.
// A missing-only fallback also repairs existing PCKs without replacing translations.
[HarmonyPatch(typeof(LocManager), nameof(LocManager.GetTable))]
public class NaiWaAromaLocalization
{
    internal const string PrincipleKey = "NAI_WA.aromaPrinciple";

    internal static void FillMissing(LocTable table, string language)
    {
        if (table.HasEntry(PrincipleKey)) return;
        string text = language == "zhs" ? "无论发生什么，都要笑起来。"
            : language == "zht" ? "無論發生什麼，都要笑起來。"
            : "No matter what happens, keep laughing.";
        table.MergeWith(new Dictionary<string, string> { [PrincipleKey] = text });
    }

    [HarmonyPostfix]
    static void Postfix(LocManager __instance, string name, LocTable __result)
    {
        if (name == "characters") FillMissing(__result, __instance.Language);
        if (name == "powers")
        {
            const string prefix = "NAI_WA_LAUGH_COUNT_POWER";
            var missing = new Dictionary<string, string>();
            if (!__result.HasEntry(prefix + ".title"))
                missing[prefix + ".title"] = "Laugh Count";
            if (!__result.HasEntry(prefix + ".description"))
                missing[prefix + ".description"] = "Number of laughs this combat.";
            if (missing.Count > 0) __result.MergeWith(missing);
        }
    }
}
#endif
