#if !TOOLS
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using NaiWa.cards;

namespace NaiWa.scripts;

// CombatSolver enumerates every upgrade while capturing display names. Wang Ri's
// unlimited gameplay upgrades must not turn that finite UI cache into an endless loop.
internal static class NaiWaCombatSolverCompatibility
{
    private const string SolverTypeName = "CombatSolver.SolverDisplayNames";
    private const string HarmonyId = "naiwa.compat.combat_solver_names";
    private static readonly object Gate = new();
    private static readonly HashSet<Assembly> PatchedAssemblies = new();
    private static bool _subscribed;

    internal static void Install()
    {
        lock (Gate)
        {
            if (!_subscribed)
            {
                AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
                _subscribed = true;
            }
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) TryInstall(assembly);
        }
    }

    private static void OnAssemblyLoad(object? sender, AssemblyLoadEventArgs args) => TryInstall(args.LoadedAssembly);

    private static void TryInstall(Assembly assembly)
    {
        if (!assembly.GetName().Name!.StartsWith("CombatSolver", StringComparison.Ordinal)) return;
        lock (Gate)
        {
            if (PatchedAssemblies.Contains(assembly)) return;
            try
            {
                var type = assembly.GetType(SolverTypeName, throwOnError: false);
                if (type == null) return;
                const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
                var capture = type.GetMethod("CaptureCardTitles", flags, null,
                    new[] { typeof(IDictionary<(string, int), string>), typeof(CardModel), typeof(bool) }, null);
                if (capture == null)
                {
                    Log.Warn("[NaiWa] CombatSolver name-cache compatibility skipped: unsupported CaptureCardTitles signature.");
                    return;
                }
                var harmony = new Harmony(HarmonyId);
                harmony.Patch(capture, prefix: new HarmonyMethod(typeof(NaiWaCombatSolverCompatibility), nameof(CaptureCardTitlesPrefix)));
                var lookup = type.GetMethod("Card", flags, null, new[] { typeof(string), typeof(int) }, null);
                if (lookup != null)
                    harmony.Patch(lookup, postfix: new HarmonyMethod(typeof(NaiWaCombatSolverCompatibility), nameof(CardNamePostfix)));
                PatchedAssemblies.Add(assembly);
                Log.Info("[NaiWa] CombatSolver Wang Ri name cache is bounded; gameplay upgrades remain unlimited.");
            }
            catch (Exception exception)
            {
                Log.Warn($"[NaiWa] CombatSolver name-cache compatibility failed: {exception.Message}");
            }
        }
    }

    private static bool CaptureCardTitlesPrefix(IDictionary<(string Id, int Upgrade), string> __0, CardModel __1, bool __2)
    {
        if (__1 is not NaiWaWangRi) return true;
        string title = __1.TitleLocString.GetFormattedText();
        int level = __1.CurrentUpgradeLevel;
        Add(0);
        Add(level);
        if (level < int.MaxValue) Add(level + 1);
        return false;

        void Add(int upgrade)
        {
            var key = (__1.Id.Entry, upgrade);
            if (__2 || !__0.ContainsKey(key)) __0[key] = NaiWaWangRi.FormatTitle(title, upgrade);
        }
    }

    private static void CardNamePostfix(string __0, int __1, ref string __result)
    {
        if (__0 != "NAI_WA_WANG_RI" || __result != __0) return;
        string title = ModelDb.Card<NaiWaWangRi>().TitleLocString.GetFormattedText();
        __result = NaiWaWangRi.FormatTitle(title, __1);
    }

}
#endif
