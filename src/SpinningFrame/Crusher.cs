using System.Collections;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using static SpinningFrame.Content;
using static SpinningFrame.GameData;

namespace SpinningFrame;

internal static class Crusher
{
    internal static CardData Model, Blueprint;
    internal static DismantleCardAction Extract;
    private const int Capacity = 10;

    internal static void Create(CardData chest, CardData loom)
    {
        Model = Equipment(chest, "08c223be3ca54065b7aebfb01753faad", "FiberCrusher", 1500, "loaded", "empty");
        Inventory(Model, 1000, Card("489036c91a3944b45bf2f9e39a63ee29"), Card("66b81b40ef1c4404687fea957ff064c0"));
        Extract = Button("SF_Extract", 2);
        Extract.ActionName = Text("SF_Extract");
        Extract.NoveltyShared = true;
        Extract.StatModifications = new[] { Value("Stress", -10) };
        Model.DismantleActions.Add(Extract);
        Dismantle(Model, "SF_Dismantle", 2, Drop("HalfLog", 1), Drop("StickLong", 2));

        Blueprint = Plan(loom, "6280cd25cc7342e79161f5c9e4a302f0", "Bp_FiberCrusher", Model,
            Stage(Material("HalfLog", 1), Material("StickLong", 2), Tool("GpTag_Axe")),
            Stage(Material("StickLong", 2), Material("CordFiber", 4)));
        Blueprint.BuildingDaytimeCost = 3;
        Blueprint.BlueprintUnlockSunsCost = 0.5f;
        Blueprint.BlueprintCardConditions = new[] { Absent(Model), Absent(CardNamed("Env_Raft")) };
        Blueprint.StatValues[0].StatCondition.TriggerRange = new Vector2(20, 150);
    }

    // 한꺼번에 끌어도 GetIndexForInventory에서 한 장씩 검사한다. 무게만으로는 껍질을 66개까지 넣을 수 있다.
    [HarmonyPostfix, HarmonyPatch(typeof(InGameCardBase), nameof(InGameCardBase.CanReceiveInInventory))]
    private static void Limit(InGameCardBase __instance, ref bool __result)
    {
        if (__result && Model && __instance.CardModel == Model) __result = __instance.InventoryCount() < Capacity;
    }

    internal static string Description(InGameCardBase card, string state)
    {
        int count = card.InventoryCount();
        string status = state == "empty" ? (string)Text("SF_CrusherEmpty") : string.Format(Text("SF_CrusherLoad"), count, 2 * count);
        return (string)Text("FiberCrusher_" + state) + "\n" + status;
    }

    // 원작은 취소하지 않은 행동만 시간이 다 지난 뒤 ProduceCards까지 진행한다. 자동 저장은 그 뒤다.
    [HarmonyPostfix, HarmonyPatch(typeof(GameManager), "ProduceCards")]
    private static void Finish(GameManager __instance, CardsDropCollection _Collection, InGameCardBase _FromCard, ref IEnumerator __result)
    {
        if (!Model || !_FromCard || _FromCard.CardModel != Model || __instance.RootAction != Extract || _Collection != null || EndgameMenu.IsGameOver) return;
        var inputs = _FromCard.CardsInInventory.Where(slot => slot != null && slot.MainCard)
            .SelectMany(slot => slot.AllCards).Where(card => card && !card.Destroyed && Model.InventoryFilter.AcceptedCards.Contains(card.CardModel))
            .Take(Capacity).ToArray();
        if (inputs.Length != 0) __result = Machine.Exchange(__instance, _FromCard, inputs, Fibers, inputs.Length * 2, 0);
    }
}
