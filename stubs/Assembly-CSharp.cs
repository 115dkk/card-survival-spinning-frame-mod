// 게임이 없는 곳에서 컴파일할 때만 쓰는 형식 선언이다. 게임 코드는 포함하지 않는다.
// tools/check_stubs.py로 게임 파일을 참조한 빌드와 바이트까지 일치하는지 확인한다.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MBSingleton<T> : MonoBehaviour where T : MonoBehaviour
{
    public static T Instance => null;
}

public class UniqueIDScriptable : ScriptableObject
{
    public string UniqueID;
    public static UniqueIDScriptable GetFromID(string id) => null;
    public static T GetFromID<T>(string id) where T : UniqueIDScriptable => null;
    public static string LoadID(string id) => null;
    public static string RemoveNamesFromComplexID(string id) => null;
    public virtual void Init() { }
}

public struct LocalizedString
{
    public string LocalizationKey, DefaultText;
    public static implicit operator string(LocalizedString s) => null;
}

public class LocalizationManager : MBSingleton<LocalizationManager>
{
    public static string CurrentLanguageName => null;
    public static void LoadLanguage() { }
}

public class GameDataBase : ScriptableObject
{
    public List<UniqueIDScriptable> AllData;
}

public class GameLoad : MonoBehaviour
{
    public GameDataBase DataBase;
    public static GameLoad Instance;
    public void LoadGameFilesData() { }
}

public enum CoroutineState { Ready, Running, Paused, Finished }
public class CoroutineController
{
    public CoroutineState state;
    public static bool WaitForControllerList(List<CoroutineController> controllers) => false;
}

public static class CoroutineExtensions
{
    public static Coroutine StartCoroutineEx(this MonoBehaviour owner, IEnumerator routine, out CoroutineController controller)
    {
        controller = null;
        return null;
    }
}

public class EndgameMenu : MBSingleton<EndgameMenu> { public static bool IsGameOver => false; }
public enum StatModification { Permanent, GlobalModifier, AtBaseModifier }
public struct ActionReport
{
    public CardData FromCard;
    public CardAction Action;
    public bool Cancelled;
    public int StartedActionTick { get; private set; }
    public int EndedActionTick { get; private set; }
}

public class GameManager : MBSingleton<GameManager>
{
    public static System.Action<ActionReport> OnActionPerformed;
    public static System.Action<InGameCardBase> OnCardSpawned;
    public CoroutineController ApplyStatModifier(StatModifier stat, StatModification type, string from, object source) => null;
    public List<InGameCardBase> LocationCards, ImprovementCards;
    public Dictionary<string, EnvironmentSaveData> EnvironmentsData;
    public CardData CurrentEnvironment => null;
    public CardData PrevEnvironment { get; private set; }
    public EnvironmentSaveData LocalCountersEnv => null;
    public bool IsCatchingUp { get; private set; }
    public bool EnvironmentTransition { get; private set; }
    public bool IsInitializing { get; private set; }
    public static bool PerformingAction => false;
    public CardAction RootAction { get; private set; }
    public Vector3Int CurrentTickInfo { get; private set; }
    public static Coroutine PerformAction(CardAction action, InGameCardBase card, bool fastMode) => null;
    public static IEnumerator PerformActionAsEnumerator(CardAction action, InGameCardBase card, bool fastMode) => null;
    public static Coroutine PerformCardOnCardActionStack(CardOnCardAction action, List<InGameCardBase> given, InGameCardBase card) => null;
}

public class EnvironmentSaveData
{
    public string DictionaryKey;
    public List<InventoryCardSaveData> AllInventoryCards;
}

public class CardSaveData
{
    public string CardID;
    public bool IsPinned;
    public float LiquidQuantity;
}

public class InventoryCardSaveData : CardSaveData
{
    public CardSaveData LiquidContained;
}

public class GraphicsManager : MBSingleton<GraphicsManager>
{
    public InspectionPopup CurrentInspectionPopup;
    public BlueprintModelsScreen BlueprintModelsPopup;
    public void Init() { }
}

public class BlueprintModelsScreen : MonoBehaviour
{
    public CardTabGroup[] BlueprintTabs;
}

public class InspectionPopup : MonoBehaviour
{
    public InGameCardBase CurrentCard { get; private set; }
}

public class BlueprintConstructionPopup : InspectionPopup { }
public class ExplorationPopup : MBSingleton<ExplorationPopup>
{
    public InGameCardBase ExplorationCard { get; private set; }
}

