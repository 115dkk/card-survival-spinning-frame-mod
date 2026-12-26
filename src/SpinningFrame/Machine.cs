using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using static SpinningFrame.Content;
using static SpinningFrame.GameData;

namespace SpinningFrame;

internal sealed class Recipe
{
    internal readonly CardData Product;
    internal readonly int Needed, Yield;
    internal readonly float Ticks;
    internal readonly DismantleCardAction Select;

    internal Recipe(string name, int needed, int yield, float ticks)
    {
        Product = CardNamed(name);
        Needed = needed;
        Yield = yield;
        Ticks = ticks;
        Select = Button("SF_Select_" + name);
    }
}

internal static class Machine
{
    internal const int MinimumLoad = 15;
    private static readonly MethodInfo Remove = AccessTools.Method(typeof(GameManager), "RemoveCard");
    private static readonly object Standard = Remove.GetParameters()[3].DefaultValue;
    private static readonly MethodInfo Add = AccessTools.GetDeclaredMethods(typeof(GameManager))
        .Single(m => m.Name == "AddCard" && m.GetParameters().Length == 21 && m.GetParameters()[1].ParameterType == typeof(SlotInfo));
    private static readonly MethodInfo SetupActions = AccessTools.DeclaredMethod(typeof(InspectionPopup), "SetupActions");

    internal static bool Available(InGameCardBase card, int catchup) =>
        card && card.CardModel && !card.Destroyed && !card.IsPinned && !card.InBackground && !card.MarkedAsBlueprintIngredient &&
        (catchup == 0 || (!card.IndependentFromEnv && catchup > card.CreatedInSaveDataTick));

    internal static InGameCardBase Find(GameManager gm, CardData model, int catchup = 0)
    {
        if (gm && model)
            foreach (var card in gm.LocationCards)
                if (card && card.CardModel == model && Available(card, catchup)) return card;
        return null;
    }

    private static bool IsMachine(InGameCardBase card) => card && Frame && card.CardModel &&
        (card.CardModel == Frame || card.CardModel == AnimalDrive || card.CardModel == WaterDrive || card.CardModel == Crusher.Model);

    internal static Recipe Selected(InGameCardBase frame) => Recipes[Mathf.Clamp((int)frame.CurrentSpecial1, 0, Recipes.Length - 1)];

    private static IEnumerable<InGameCardBase> Materials(InGameCardBase frame, int catchup)
    {
        foreach (var slot in frame.CardsInInventory)
        {
            if (slot?.CardModel != Fibers) continue;
            foreach (var fiber in slot.AllCards)
                if (Available(fiber, catchup) && fiber.CardModel == Fibers) yield return fiber;
        }
    }

    internal static int FiberCount(InGameCardBase frame, int catchup = 0)
    {
        int count = 0;
        foreach (var slot in frame.CardsInInventory)
        {
            if (slot?.CardModel != Fibers) continue;
            foreach (var fiber in slot.AllCards)
                if (Available(fiber, catchup) && fiber.CardModel == Fibers) count++;
        }
        return count;
    }
    internal static bool CanSpin(InGameCardBase frame) => HasLoad(frame, FiberCount(frame));

    private static bool HasLoad(InGameCardBase frame, int count) =>
        count >= Selected(frame).Needed && (frame.CurrentSpecial3 > 0 || count >= MinimumLoad);

    internal static void AfterAction(ActionReport report)
    {
        if (!Frame || !report.FromCard) return;
        if (report.FromCard == Frame || report.FromCard == AnimalDrive || report.FromCard == WaterDrive || report.FromCard == Crusher.Model)
            RefreshAll(GameManager.Instance);
        // 취소한 틱에도 생산은 끝나지만 원작은 그 틱의 능력치 적용 직전에 중단한다.
        if (Manual != null && report.Action == Manual && report.Cancelled && report.EndedActionTick > report.StartedActionTick)
            GameManager.Instance.ApplyStatModifier(Manual.StatModifications[0], StatModification.Permanent, Manual.ActionName, null);
    }

