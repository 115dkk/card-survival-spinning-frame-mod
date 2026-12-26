using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using static SpinningFrame.GameData;

namespace SpinningFrame;

internal static class Content
{
    internal const string FrameId = "e2c1758b89994d36b15bbb316a2e0f5f";
    private const string LoomPlanId = "c32a7cb6c936c2b4f9f78f62833113ac";
    internal static CardData Frame, AnimalDrive, WaterDrive, Blueprint, AnimalPlan, WaterPlan, Fibers;
    internal static DismantleCardAction Manual;
    internal static Recipe[] Recipes;
    internal static readonly Dictionary<CardData, Dictionary<string, Sprite>> Art = new();

    internal static void Install()
    {
        if (UniqueIDScriptable.GetFromID(FrameId)) return;
        var chest = Card("518988b4e21511f4e953d652f87517bd");
        var loom = Card(LoomPlanId);
        var improvement = Card("7934c7f6f949ffa44ab9641a404cc12e");
        var houses = new[]
        {
            Card("e6c0302a6f406ca41a376c1ff73ab8bf"), Card("66001c57d13581d418235c806087d687"),
            Card("c86b8ddd5a9eaba4198d5f8bd05f8c00"), Card("40e6016b1943f6444af3f459706a31e6")
        };
        Fibers = CardNamed("Fibers");
        Recipes = new[]
        {
            new Recipe("CordFiber", 3, 2, 0.5f), new Recipe("YarnFiber", 3, 1, 0.5f),
            new Recipe("ClothSmall", 3, 1, 2.5f), new Recipe("Cloth", 6, 1, 5f),
            new Recipe("ClothLarge", 9, 1, 7.5f)
        };
        Frame = Equipment(chest, FrameId, "SpinningFrame", 3000, "cloth", "empty", "few", "yarn");
        Inventory(Frame, 3000, Fibers);
        Frame.SpecialDurability1 = Meter(4);
        Frame.SpecialDurability2 = Meter(7.5f);
        Frame.SpecialDurability3 = Meter(1);
        Manual = Button("SF_Manual", 1);
        Manual.Cancellable = true;
        // 재단은 같은 행동을 되풀이하면 경험치가 줄어든다. 직접 돌릴 때는 매 틱 1씩 오른다.
        Manual.NoveltyShared = true;
        Manual.ActionName = Text("SF_Manual");
        var gain = Value("Skill_Tailoring", 1f);
        gain.ApplyEachTick = true;
        Manual.StatModifications = new[] { gain };
        // 마지막 버튼은 창 모서리에 가려지므로 가장 자주 쓰는 것부터 놓는다.
        Frame.DismantleActions.Add(Manual);
        foreach (var recipe in Recipes) Frame.DismantleActions.Add(recipe.Select);
        Dismantle(Frame, "SF_Dismantle", 4, Drop("HalfLog", 1), Drop("StickLong", 7), Drop("Plank", 2), Drop("Spindle", 2), Drop("CordFiber", 4));

        AnimalDrive = Equipment(chest, "25d0d3525d34485982fbca86da2a40e2", "AnimalDrive", 2000, "feed", "empty");
        Inventory(AnimalDrive, 3000, CardNamed("GoatTiedMale"), CardNamed("GoatTiedFemale"), CardNamed("GoatTiedFemaleLactating"),
            CardNamed("BoarTiedMale"), CardNamed("BoarTiedFemale"));
        AnimalDrive.FuelCapacity = Meter(1152, "SF_Fodder");
        AnimalDrive.UsageDurability = Meter(576, "SF_Water");
        var goat = CardNamed("GoatTiedMale");
        AnimalDrive.FuelCapacity.OverrideIcon = goat.SpoilageTime.OverrideIcon;
        AnimalDrive.UsageDurability.OverrideIcon = goat.UsageDurability.OverrideIcon;
        AnimalDrive.CardInteractions = FeedingActions();
        Switches(AnimalDrive);
        Dismantle(AnimalDrive, "SF_Remove", 4, Drop("HalfLog", 1), Drop("StickLong", 2), Drop("Plank", 2), Drop("Rope", 1));

        WaterDrive = Equipment(CardNamed("LoomEmpty"), "d748ed37d9bc41eb9844fe9ef81ae1f2", "WaterDrive", 2000, "running", "stopped");
        Switches(WaterDrive);
        Dismantle(WaterDrive, "SF_Remove", 4, Drop("Plank", 4), Drop("HalfLog", 1), Drop("StickLong", 2));

        Blueprint = Plan(loom, "96d8988bf1b240bea4606eb70b0e086d", "Bp_SpinningFrame", Frame,
            Stage(Material("HalfLog", 2), Material("StickLong", 6), Tool("GpTag_AxeAdv")),
            Stage(Material("Plank", 4), Material("Treenail", 8), Tool("GpTag_Hammer")),
            Stage(Material("Spindle", 4), Material("CordFiber", 6)),
            Stage(Material("StickLong", 7), Material("CordFiber", 4)));
        Blueprint.BlueprintUnlockSunsCost = 1.5f;
        Blueprint.BlueprintCardConditions = new[] { Absent(Frame), Absent(CardNamed("Env_Raft")) };
        AnimalPlan = Plan(improvement, "01d50c20765249df87c9a156bf7162f3", "Imp_AnimalDrive", AnimalDrive,
            Stage(Material("HalfLog", 2), Material("StickLong", 4), Tool("GpTag_AxeAdv")),
            Stage(Material("Plank", 4), Material("Treenail", 6), Tool("GpTag_Hammer")),
            Stage(Material("Rope", 2)));
        WaterPlan = Plan(improvement, "95dde89be9874c9e993d6da3295e0cc6", "Imp_WaterDrive", WaterDrive,
            Stage(Material("Plank", 8), Material("Treenail", 8), Tool("GpTag_Hammer")),
            Stage(Material("HalfLog", 2), Material("StickLong", 4), Material("Rope", 1)),
            Stage(Material("MudBrick", 8), Material("Clay", 4)));

        Crusher.Create(chest, loom);
        foreach (var card in new[] { Frame, AnimalDrive, WaterDrive, Blueprint, AnimalPlan, WaterPlan, Crusher.Model, Crusher.Blueprint })
            Register(card);
        foreach (var house in houses)
            house.EnvironmentImprovements = house.EnvironmentImprovements.Concat(new[]
            {
                new CardDataRef { Card = AnimalPlan }, new CardDataRef { Card = WaterPlan }
            }).ToArray();
        Plugin.Log.LogInfo("SpinningFrame: registered 4 machines and 4 plans");
    }