public class CardGraphics : MonoBehaviour
{
    public void RefreshDurabilities() { }
    public void RefreshCookingStatus() { }
}

public enum DurabilitiesTypes { Spoilage, Usage, Fuel, Progress, Liquid, Special1, Special2, Special3, Special4 }
public class InGameCardBase : MonoBehaviour
{
    public InGameCardBase ContainedLiquid;
    public float CurrentLiquidQuantity;
    public bool LiquidEmpty { get; private set; }
    public virtual IEnumerator ModifyDurability(DurabilitiesTypes type, float amount, bool feedback) => null;
    public CardData CardModel { get; private set; }
    public CardData Environment, PrevEnvironment;
    public int PrevEnvTravelIndex, CreatedInSaveDataTick;
    public bool IsPerformingAction, MarkedAsBlueprintIngredient;
    public bool IsPinned { get; private set; }
    public bool Destroyed { get; private set; }
    public bool InBackground { get; private set; }
    public bool IndependentFromEnv => false;
    public bool HasInventoryContent => false;
    public int InventoryCount(CardData card = null) => 0;
    public bool BlueprintComplete => false;
    public float CurrentSpoilage, CurrentUsageDurability, CurrentFuel, CurrentSpecial1, CurrentSpecial2, CurrentSpecial3;
    public float CurrentSpoilagePercent => 0;
    public float CurrentUsagePercent => 0;
    public List<InventorySlot> CardsInInventory;
    public DismantleCardAction[] DismantleActions;
    public CardGraphics CardVisuals;
    public Sprite CurrentImage => null;
    public string CardName(bool ignoreLiquid = false) => null;
    public string CardDescription(bool ignoreLiquid = false) => null;
    public bool CanReceiveInInventory(CardData card, CardData liquid) => false;
    public void AddCardToInventory(InGameCardBase card, int index) { }
    public void RemoveCardFromInventory(InGameCardBase card) { }
    public void SetBlueprintStage(int stage, bool progressively) { }
}

public class InventorySlot
{
    public List<InGameCardBase> AllCards { get; private set; }
    public InGameCardBase MainCard => null;
    public CardData CardModel => null;
}

public enum SlotsTypes { Item, Base, Location, Event, Environment, Weather, Hand, Blueprint, Equipment, Inventory, Exploration, Explorable, Improvement, EnvDamage }
public class SlotInfo
{
    public SlotInfo(SlotsTypes type, int index = 0) { }
}

public struct SpawningLiquid
{
    public static SpawningLiquid Empty => default;
}

public class GameStat : UniqueIDScriptable { }
public struct StatModifier
{
    public GameStat Stat;
    public Vector2 ValueModifier;
    public bool ApplyEachTick;
}

public struct StatValueTrigger
{
    public GameStat Stat;
    public Vector2 TriggerRange;
    public bool NotifyWhenNotMet;
}

public class CardTag : ScriptableObject { }
public class ActionTag : ScriptableObject { }
public class CardTabGroup : ScriptableObject
{
    public List<CardTabGroup> SubGroups;
    public List<CardData> IncludedCards, ShopSortingList;
}

public enum CardTypes { Item, Base, Location, Event, Environment, Weather, Hand, Blueprint, Explorable, Liquid, EnvImprovement, EnvDamage }
public class CardData : UniqueIDScriptable
{
    public LocalizedString CardName, CardDescription, UnlockConditionsDesc;
    public Sprite CardImage;
    public CardTypes CardType;
    public bool CanBeRenamed, UniqueOnBoard, CannotBeTrashed, DoesNotPile, InstancedEnvironment, SpillsInventoryOnDestroy;
    public float ObjectWeight, ContentWeightReduction, BlueprintUnlockSunsCost;
    public CardTag[] CardTags;
    public DurabilityStat SpoilageTime, UsageDurability, FuelCapacity, Progress;
    public DurabilityStat SpecialDurability1, SpecialDurability2, SpecialDurability3, SpecialDurability4;
    public CardFilter InventoryFilter;
    public CardOnCardAction[] CardInteractions;
    public List<DismantleCardAction> DismantleActions;
    public CardsDropCollection[] DroppedOnDestroy;
    public StatModifier[] PassiveStatEffects, BlueprintStatModifications;
    public ExtraDurabilityChange[] BlueprintCardModifications;
    public List<CardOnBoardSubObjective> CardsOnBoard;
    public List<StatSubObjective> StatValues;
    public CardOnBoardCondition[] BlueprintCardConditions, BuildingCardConditions;
    public BlueprintStage[] BlueprintStages;
    public int BuildingDaytimeCost;
    public CardDrop[] BlueprintResult;
    public EndgameLog BlueprintFinishedLog;
    public CardDataRef[] EnvironmentImprovements;
    public string EnvironmentDictionaryKey(CardData from, int id) => null;
    public bool HasImprovement(CardData card) => false;
}

