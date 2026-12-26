using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using static SpinningFrame.Content;
using static SpinningFrame.GameData;

namespace SpinningFrame;

internal static class Reservoir
{
    private readonly struct Pool
    {
        internal readonly InGameCardBase Live;
        internal readonly InventoryCardSaveData Saved;
        internal Pool(InGameCardBase live, InventoryCardSaveData saved) { Live = live; Saved = saved; }
        internal float Amount => Live ? (Live.ContainedLiquid ? Live.ContainedLiquid.CurrentLiquidQuantity : 0)
            : Saved.LiquidContained?.LiquidQuantity ?? 0;
    }

    private static bool IsReservoir(string id) => id == "536f722edbb5e9e4b959b1f3ad25f648" ||
        id == "77dec6b416715ba4f8df2d8a572c6194" || id == "2f192e17e83f35a45a55e7030efca7c5";

    private static IEnumerable<Pool> Outside(GameManager gm)
    {
        if (!gm || !gm.CurrentEnvironment) yield break;
        var outside = gm.PrevEnvironment;
        // 진흙 오두막 폐허는 독립된 집이 아니며 출구가 비밀 계곡으로 고정돼 있다.
        if (gm.CurrentEnvironment.UniqueID == "c7dc103490b8ef447a15b76e7245acd7")
            outside = UniqueIDScriptable.GetFromID<CardData>("2d8ea9be839f54e40a5310ebc276e274");
        else if (!gm.CurrentEnvironment.InstancedEnvironment) yield break;
        else if (gm.IsCatchingUp)
        {
            // 집을 비운 동안의 계산이 끝나야 PrevEnvironment가 바뀐다. 그 전에는 집의 저장 키를 쓴다.
            var key = gm.LocalCountersEnv?.DictionaryKey;
            if (string.IsNullOrEmpty(key)) yield break;
            var parts = UniqueIDScriptable.RemoveNamesFromComplexID(key).Split('_', '=');
            if (parts.Length < 2 || parts[0] != gm.CurrentEnvironment.UniqueID) yield break;
            outside = UniqueIDScriptable.GetFromID<CardData>(parts[1]);
        }
        if (!outside || outside.InstancedEnvironment) yield break;

        // 원작 집수지 세 종류는 AlwaysUpdate라 집에 들어와도 비를 받고 관개에 물을 쓴다.
        bool live = false;
        foreach (var card in gm.LocationCards)
        {
            if (!card || card.Destroyed || card.IsPinned || card.Environment != outside || !card.CardModel || !IsReservoir(card.CardModel.UniqueID)) continue;
            live = true;
            yield return new Pool(card, null);
        }
        // 실시간 카드가 없을 때만 지역에 저장된 집수지를 살핀다.
        if (live || !gm.EnvironmentsData.TryGetValue(outside.EnvironmentDictionaryKey(null, 0), out var data) || data?.AllInventoryCards == null)
            yield break;
        foreach (var card in data.AllInventoryCards)
            if (card != null && !card.IsPinned && IsReservoir(UniqueIDScriptable.LoadID(card.CardID)))
                yield return new Pool(null, card);
    }

    internal static bool Exists(GameManager gm) => Outside(gm).Any();

    // 두 곳의 잔량을 합쳐서 한 번 돌릴 수는 없다.
    internal static float Water(GameManager gm)
    {
        float remaining = 0;
        foreach (var card in Outside(gm))
        {
            float amount = card.Amount;
            if (amount >= Drives.WaterPerTick) return amount;
            remaining = Mathf.Max(remaining, amount);
        }
        return remaining;
    }

    internal static bool Take(GameManager gm, float amount) => TryTake(gm, amount, out _);

    internal static bool TryTake(GameManager gm, float amount, out CoroutineController emptying)
    {
        emptying = null;
        if (!(amount > 0)) return false;
        foreach (var pool in Outside(gm))
        {
            if (pool.Amount < amount) continue;
            if (pool.Live)
            {
                var liquid = pool.Live.ContainedLiquid;
                // ModifyDurability는 첫 MoveNext 안에서 수량과 무게를 바꾼다.
                gm.StartCoroutineEx(liquid.ModifyDurability(DurabilitiesTypes.Liquid, -amount, false), out _);
                if (liquid.LiquidEmpty) emptying = Machine.Consume(gm, liquid);
            }
            else
            {
                pool.Saved.LiquidContained.LiquidQuantity -= amount;
                if (pool.Saved.LiquidContained.LiquidQuantity == 0) pool.Saved.LiquidContained = null;
            }
            return true;
        }
        return false;
    }
}

internal static class Drives
{
    internal const float WaterPerTick = 40f;

    [HarmonyPostfix, HarmonyPatch(typeof(InGameCardBase), nameof(InGameCardBase.CanReceiveInInventory))]
    private static void OneAnimal(InGameCardBase __instance, ref bool __result)
    {
        if (__result && AnimalDrive && __instance.CardModel == AnimalDrive && __instance.HasInventoryContent) __result = false;
    }