    // 청사진 탭은 게임 화면과 함께 불러오므로 데이터를 등록할 때는 아직 없다.
    [HarmonyPrefix, HarmonyPatch(typeof(GraphicsManager), nameof(GraphicsManager.Init))]
    private static void AddToTabs(GraphicsManager __instance)
    {
        if (!Frame) return;
        foreach (var tab in __instance.BlueprintModelsPopup.BlueprintTabs)
        {
            NextToLoom(tab.ShopSortingList);
            foreach (var group in tab.SubGroups) NextToLoom(group.IncludedCards);
        }
    }

    private static void NextToLoom(List<CardData> cards)
    {
        int loom = cards == null ? -1 : cards.FindIndex(card => card && card.UniqueID == LoomPlanId);
        if (loom < 0 || cards.Contains(Blueprint)) return;
        cards.Insert(loom + 1, Blueprint);
        cards.Insert(loom, Crusher.Blueprint);
    }

    internal static CardData Equipment(CardData model, string id, string name, int weight, params string[] states)
    {
        var images = states.ToDictionary(state => state, state => LoadSprite(name + "_" + state, model.CardImage));
        var card = CloneCard(model, id, name, images[states[0]]);
        Art[card] = images;
        card.CardType = CardTypes.Location;
        card.UniqueOnBoard = card.CannotBeTrashed = card.DoesNotPile = true;
        card.CanBeRenamed = false;
        card.ObjectWeight = weight;
        card.CardTags = Array.Empty<CardTag>();
        card.DismantleActions = new List<DismantleCardAction>();
        card.CardInteractions = Array.Empty<CardOnCardAction>();
        card.DroppedOnDestroy = Array.Empty<CardsDropCollection>();
        card.SpoilageTime = Meter(0);
        card.UsageDurability = Meter(0);
        card.FuelCapacity = Meter(0);
        card.Progress = Meter(0);
        card.SpecialDurability1 = Meter(0);
        card.SpecialDurability2 = Meter(0);
        card.SpecialDurability3 = Meter(0);
        card.SpecialDurability4 = Meter(0);
        return card;
    }