public class CardDataRef { public CardData Card; }
public struct CardFilterRef { }
public struct TagFilterRef { }
public struct CardFilter
{
    public CardData[] AcceptedCards, NOTAcceptedCards;
    public CardTypes[] AcceptedTypes, NOTAcceptedTypes;
    public CardTag[] AcceptedTags, NOTAcceptedTags;
    public CardFilterRef[] CardFilters;
    public TagFilterRef[] TagFilters;
}

public struct CardDrop
{
    public CardDrop(CardData card, Vector2Int quantity) { }
}

public class CardsDropCollection
{
    public string CollectionName;
    public int CollectionWeight;
}

public class OptionalValue { }
public class OptionalFloatValue : OptionalValue { }
public class OptionalRangeValue : OptionalFloatValue
{
    public OptionalRangeValue(bool active, float value, float max) { }
}

public enum DurabilityHidingOptions { HideWhenLiquid, AlwaysShow, AlwaysHide, HideWhenZero, HideWhenFull }
public class DurabilityStat : OptionalFloatValue
{
    public DurabilityStat(bool active, int value) { }
    public float MaxValue;
    public float Max => 0;
    public LocalizedString CardStatName;
    public Sprite OverrideIcon;
    public DurabilityHidingOptions HidingOptions;
}

public struct DurabilityConditions
{
    public OptionalRangeValue RequiredFuelPercent, RequiredUsagePercent;
    public LocalizedString FailMessage;
    public bool CheckDurabilities(InGameCardBase card) => false;
}

public enum CardModifications { None, DurabilityChanges, Transform, Destroy }
public struct CardStateChange
{
    public CardModifications ModType;
    public Vector2 UsageChange, FuelChange;
}

public struct CardInteractionTrigger { public CardData[] TriggerCards; }
public struct LiquidContentCondition { }
public class ExtraDurabilityChange { }
public enum MiniTicksBehavior { DefaultBehavior, CostsAMiniTick, KeepsZeroCost }
public class CardAction
{
    public LocalizedString ActionName;
    public bool ConfirmPopup, Cancellable, StackCompatible, NoveltyShared;
    public MiniTicksBehavior UseMiniTicks;
    public ActionTag[] ActionTags;
    public StatValueTrigger[] RequiredStatValues;
    public CardOnBoardCondition[] RequiredCardsOnBoard;
    public DurabilityConditions RequiredReceivingDurabilities;
    public CardsDropCollection[] ProducedCards;
    public StatModifier[] StatModifications;
    public ExtraDurabilityChange[] ExtraDurabilityModifications;
    public CardStateChange ReceivingCardChanges;
    public int TotalDaytimeCost;
    public string ActionBlockedMessage;
    public void SetDayTimeCost(int cost) { }
    public void CollectActionModifiers(InGameCardBase receiving, InGameCardBase given) { }
}

public class CardOnCardAction : CardAction
{
    public LiquidContentCondition RequiredGivenLiquidContent;
    public CardStateChange GivenCardChanges;
    public CardInteractionTrigger CompatibleCards;
}

public class DismantleCardAction : CardAction
{
    public bool DontCloseInspectionWindow, AlwaysShow;
    public bool CanAppear(InGameCardBase card, bool time, bool inventory) => false;
}

public struct BlueprintElement { }
public class BlueprintStage { public BlueprintElement[] RequiredElements; }
public class EndgameLogCategory : UniqueIDScriptable { }
public class EndgameLog
{
    public LocalizedString LogText;
    public EndgameLogCategory Category;
}

public struct CardOnBoardCondition
{
    public CardData TriggerCard;
    public bool Inverted;
}

public abstract class SubObjective
{
    public string ObjectiveName;
    public int CompletionWeight;
}

public class CardOnBoardSubObjective : SubObjective
{
    public CardData Card;
    public int Quantity;
}

public class StatSubObjective : SubObjective
{
    public StatValueTrigger StatCondition;
}