    // 묶음 행동은 첫 장에서만 내구도 조건을 검사한다. 95%를 넘긴 뒤 남은 여물은 소비하지 않는다.
    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.PerformCardOnCardActionStack))]
    private static bool LimitFeed(CardOnCardAction _Action, ref List<InGameCardBase> _GivenCards, InGameCardBase _ReceivingCard)
    {
        if (!AnimalDrive || !_ReceivingCard || _ReceivingCard.CardModel != AnimalDrive || !AnimalDrive.CardInteractions.Contains(_Action)) return true;
        if (!_Action.RequiredReceivingDurabilities.CheckDurabilities(_ReceivingCard)) return false;
        float amount = _Action.ReceivingCardChanges.FuelChange.x;
        if (amount > 0 && _GivenCards.Count > 1)
        {
            int limit = 1 + Mathf.FloorToInt((AnimalDrive.FuelCapacity.Max * 0.95f - _ReceivingCard.CurrentFuel) / amount);
            if (_GivenCards.Count > limit) _GivenCards = _GivenCards.GetRange(0, Mathf.Max(limit, 1));
        }
        return true;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(BlueprintConstructionPopup), "OnBuildAction")]
    private static bool CanBuild(BlueprintConstructionPopup __instance)
    {
        var card = __instance.CurrentCard;
        if (!card || !WaterPlan || (card.CardModel != WaterPlan && card.CardModel != AnimalPlan)) return true;
        var gm = GameManager.Instance;
        return Machine.Find(gm, Frame) && !Machine.Find(gm, AnimalDrive) && !Machine.Find(gm, WaterDrive)
            && (card.CardModel != WaterPlan || Reservoir.Exists(gm));
    }

    [HarmonyPrefix, HarmonyPatch(typeof(ExplorationPopup), "SetupImprovements")]
    private static void ResetRemovedDrives(ExplorationPopup __instance)
    {
        var house = __instance.ExplorationCard;
        if (!AnimalPlan || !house || !house.CardModel || !house.CardModel.HasImprovement(AnimalPlan) || GameManager.PerformingAction) return;
        var gm = GameManager.Instance;
        if (!gm || gm.EnvironmentTransition) return;
        foreach (var plan in gm.ImprovementCards)
        {
            if (!plan || plan.Destroyed || plan.InBackground || !plan.BlueprintComplete) continue;
            if ((plan.CardModel == AnimalPlan && !Machine.Find(gm, AnimalDrive)) ||
                (plan.CardModel == WaterPlan && !Machine.Find(gm, WaterDrive)))
                plan.SetBlueprintStage(0, false);
        }
    }

    internal static InGameCardBase Animal(InGameCardBase drive, int catchup)
    {
        foreach (var slot in drive.CardsInInventory)
        {
            var animal = slot?.MainCard;
            if (Machine.Available(animal, catchup) && AnimalDrive.InventoryFilter.AcceptedCards.Contains(animal.CardModel))
                return animal;
        }
        return null;
    }

    internal static void Feed(InGameCardBase drive, InGameCardBase animal)
    {
        Refill(ref drive.CurrentFuel, ref animal.CurrentSpoilage, animal.CardModel.SpoilageTime.Max);
        Refill(ref drive.CurrentUsageDurability, ref animal.CurrentUsageDurability, animal.CardModel.UsageDurability.Max);
    }

    private static void Refill(ref float supply, ref float current, float max)
    {
        float used = Mathf.Min(2f, Mathf.Min(supply, max - current));
        if (used <= 0) return;
        current += used;
        supply -= used;
    }

    private static bool Rested(InGameCardBase animal) => animal && animal.CurrentSpoilagePercent > 0.25f && animal.CurrentUsagePercent > 0.25f;

    internal static float Work(GameManager gm, InGameCardBase gin, InGameCardBase animal, InGameCardBase wheel, out CoroutineController emptying)
    {
        emptying = null;
        float work = 0;
        if (gin && gin.CurrentSpecial1 > 0 && Rested(animal))
        {
            animal.CurrentSpoilage--;
            animal.CurrentUsageDurability--;
            work += 0.25f;
        }
        if (wheel && wheel.CurrentSpecial1 > 0 && Reservoir.TryTake(gm, WaterPerTick, out emptying)) work += 0.5f;
        return work;
    }

    internal static string StopReason(GameManager gm, InGameCardBase drive, out float water)
    {
        var frame = Machine.Find(gm, Frame);
        string reason = null;
        water = 0;
        if (!frame) reason = "SF_NoFrame";
        else if (!Machine.CanSpin(frame)) reason = "SF_Minimum";
        else if (drive.CardModel == AnimalDrive)
        {
            var animal = Animal(drive, 0);
            if (!animal) reason = "SF_NoAnimal";
            else if (!Rested(animal)) reason = "SF_Tired";
        }
        else if (!Reservoir.Exists(gm)) reason = "SF_NoReservoir";
        else if ((water = Reservoir.Water(gm)) < WaterPerTick) reason = "SF_NotEnoughWater";
        return reason;
    }

    internal static string Status(GameManager gm, InGameCardBase drive, bool title)
    {
        if (title && drive.CurrentSpecial1 <= 0) return Text("SF_OffState");
        var reason = StopReason(gm, drive, out float water);
        if (title) return Text(reason == null ? "SF_Running" : "SF_Stopped");
        if (reason != null) return Text(reason);
        if (drive.CardModel == WaterDrive) return string.Format(Text("SF_WaterLeft"), Mathf.FloorToInt(water));
        return Text(drive.CurrentSpecial1 > 0 ? "SF_Working" : "SF_Ready");
    }
}