    private static DurabilityStat Meter(float max, string label = null) => new DurabilityStat(max > 0, 0)
    {
        MaxValue = max,
        CardStatName = label == null ? default : Text(label),
        HidingOptions = label == null ? DurabilityHidingOptions.AlwaysHide : DurabilityHidingOptions.AlwaysShow
    };

    internal static void Inventory(CardData card, float capacity, params CardData[] accepted)
    {
        AccessTools.Field(typeof(CardData), "MaxWeightCapacity").SetValue(card, capacity);
        card.ContentWeightReduction = -capacity;
        card.SpillsInventoryOnDestroy = true;
        card.InventoryFilter = new CardFilter
        {
            AcceptedCards = accepted, AcceptedTypes = Array.Empty<CardTypes>(), AcceptedTags = Array.Empty<CardTag>(),
            NOTAcceptedCards = Array.Empty<CardData>(), NOTAcceptedTypes = Array.Empty<CardTypes>(), NOTAcceptedTags = Array.Empty<CardTag>(),
            CardFilters = Array.Empty<CardFilterRef>(), TagFilters = Array.Empty<TagFilterRef>()
        };
    }

    private static CardOnCardAction[] FeedingActions()
    {
        var source = Card("3f9aeb45bfb4d134b81e0f2428cf0aac").CardInteractions;
        var drink = CardNamed("GoatTiedMale").CardInteractions[3];
        var result = new CardOnCardAction[5];
        for (int i = 0; i < 4; i++)
        {
            result[i] = new CardOnCardAction
            {
                ActionName = Text("SF_Feed"), StackCompatible = true,
                CompatibleCards = source[i].CompatibleCards,
                ReceivingCardChanges = source[i].ReceivingCardChanges,
                GivenCardChanges = source[i].GivenCardChanges,
                RequiredReceivingDurabilities = new DurabilityConditions
                {
                    RequiredFuelPercent = new OptionalRangeValue(true, 0, 0.95f), FailMessage = Text("SF_FodderFull")
                }
            };
        }
        result[0].CompatibleCards.TriggerCards = new[] { CardNamed("FeedGoat"), CardNamed("FeedBoar") };
        result[4] = new CardOnCardAction
        {
            ActionName = Text("SF_FillWater"), CompatibleCards = drink.CompatibleCards,
            RequiredGivenLiquidContent = drink.RequiredGivenLiquidContent,
            GivenCardChanges = drink.GivenCardChanges,
            ReceivingCardChanges = new CardStateChange { ModType = CardModifications.DurabilityChanges, UsageChange = Vector2.one * 48 },
            RequiredReceivingDurabilities = new DurabilityConditions
            {
                RequiredUsagePercent = new OptionalRangeValue(true, 0, 0.95f), FailMessage = Text("SF_WaterFull")
            }
        };
        return result;
    }

    private static void Switches(CardData card)
    {
        card.SpecialDurability1 = Meter(1);
        card.DismantleActions.Add(Button("SF_On"));
        card.DismantleActions.Add(Button("SF_Off"));
    }

    internal static DismantleCardAction Button(string key, int cost = 0)
    {
        var action = new DismantleCardAction
        {
            ActionName = Text(key, key), AlwaysShow = true, DontCloseInspectionWindow = cost == 0,
            UseMiniTicks = MiniTicksBehavior.KeepsZeroCost,
            ActionTags = cost == 0 ? Array.Empty<ActionTag>() : new[] { ByName<ActionTag>("HandAction") },
            RequiredStatValues = cost == 0 ? Array.Empty<StatValueTrigger>() : new[]
            {
                new StatValueTrigger { Stat = Stat("Light"), TriggerRange = new Vector2(10, 100), NotifyWhenNotMet = true }
            },
            ProducedCards = Array.Empty<CardsDropCollection>(), StatModifications = Array.Empty<StatModifier>(),
            ExtraDurabilityModifications = Array.Empty<ExtraDurabilityChange>()
        };
        action.SetDayTimeCost(cost);
        return action;
    }