    internal static int ManualTicks(InGameCardBase frame)
    {
        var recipe = Selected(frame);
        int batches = FiberCount(frame) / recipe.Needed;
        return Mathf.Clamp(Mathf.CeilToInt(batches * recipe.Ticks - frame.CurrentSpecial2), 1, 32);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(CardAction), nameof(CardAction.CollectActionModifiers))]
    private static void Modifiers(CardAction __instance, InGameCardBase _ReceivingCard)
    {
        if (!_ReceivingCard) return;
        if (__instance == Manual && _ReceivingCard.CardModel == Frame)
        {
            __instance.TotalDaytimeCost = ManualTicks(_ReceivingCard);
            if (!CanSpin(_ReceivingCard)) __instance.ActionBlockedMessage = Text("SF_Minimum");
        }
        else if (__instance == Crusher.Extract && _ReceivingCard.CardModel == Crusher.Model)
            __instance.TotalDaytimeCost = 2;
        // 짓기와 공사 취소 중 짓기에만 BuildingCardConditions 배열을 대입한다.
        else if (WaterPlan && _ReceivingCard.CardModel == WaterPlan &&
                 __instance.RequiredCardsOnBoard == WaterPlan.BuildingCardConditions && !Reservoir.Exists(GameManager.Instance))
            __instance.ActionBlockedMessage = Text("SF_NoReservoir");
    }

    [HarmonyPostfix, HarmonyPatch(typeof(DismantleCardAction), nameof(DismantleCardAction.CanAppear))]
    private static void Visible(DismantleCardAction __instance, InGameCardBase _Card, ref bool __result)
    {
        if (!__result || !IsMachine(_Card)) return;
        if (_Card.CardModel == Frame)
        {
            // 버튼이 많아 다 보이지 않는다. 섬유가 있으면 돌리기만, 비었으면 분해하기만 내놓는다.
            if (__instance == Selected(_Card).Select ||
                __instance.ActionName.LocalizationKey == (_Card.HasInventoryContent ? "SF_Dismantle" : "SF_Manual")) __result = false;
        }
        else if (_Card.CardModel == Crusher.Model)
        {
            if (__instance == Crusher.Extract) __result = _Card.HasInventoryContent;
        }
        else if (__instance.ActionName.LocalizationKey == (_Card.CurrentSpecial1 > 0 ? "SF_On" : "SF_Off")) __result = false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.PerformAction))]
    private static bool Controls(CardAction _Action, InGameCardBase _ReceivingCard)
    {
        var card = _ReceivingCard;
        if (!IsMachine(card)) return true;
        if (card.CardModel == Crusher.Model) return _Action != Crusher.Extract || card.HasInventoryContent;
        if (_Action == Manual) return CanSpin(card);
        if (card.CardModel == Frame)
        {
            int index = Array.FindIndex(Recipes, recipe => recipe.Select == _Action);
            if (index < 0) return true;
            if (card.CurrentSpecial1 == index) return false;
            card.CurrentSpecial1 = index;
            card.CurrentSpecial2 = 0;
            card.CurrentSpecial3 = 0;
        }
        else
        {
            if (_Action.ActionName.LocalizationKey == "SF_On") card.CurrentSpecial1 = 1;
            else if (_Action.ActionName.LocalizationKey == "SF_Off") card.CurrentSpecial1 = 0;
            else return true;
        }
        Refresh(card);
        if (card.CardModel == Frame) RefreshDrives(GameManager.Instance);
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.PerformActionAsEnumerator))]
    private static bool ControlsAsEnumerator(CardAction _Action, InGameCardBase _ReceivingCard, ref IEnumerator __result)
    {
        if (Controls(_Action, _ReceivingCard)) return true;
        __result = Array.Empty<object>().GetEnumerator();
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GameManager), "ApplyRates")]
    private static void AfterRates(GameManager __instance, int _TimePoints, int _CatchupTick, ref IEnumerator __result)
    {
        if (Frame) __result = WithProduction(__result, __instance, _TimePoints, _CatchupTick);
    }

    private static IEnumerator WithProduction(IEnumerator original, GameManager gm, int ticks, int catchup)
    {
        while (original.MoveNext()) yield return original.Current;
        for (int i = 0; i < ticks; i++)
        {
            var step = Tick(gm, catchup == 0 ? 0 : catchup + i);
            while (step.MoveNext()) yield return step.Current;
        }
    }

    internal static IEnumerator Tick(GameManager gm, int catchup)
    {
        var gin = Find(gm, AnimalDrive, catchup);
        var animal = gin ? Drives.Animal(gin, catchup) : null;
        if (animal) Drives.Feed(gin, animal);
        var frame = Find(gm, Frame, catchup);
        var wheel = Find(gm, WaterDrive, catchup);
        if (frame)
        {
            var recipe = Selected(frame);
            int count = FiberCount(frame, catchup);
            int batches = count / recipe.Needed;
            if (batches == 0) frame.CurrentSpecial3 = 0;
            if (HasLoad(frame, count))
            {
                bool manual = catchup == 0 && gm.RootAction == Manual && frame.IsPerformingAction;
                float work = (manual ? 1f : 0f) + Drives.Work(gm, gin, animal, wheel, out var emptying);
                while (emptying != null && emptying.state != CoroutineState.Finished) yield return null;
                float total = frame.CurrentSpecial2 + work;
                int done = Mathf.Min(batches, Mathf.FloorToInt((total + 0.00001f) / recipe.Ticks));
                if (work > 0) frame.CurrentSpecial3 = done == batches ? 0 : 1;
                frame.CurrentSpecial2 = done == batches ? 0 : Mathf.Max(0, total - done * recipe.Ticks);
                if (done > 0)
                {
                    var fibers = Materials(frame, catchup).Take(done * recipe.Needed).ToArray();
                    var batch = Exchange(gm, frame, fibers, recipe.Product, done * recipe.Yield, catchup);
                    while (batch.MoveNext()) yield return batch.Current;
                    if (catchup == 0) Refresh(frame);
                }
            }
        }
        if (catchup != 0) yield break;
        if (animal && animal.CardVisuals) animal.CardVisuals.RefreshDurabilities();
        if (gin && gin.CardVisuals) gin.CardVisuals.RefreshDurabilities();
        if (gin) Refresh(gin);
        if (wheel) Refresh(wheel);
    }

    internal static CoroutineController Consume(GameManager gm, InGameCardBase card)
    {
        var routine = (IEnumerator)Remove.Invoke(gm, new object[] { card, true, false, Standard, false });
        gm.StartCoroutineEx(routine, out var controller);
        return controller;
    }

    /// <summary>재료를 없애고 결과물을 원작 베틀처럼 집 바닥에 놓는다.</summary>
    internal static IEnumerator Exchange(GameManager gm, InGameCardBase source, InGameCardBase[] inputs,
        CardData output, int amount, int catchup)
    {
        // 하나씩 기다리면 오래 집을 비웠을 때 카드 수만큼 화면이 멈춘다. 소비와 생산을 따로 묶는다.
        var pending = new List<CoroutineController>();
        foreach (var input in inputs) pending.Add(Consume(gm, input));
        while (CoroutineController.WaitForControllerList(pending)) yield return null;
        pending.Clear();
        for (int i = 0; i < amount; i++)
        {
            var routine = (IEnumerator)Add.Invoke(gm, new object[]
            {
                output, new SlotInfo(SlotsTypes.Base, -2), source.Environment, null, false,
                null, null, null, null, null, Vector3.zero, false, SpawningLiquid.Empty, false, false,
                new Vector2Int(catchup > 0 ? catchup : gm.CurrentTickInfo.z, 0), source.PrevEnvironment, source.PrevEnvTravelIndex, -1, false, ""
            });
            gm.StartCoroutineEx(routine, out var controller);
            pending.Add(controller);
        }
        while (CoroutineController.WaitForControllerList(pending)) yield return null;
    }

    // 상태 이름은 그림 파일과 번역 키의 접미사다. 풀에서 다시 꺼낸 카드에는 이전 상태를 남기지 않는다.
    internal static string State(InGameCardBase card)
    {
        if (!IsMachine(card)) return null;
        if (card.CardModel == Crusher.Model) return card.HasInventoryContent ? "loaded" : "empty";
        if (card.CardModel == AnimalDrive) return card.CurrentFuel > 0 ? "feed" : "empty";
        if (card.CardModel == WaterDrive)
            return card.CurrentSpecial1 > 0 && Drives.StopReason(GameManager.Instance, card, out _) == null ? "running" : "stopped";
        int count = FiberCount(card);
        if (HasLoad(card, count)) return card.CurrentSpecial1 < 2 ? "yarn" : "cloth";
        return count > 0 ? "few" : "empty";
    }

    // CardGraphics.Setup과 RefreshCookingStatus가 모두 이 값을 사용한다.
    [HarmonyPostfix, HarmonyPatch(typeof(InGameCardBase), nameof(InGameCardBase.CurrentImage), MethodType.Getter)]
    private static void Image(InGameCardBase __instance, ref Sprite __result)
    {
        var state = State(__instance);
        if (state != null) __result = Art[__instance.CardModel][state];
    }

    [HarmonyPostfix, HarmonyPatch(typeof(InGameCardBase), nameof(InGameCardBase.CardName))]
    private static void Name(InGameCardBase __instance, ref string __result)
    {
        if (!IsMachine(__instance) || __instance.CardModel == Crusher.Model || !GameManager.Instance) return;
        string label = __instance.CardModel == Frame ? (string)Selected(__instance).Product.CardName : Drives.Status(GameManager.Instance, __instance, true);
        __result = string.Format(Text("SF_Title"), __result, label);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(InGameCardBase), nameof(InGameCardBase.CardDescription))]
    private static void Description(InGameCardBase __instance, ref string __result)
    {
        if (!IsMachine(__instance) || !GameManager.Instance) return;
        if (__instance.CardModel == Frame)
        {
            var state = State(__instance);
            var recipe = Selected(__instance);
            int count = FiberCount(__instance);
            int batches = count / recipe.Needed;
            __result = Text("SpinningFrame_" + state);
            if (state == "empty") __result += "\n" + (string)Text("SF_Minimum");
            else if (state == "few") __result += "\n" + string.Format(Text("SF_Few"), count);
            else __result += "\n" + string.Format(Text("SF_Output"), batches * recipe.Needed, (string)recipe.Product.CardName, batches * recipe.Yield);
        }
        else if (__instance.CardModel == Crusher.Model) __result = Crusher.Description(__instance, State(__instance));
        else __result += "\n" + Drives.Status(GameManager.Instance, __instance, false);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(InGameCardBase), nameof(InGameCardBase.AddCardToInventory))]
    private static void Added(InGameCardBase __instance) => InventoryChanged(__instance);

    [HarmonyPostfix, HarmonyPatch(typeof(InGameCardBase), nameof(InGameCardBase.RemoveCardFromInventory))]
    private static void Removed(InGameCardBase __instance)
    {
        if (Frame && __instance.CardModel == Frame && __instance.CurrentSpecial3 > 0 && FiberCount(__instance) < Selected(__instance).Needed)
            __instance.CurrentSpecial3 = 0;
        InventoryChanged(__instance);
    }

    private static void InventoryChanged(InGameCardBase card)
    {
        if (!IsMachine(card)) return;
        var gm = GameManager.Instance;
        if (!gm || gm.IsInitializing || gm.EnvironmentTransition || GameManager.PerformingAction) return;
        Refresh(card);
        if (card.CardModel == Frame) RefreshDrives(gm);
    }

    internal static void Created(InGameCardBase card)
    {
        if (Frame && card && card.CardModel && (card.CardModel == Frame || card.CardModel.CardType == CardTypes.Environment))
            RefreshAll(GameManager.Instance);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GameManager), "LoadCards")]
    private static void RefreshAllAfterLoad(GameManager __instance)
    {
        if (Frame) RefreshAll(__instance);
    }

    private static void RefreshAll(GameManager gm)
    {
        Refresh(Find(gm, Frame));
        Refresh(Find(gm, Crusher.Model));
        RefreshDrives(gm);
    }

    private static void RefreshDrives(GameManager gm)
    {
        Refresh(Find(gm, AnimalDrive));
        Refresh(Find(gm, WaterDrive));
    }

    internal static void Refresh(InGameCardBase card)
    {
        if (!IsMachine(card) || card.Destroyed) return;
        if (card.CardVisuals)
        {
            var image = AccessTools.Field(typeof(CardGraphics), "CardImage").GetValue(card.CardVisuals);
            if (image != null && (Sprite)AccessTools.Property(image.GetType(), "overrideSprite").GetValue(image) != card.CurrentImage)
                card.CardVisuals.RefreshCookingStatus();
            SetText(card.CardVisuals, "CardTitle", card.CardName());
        }
        var graphics = GraphicsManager.Instance;
        var popup = graphics ? graphics.CurrentInspectionPopup : null;
        if (popup && popup.CurrentCard == card && !card.IsPinned)
        {
            SetText(popup, "PopupTitle", card.CardName());
            SetText(popup, "DescriptionText", card.CardDescription());
            SetupActions.Invoke(popup, new object[] { card.DismantleActions, false });
        }
    }

    // 게임이 쓰는 TextMeshPro 어셈블리를 따로 배포하지 않는다.
    private static void SetText(object owner, string field, string value)
    {
        var label = AccessTools.Field(owner.GetType(), field).GetValue(owner);
        if (label != null) AccessTools.Property(label.GetType(), "text").SetValue(label, value);
    }
}
