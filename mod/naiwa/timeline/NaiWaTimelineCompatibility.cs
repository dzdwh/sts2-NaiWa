#if !TOOLS
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Screens.Timeline;
using MegaCrit.Sts2.Core.Timeline;

namespace NaiWa.timeline;

// Layout is UI-only. Epoch IDs, requirements and saved unlock states never change.
internal static class NaiWaTimelineLayout
{
    internal readonly record struct Slot(EpochEra Era, int Row);
    private static readonly Dictionary<string, Slot> Preferred = new(StringComparer.Ordinal)
    {
        [NaiWaBirthEpoch.EpochId] = new(EpochEra.Prehistoria0, 1),
        [NaiWaSearchEpoch.EpochId] = new(EpochEra.Seeds0, 2),
        [NaiWaCluesEpoch.EpochId] = new(EpochEra.Seeds3, 3),
        [NaiWaImprisonmentEpoch.EpochId] = new(EpochEra.Blight2, 4),
#if STS2_0113
        [NaiWaSufferingEpoch.EpochId] = new(EpochEra.Flourish2, 3),
        [NaiWaLaughterEpoch.EpochId] = new(EpochEra.Invitation2, 4),
        [NaiWaNightSkyEpoch.EpochId] = new(EpochEra.Invitation4, 4),
        [NaiWaLaughEpoch.EpochId] = new(EpochEra.Invitation7, 3)
#else
        [NaiWaSufferingEpoch.EpochId] = new(EpochEra.Flourish2, 2),
        [NaiWaLaughterEpoch.EpochId] = new(EpochEra.Invitation2, 3),
        [NaiWaNightSkyEpoch.EpochId] = new(EpochEra.Invitation4, 2),
        [NaiWaLaughEpoch.EpochId] = new(EpochEra.Invitation7, 2)
#endif
    };
    private static Dictionary<string, Slot> _positions = new(StringComparer.Ordinal);

    internal static bool TryGet(EpochModel epoch, out Slot slot)
        => _positions.TryGetValue(epoch.Id, out slot);

    internal static Dictionary<string, Slot> Allocate(IEnumerable<Slot> occupiedSlots)
    {
        var occupied = occupiedSlots.ToHashSet();
        var result = new Dictionary<string, Slot>(StringComparer.Ordinal);
        var eras = Enum.GetValues<EpochEra>().OrderBy(e => (int)e).ToArray();
        // Reserve every uncontested preferred slot before moving any contested chapter.
        foreach (var (id, preferred) in Preferred)
            if (occupied.Add(preferred)) result[id] = preferred;
        foreach (var (id, preferred) in Preferred)
        {
            if (result.ContainsKey(id)) continue;
            int preferredIndex = Array.IndexOf(eras, preferred.Era);
            var candidates = eras.OrderBy(e => Math.Abs(Array.IndexOf(eras, e) - preferredIndex))
                .ThenBy(e => (int)e)
                .SelectMany(e => Enumerable.Range(0, 5).OrderBy(row => Math.Abs(row - preferred.Row))
                    .ThenBy(row => row).Select(row => new Slot(e, row)));
            foreach (var slot in candidates)
                if (occupied.Add(slot)) { result[id] = slot; break; }
            // Never invent an unsupported era or a sixth row. Identity matching below
            // still prevents state corruption if another mod occupies every available slot.
            if (!result.ContainsKey(id)) result[id] = preferred;
        }
        return result;
    }

    internal static void Prepare()
    {
        NaiWaTimelineRegistry.EnsureRegistered();
        var occupied = EpochModel.AllEpochIds.Where(id => !Preferred.ContainsKey(id))
            .Select(EpochModel.Get).Select(e => new Slot(e.Era, e.EraPosition)).ToArray();
        _positions = Allocate(occupied);
        foreach (var (id, slot) in _positions)
            if (slot != Preferred[id])
                Log.Info($"[NaiWa.Timeline] Moved {id}: {Preferred[id]} -> {slot} to avoid another epoch.");
    }
}

[HarmonyPatch(typeof(NTimelineScreen), nameof(NTimelineScreen.OnSubmenuOpened))]
public class NaiWaTimelineLayoutPreparePatch
{
    [HarmonyPrefix, HarmonyPriority(Priority.Last)]
    static void Prefix() => NaiWaTimelineLayout.Prepare();
}

[HarmonyPatch]
public class NaiWaTimelineEraCompatibilityPatch
{
    static IEnumerable<MethodBase> TargetMethods()
        => new NaiWaStory().Epochs.Select(e => AccessTools.PropertyGetter(e.GetType(), nameof(EpochModel.Era)));

    [HarmonyPrefix]
    static bool Prefix(EpochModel __instance, ref EpochEra __result)
    {
        if (!NaiWaTimelineLayout.TryGet(__instance, out var slot)) return true;
        __result = slot.Era;
        return false;
    }
}

[HarmonyPatch]
public class NaiWaTimelineRowCompatibilityPatch
{
    static IEnumerable<MethodBase> TargetMethods()
        => new NaiWaStory().Epochs.Select(e => AccessTools.PropertyGetter(e.GetType(), nameof(EpochModel.EraPosition)));

    [HarmonyPrefix]
    static bool Prefix(EpochModel __instance, ref int __result)
    {
        if (!NaiWaTimelineLayout.TryGet(__instance, out var slot)) return true;
        __result = slot.Row;
        return false;
    }
}

// Vanilla restores states by eraPosition, so two different epochs in the same
// column can overwrite each other. Keep its loop/animations but compare IDs.
[HarmonyPatch]
public class NaiWaTimelineStateIdentityPatch
{
    private static readonly Dictionary<string, int> IdentityKeys = new(StringComparer.Ordinal);

    internal static int ModelKey(EpochModel model)
    {
        if (!IdentityKeys.TryGetValue(model.Id, out int key))
            IdentityKeys[model.Id] = key = IdentityKeys.Count;
        return key;
    }

    internal static int SlotKey(NEpochSlot slot) => ModelKey(slot.model);

    static MethodBase TargetMethod()
    {
        var method = AccessTools.Method(typeof(NTimelineScreen), "InitScreen");
        return AccessTools.Method(method.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType, "MoveNext");
    }

    [HarmonyTranspiler]
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var codes = instructions.Select(i => new CodeInstruction(i)).ToList();
        var rowField = AccessTools.Field(typeof(NEpochSlot), nameof(NEpochSlot.eraPosition));
        var rowGetter = AccessTools.PropertyGetter(typeof(EpochModel), nameof(EpochModel.EraPosition));
        if (codes.Count(i => i.LoadsField(rowField)) != 1 || codes.Count(i => i.Calls(rowGetter)) != 1)
        {
            Log.Warn("[NaiWa.Timeline] State identity patch skipped: InitScreen was changed by another patch.");
            return codes;
        }
        foreach (var code in codes)
        {
            if (code.LoadsField(rowField))
            {
                code.opcode = OpCodes.Call;
                code.operand = AccessTools.Method(typeof(NaiWaTimelineStateIdentityPatch), nameof(SlotKey));
            }
            else if (code.Calls(rowGetter))
            {
                code.opcode = OpCodes.Call;
                code.operand = AccessTools.Method(typeof(NaiWaTimelineStateIdentityPatch), nameof(ModelKey));
            }
        }
        return codes;
    }
}
#endif