    internal static CardDrop Drop(string name, int count) => new CardDrop(CardNamed(name), new Vector2Int(count, count));

    internal static void Dismantle(CardData card, string key, int ticks, params CardDrop[] returns)
    {
        var action = Button(key, ticks);
        action.ConfirmPopup = true;
        action.ReceivingCardChanges = new CardStateChange { ModType = CardModifications.Destroy };
        var drop = new CardsDropCollection { CollectionName = card.name + "_salvage", CollectionWeight = 1 };
        // SetDroppedCards는 등록할 때부터 게임 진행 상태를 조회한다.
        AccessTools.Field(typeof(CardsDropCollection), "DroppedCards").SetValue(drop, returns);
        action.ProducedCards = new[] { drop };
        card.DismantleActions.Add(action);
    }

    internal static CardOnBoardCondition Absent(CardData card) => new CardOnBoardCondition { TriggerCard = card, Inverted = true };

    internal static CardData Plan(CardData model, string id, string name, CardData result, params BlueprintStage[] stages)
    {
        var plan = CloneCard(model, id, name, result.CardImage);
        bool drive = model.CardType == CardTypes.EnvImprovement;
        plan.PassiveStatEffects = Array.Empty<StatModifier>();
        plan.CardsOnBoard = new List<CardOnBoardSubObjective>();
        plan.StatValues = new List<StatSubObjective>
        {
            new StatSubObjective
            {
                ObjectiveName = "Skill", CompletionWeight = 1,
                StatCondition = new StatValueTrigger { Stat = Stat(drive ? "Skill_Woodworking" : "Skill_Tailoring"), TriggerRange = new Vector2(60, 150) }
            }
        };
        if (drive)
        {
            // 이름이 같은 조건은 어느 하나만 충족해도 해금된다.
            plan.CardsOnBoard.Add(new CardOnBoardSubObjective { ObjectiveName = "Frame", CompletionWeight = 1, Card = Frame, Quantity = 1 });
            plan.BuildingCardConditions = new[] { new CardOnBoardCondition { TriggerCard = Frame }, Absent(AnimalDrive), Absent(WaterDrive) };
        }
        plan.UnlockConditionsDesc = Text(name + "_Unlock");
        plan.BlueprintStages = stages;
        plan.BuildingDaytimeCost = 4;
        plan.BlueprintResult = new[] { new CardDrop(result, Vector2Int.one) };
        plan.BlueprintStatModifications = Array.Empty<StatModifier>();
        plan.BlueprintCardModifications = Array.Empty<ExtraDurabilityChange>();
        plan.BlueprintFinishedLog = new EndgameLog { LogText = Text(name + "_Log"), Category = ByName<EndgameLogCategory>("Log_PositiveMinor") };
        return plan;
    }

    internal static BlueprintStage Stage(params BlueprintElement[] items) => new BlueprintStage { RequiredElements = items };

    internal static BlueprintElement Material(string name, int count) => Element("RequiredCard", CardNamed(name), count, false);
    internal static BlueprintElement Tool(string name) => Element("RequiredTabGroup", ByName<CardTabGroup>(name), 1, true);

    private static BlueprintElement Element(string field, ScriptableObject target, int count, bool keep)
    {
        // 구조체라서 한 번만 박싱해야 세 필드의 값이 모두 남는다.
        object element = new BlueprintElement();
        AccessTools.Field(typeof(BlueprintElement), field).SetValue(element, target);
        AccessTools.Field(typeof(BlueprintElement), "RequiredQuantity").SetValue(element, count);
        AccessTools.Field(typeof(BlueprintElement), "DontSpend").SetValue(element, keep);
        return (BlueprintElement)element;
    }
}
