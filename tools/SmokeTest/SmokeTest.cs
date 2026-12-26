using System;
using System.Collections;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine;

/// <summary>
/// 게임 복사본에서만 쓰는 시험 플러그인. 새 게임을 시작해 오두막에서 분쇄기와 대방차, 두 동력을 쓰고,
/// 자리를 비웠다 돌아오고, 철거하고, 저장했다가 다시 불러오면서 섬유와 물의 양이 맞는지 센다.
/// tools/smoke_test.py가 복사본을 만들어 실행한다. 게임 설치 폴더에는 넣지 않는다.
/// </summary>
[BepInPlugin("115dkk.SpinningFrame.SmokeTest", "Spinning Frame Smoke Test", "1.0.0")]
[BepInDependency("115dkk.SpinningFrame")]
public class SmokeTest : BaseUnityPlugin
{
    private static string shots;
    private int shot;

    private void Awake()
    {
        if (!Application.productName.EndsWith("Test"))
        {
            Logger.LogError("Not a test copy of the game. Doing nothing.");
            return;
        }
        shots = Path.Combine(Paths.GameRootPath, "shots");
        Directory.CreateDirectory(shots);
        Harmony.CreateAndPatchAll(typeof(SmokeTest));
        var runner = new GameObject("SmokeTest") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(runner);
        runner.AddComponent<Runner>().StartCoroutine(Guard(Run()));
    }

    private class Runner : MonoBehaviour { }

    // 스팀에 연결하지 않는다. 업적과 클라우드 세이브에 영향을 주지 않으려는 것이다.
    [HarmonyPrefix, HarmonyPatch(typeof(SteamManager), "Awake")]
    private static bool NoSteam(SteamManager __instance)
    {
        AccessTools.Field(typeof(SteamManager), "s_instance").SetValue(null, __instance);
        DontDestroyOnLoad(__instance.gameObject);
        return false;
    }

    private IEnumerator Guard(IEnumerator body)
    {
        var stack = new System.Collections.Generic.Stack<IEnumerator>();
        stack.Push(body);
        var start = UnityEngine.Time.realtimeSinceStartup;
        while (stack.Count > 0)
        {
            object current = null;
            try
            {
                if (UnityEngine.Time.realtimeSinceStartup - start > 420) throw new TimeoutException("smoke test took too long");
                if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                current = stack.Peek().Current;
            }
            catch (Exception e)
            {
                Logger.LogError("SMOKE FAIL " + e);
                break;
            }
            if (current is IEnumerator inner) { stack.Push(inner); continue; }
            yield return current;
        }
        if (stack.Count == 0) Logger.LogInfo("SMOKE DONE");
        yield return Shot("end");
        yield return new WaitForSecondsRealtime(5f);      // BepInEx는 로그를 2초마다 저장한다. 바로 끄면 마지막 줄이 빠져 실패로 판정된다
        Application.Quit();
    }

    private IEnumerator Shot(string name)
    {
        yield return new WaitForSecondsRealtime(1f);
        ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"{++shot:00}_{name}.png"));
        yield return new WaitForSecondsRealtime(.5f);
    }

    private static object Call(object target, string method, params object[] args) =>
        AccessTools.Method(target.GetType(), method, args.Select(a => a.GetType()).ToArray()).Invoke(target, args);

    private static T Get<T>(object target, string field) => (T)AccessTools.Field(target.GetType(), field).GetValue(target);

    private static GameManager GM => MBSingleton<GameManager>.Instance;

    private IEnumerator Run()
    {
        MainMenu menu = null;
        while (!(menu = FindObjectOfType<MainMenu>()) || AsyncLoading.Loading) yield return null;
        AudioListener.volume = 0;
        yield return new WaitForSecondsRealtime(1f);
        Get<GameObject>(MBSingleton<AsyncLoading>.Instance, "InitLoadingVisuals").SetActive(false);
        // 물건만 세는 시험이다. 캐릭터가 죽으면 시간이 멈춘다.
        foreach (var status in Resources.FindObjectsOfTypeAll<GameStat>().Where(s => s.Statuses != null).SelectMany(s => s.Statuses)) status.GameOver = false;
        menu.ClickOnSlot(0);
        yield return null;
        Call(menu, "SelectCharacter", 0);
        menu.HideEasyPackagePopup();
        menu.OnSafeModeValueChanged(false);
        menu.StartGame();
        yield return WaitForGame();
        for (var i = 0; i < 12 && GM.CurrentEventCard; i++) yield return Click();
        yield return new WaitForSecondsRealtime(2f);

        var plans = new[] { "Bp_FiberCrusher", "Bp_SpinningFrame" };
        SetStat("Skill_Tailoring", 0f);
        yield return Wait(1);
        foreach (var plan in plans) Check(GM.BlueprintModelStates[Card(plan)] == BlueprintModelState.Locked, plan + " starts locked");
        SetStat("Skill_Tailoring", 100f);
        SetStat("Skill_Woodworking", 100f);
        yield return Wait(2);
        foreach (var plan in plans) Check(GM.BlueprintModelStates[Card(plan)] != BlueprintModelState.Locked, plan + " unlocks with skill");

        var outside = GM.CurrentEnvironment;
        yield return Give("MudHutEntrance");
        yield return Enter();
        yield return Crushing();
        yield return Build("Bp_SpinningFrame", "SpinningFrame");
        yield return ByHand();
        yield return ByWater(outside);
        yield return ByAnimal();
        yield return Reload();
        yield return TearDown();
    }

    private IEnumerator Crushing()
    {
        yield return Build("Bp_FiberCrusher", "FiberCrusher");
        var crusher = Find("FiberCrusher");
        Look(crusher, "FiberCrusher_empty");
        yield return Inspect(crusher, "crusher_empty");
        yield return Put("SnakeGrass", 6, crusher);
        yield return Put("CoconutHusk", 5, crusher);
        Check(crusher.InventoryCount() == 10, "crusher takes 10 of 11, got " + crusher.InventoryCount());
        Look(crusher, "FiberCrusher_loaded");
        yield return Inspect(crusher, "crusher_loaded");
        int before = Count("Fibers"), tick = GM.CurrentTickInfo.z;
        yield return Press(crusher, "SF_Extract");
        Check(GM.CurrentTickInfo.z - tick == 2, "crushing takes 30 minutes, got ticks " + (GM.CurrentTickInfo.z - tick));
        Check(Count("Fibers") - before == 20, "10 materials give 20 fibers, got " + (Count("Fibers") - before));
        Check(crusher.InventoryCount() == 0, "crusher is empty again");
        Look(crusher, "FiberCrusher_empty");
        yield return Clear("Fibers", "SnakeGrass", "CoconutHusk");
    }

    private IEnumerator ByHand()
    {
        var frame = Find("SpinningFrame");
        Look(frame, "SpinningFrame_empty");
        yield return Put("Fibers", 14, frame);
        Look(frame, "SpinningFrame_few");
        yield return Inspect(frame, "frame_few");
        int tick = GM.CurrentTickInfo.z;
        yield return Press(frame, "SF_Manual");
        Check(GM.CurrentTickInfo.z == tick && Inside(frame) == 14 && Count("CordFiber") == 0, "14 fibers do not run");
        yield return Put("Fibers", 2, frame);
        Look(frame, "SpinningFrame_yarn");
        yield return Inspect(frame, "frame_yarn");
        yield return Spin(frame, "CordFiber", 16, 10, 1, 3);
        Look(frame, "SpinningFrame_few");
        yield return Shot("cord_on_the_floor");

        yield return Press(frame, "SF_Select_ClothLarge");
        yield return Put("Fibers", 19, frame);
        Look(frame, "SpinningFrame_cloth");
        yield return Inspect(frame, "frame_cloth");
        yield return Spin(frame, "ClothLarge", 20, 2, 2, 15);
        foreach (var (name, needed, ticks) in new[] { ("ClothSmall", 3, 13), ("Cloth", 6, 10) })
        {
            yield return Press(frame, "SF_Select_" + name);
            yield return Put("Fibers", 15 - Inside(frame), frame);
            yield return Spin(frame, name, 15, 15 / needed, 15 % needed, ticks);
        }

        // 돌리다 멈춘 것은 15개보다 적게 남아도 이어서 돌릴 수 있다.
        yield return Press(frame, "SF_Select_YarnFiber");
        yield return Put("Fibers", 18 - Inside(frame), frame);
        yield return Clear("YarnFiber");
        tick = GM.CurrentTickInfo.z;
        GM.StartCoroutine(CancelAfter(tick + 2));
        yield return Press(frame, "SF_Manual");
        int spent = GM.CurrentTickInfo.z - tick;
        Check(spent == 2 && Inside(frame) == 18 - 6 * spent && Count("YarnFiber") == 2 * spent, $"stopped after {spent} ticks, {Inside(frame)} fibers left, {Count("YarnFiber")} yarn");
        Look(frame, "SpinningFrame_yarn");
        yield return Spin(frame, "YarnFiber", Inside(frame), 2, 0, 1);
        yield return Clear("CordFiber", "YarnFiber", "ClothSmall", "Cloth", "ClothLarge", "Fibers");
    }

    /// <summary>끝까지 돌리고 섬유, 결과물, 걸린 시간을 확인한다.</summary>
    private IEnumerator Spin(InGameCardBase frame, string product, int fibers, int made, int left, int ticks)
    {
        Check(Inside(frame) == fibers, $"{product}: loaded {Inside(frame)}/{fibers}");
        int before = Count(product), tick = GM.CurrentTickInfo.z;
        yield return Press(frame, "SF_Manual");
        Check(Count(product) - before == made && Inside(frame) == left && GM.CurrentTickInfo.z - tick == ticks,
            $"{product}: made {Count(product) - before}/{made}, left {Inside(frame)}/{left}, ticks {GM.CurrentTickInfo.z - tick}/{ticks}");
    }

    private IEnumerator ByWater(CardData outside)
    {
        yield return Wait(2);
        Check(Has("Imp_AnimalDrive") && Has("Imp_WaterDrive"), "both drives are listed in the house");
        yield return Improvements("drives_listed");
        yield return Fill(Find("Imp_WaterDrive"));
        yield return PressBuild("water_blocked", false);
        Check(Find("Imp_WaterDrive").BlueprintData.CurrentStage == 0, "the wheel cannot be built without a reservoir");

        yield return Leave();
        Check(GM.CurrentEnvironment == outside, "left the house");
        yield return Give("WaterReservoirFull");
        yield return Wait(3);
        yield return Enter();
        yield return Improve("Imp_WaterDrive", "WaterDrive");
        var wheel = Find("WaterDrive");
        var frame = Find("SpinningFrame");
        Check(wheel.CurrentSpecial1 == 0, "the wheel starts switched off");
        yield return Press(frame, "SF_Select_CordFiber");
        yield return Put("Fibers", 150, frame);
        Check(Inside(frame) == 150, "the frame holds 150 fibers, got " + Inside(frame));

        float rain = Now("RainValue"), full = Water();
        yield return Wait(4);
        float idle = Water() - full;
        Check(Inside(frame) == 150 && Count("CordFiber") == 0, "nothing runs while switched off");
        Look(wheel, "WaterDrive_stopped");
        yield return Inspect(wheel, "wheel_off");
        yield return Press(wheel, "SF_On");
        Look(wheel, "WaterDrive_running");
        yield return Inspect(wheel, "wheel_on");
        float start = Water();
        yield return Wait(4);
        Check(Count("CordFiber") == 8 && Inside(frame) == 138, $"4 ticks of water: {Count("CordFiber")} cord, {Inside(frame)} fibers");
        if (rain == Now("RainValue") && full < 11990f) Check(Mathf.Approximately(Water() - start - idle, -160f), $"4 ticks use 160 water, got {Water() - start - idle}");
        else Logger.LogInfo($"SMOKE water with changing weather: idle {idle}, running {Water() - start}");
        yield return Press(wheel, "SF_Off");
        Look(wheel, "WaterDrive_stopped");
        SetWater(8000f);
        yield return Wait(2);
        Check(Count("CordFiber") == 8, "stops when switched off");

        // 집을 비운 동안에도 틱마다 계산하고, 재료가 떨어지면 물도 그만 써야 한다.
        yield return Press(wheel, "SF_On");
        yield return Leave();
        yield return Wait(40);
        float left = Water();
        yield return Enter();
        Check(Count("CordFiber") == 88 && Inside(Find("SpinningFrame")) == 18, $"40 ticks away: {Count("CordFiber")}/88 cord, {Inside(Find("SpinningFrame"))}/18 fibers");
        Check(Mathf.Approximately(left - Water(), 1600f), $"40 ticks away use 1600 water, got {left - Water()}");
        yield return Shot("back_home");
        yield return Leave();
        yield return Wait(30);
        left = Water();
        yield return Enter();
        Check(Count("CordFiber") == 100 && Inside(Find("SpinningFrame")) == 0, $"runs out of fibers: {Count("CordFiber")}/100 cord, {Inside(Find("SpinningFrame"))} left");
        Check(Mathf.Approximately(left - Water(), 240f), $"only 6 of 30 ticks use water, got {left - Water()}");
        Look(Find("SpinningFrame"), "SpinningFrame_empty");
        Look(Find("WaterDrive"), "WaterDrive_stopped");

        // 물이 떨어지면 생산도 멈춘다.
        yield return Put("Fibers", 60, Find("SpinningFrame"));
        yield return Leave();
        yield return Wait(12);
        SetWater(100f);
        yield return Enter();
        Check(Count("CordFiber") == 104 && Inside(Find("SpinningFrame")) == 54 && Mathf.Approximately(Water(), 20f), $"100 water turns twice: {Count("CordFiber")}/104 cord, {Water()} water");
        yield return Inspect(Find("WaterDrive"), "wheel_dry");
        yield return Clear("CordFiber");
    }

    private IEnumerator ByAnimal()
    {
        yield return Press(Find("WaterDrive"), "SF_Remove");
        Check(!Has("WaterDrive"), "the wheel is torn down");
        yield return Improvements("after_teardown");
        Check(Find("Imp_WaterDrive").BlueprintData.CurrentStage == 0, "the wheel can be built again");
        yield return Clear("Plank", "HalfLog", "StickLong", "Rope", "MudBrick", "Clay", "Treenail");
        yield return Improve("Imp_AnimalDrive", "AnimalDrive");
        var gin = Find("AnimalDrive");
        Look(gin, "AnimalDrive_empty");
        yield return Press(gin, "SF_On");
        yield return Inspect(gin, "gin_no_animal");
        yield return Put("GoatTiedMale", 1, gin);
        yield return Put("BoarTiedMale", 1, gin);
        Check(gin.InventoryCount() == 1, "one animal at a time, got " + gin.InventoryCount());
        yield return Clear("BoarTiedMale");
        yield return Give("FeedGoat");
        var feed = gin.CardModel.CardInteractions[0];
        yield return GameManager.PerformCardOnCardAction(feed, Find("FeedGoat"), gin);
        yield return new WaitForSecondsRealtime(1f);
        Check(gin.CurrentFuel > 1000f, "feed goes into the trough, " + gin.CurrentFuel);
        Look(gin, "AnimalDrive_feed");
        gin.CurrentUsageDurability = 300f;
        float fodder = gin.CurrentFuel;
        yield return Leave();
        yield return Wait(40);
        yield return Enter();
        gin = Find("AnimalDrive");
        var goat = Find("GoatTiedMale");
        Check(Count("CordFiber") == 36 && Inside(Find("SpinningFrame")) == 0, $"goat: {Count("CordFiber")}/36 cord, {Inside(Find("SpinningFrame"))} fibers");
        Check(goat.CurrentContainer == gin && goat.CurrentSpoilagePercent > .98f && goat.CurrentUsagePercent > .98f, $"the goat stays fed, {goat.CurrentSpoilagePercent:0.00}/{goat.CurrentUsagePercent:0.00}");
        // 40틱을 사는 데 40, 36틱을 일하는 데 36.
        Check(Mathf.Abs(fodder - gin.CurrentFuel - 76f) <= 2f && Mathf.Abs(300f - gin.CurrentUsageDurability - 76f) <= 2f, $"trough used {fodder - gin.CurrentFuel} fodder, {300f - gin.CurrentUsageDurability} water");
        yield return Inspect(gin, "gin");

        yield return Put("Fibers", 30, Find("SpinningFrame"));
        gin.CurrentFuel = gin.CurrentUsageDurability = 0f;
        goat.CurrentUsageDurability = 73f;
        yield return Wait(6);
        Check(Count("CordFiber") == 36 && Inside(Find("SpinningFrame")) == 30 && Has("GoatTiedMale"), "a thirsty goat refuses to work");
        yield return Inspect(gin, "gin_tired");
        yield return Clear("CordFiber");
    }

    private IEnumerator Reload()
    {
        var frame = Find("SpinningFrame");
        yield return Press(frame, "SF_Select_ClothSmall");
        GM.StartCoroutine(CancelAfter(GM.CurrentTickInfo.z + 19));
        yield return Press(frame, "SF_Manual");
        var state = (Inside(frame), Count("ClothSmall"), frame.CurrentSpecial1, frame.CurrentSpecial2, frame.CurrentSpecial3);
        Check(state == (9, 7, 2f, 1.5f, 1f), "stopped halfway: " + state);
        Check(GameLoad.Instance.SaveGame(0, false), "saves");
        yield return new WaitForSecondsRealtime(1f);
        GameLoad.Instance.LoadGame(0);
        yield return new WaitForSecondsRealtime(1f);
        yield return WaitForGame();
        yield return new WaitForSecondsRealtime(2f);
        frame = Find("SpinningFrame");
        var loaded = (Inside(frame), Count("ClothSmall"), frame.CurrentSpecial1, frame.CurrentSpecial2, frame.CurrentSpecial3);
        Check(loaded == state, "survives a reload: " + loaded);
        Look(frame, "SpinningFrame_cloth");
        Look(Find("FiberCrusher"), "FiberCrusher_empty");
        Check(Find("GoatTiedMale").CurrentContainer == Find("AnimalDrive") && Find("AnimalDrive").CurrentSpecial1 == 1, "the goat is still tethered");
        Check(Water() >= 0f, "the reservoir is still found, " + Water());
        yield return Shot("loaded");
        yield return Spin(frame, "ClothSmall", 9, 3, 0, 6);
    }

    private IEnumerator TearDown()
    {
        yield return Put("Fibers", 5, Find("SpinningFrame"));
        yield return Clear("ClothSmall");
        int fibers = Count("Fibers");
        foreach (var (card, key) in new[] { ("AnimalDrive", "SF_Remove"), ("SpinningFrame", "SF_Dismantle"), ("FiberCrusher", "SF_Dismantle") })
        {
            yield return Press(Find(card), key);
            Check(!Has(card), card + " is torn down");
        }
        Check(Has("GoatTiedMale") && !Find("GoatTiedMale").CurrentContainer, "the goat is let go");
        Check(Count("Fibers") == fibers && fibers == 5, $"fibers come back, {Count("Fibers")}/{fibers}");
        yield return Shot("torn_down");
        yield return Leave();
        yield return Enter();
        Check(Count("Fibers") == 5 && !Has("SpinningFrame"), "still fine after leaving");
    }

    // ---------- 도우미 ----------
    private static GraphicsManager Graphics => MBSingleton<GraphicsManager>.Instance;

    private static int Count(string name) => GM.AllCards.Count(c => c && c.CardModel && !c.Destroyed && c.CardModel.name == name);

    private static int Inside(InGameCardBase card) => card.CardsInInventory.Where(s => s != null && s.CardModel).Sum(s => s.CardAmt);

    private static float Now(string stat) => GM.AllStats.First(s => s.StatModel.name == stat).SimpleCurrentValue;

    private static InGameCardBase Pool => GM.LocationCards.FirstOrDefault(c => c && c.CardModel && !c.Destroyed && c.CardModel.name.StartsWith("WaterReservoir"));

    private static float Water() => !Pool ? -1f : Pool.ContainedLiquid ? Pool.ContainedLiquid.CurrentLiquidQuantity : 0f;

    private static void SetWater(float amount) => Pool.ContainedLiquid.CurrentLiquidQuantity = amount;

    /// <summary>카드에 실제로 그려진 그림이 상태와 맞는지 본다.</summary>
    private void Look(InGameCardBase card, string image)
    {
        var shown = card.CardVisuals ? (Get<UnityEngine.UI.Image>(card.CardVisuals, "CardImage").overrideSprite?.name ?? "-") : card.CurrentImage.name;
        Check(shown == image && card.CurrentImage.name == image, $"{card.CardModel.name} shows {image}, got {shown}/{card.CurrentImage.name}: {card.CardName()} | {card.CardDescription().Replace('\n', '/')}");
    }

    private IEnumerator Inspect(InGameCardBase card, string shot)
    {
        Graphics.InspectCard(card, false);
        yield return Shot(shot);
        Graphics.CloseAllPopups();
        yield return null;
    }

    private static IEnumerator Idle()
    {
        yield return new WaitForSecondsRealtime(.3f);
        for (var t = 0f; t < 60f && GameManager.PerformingAction; t += UnityEngine.Time.unscaledDeltaTime) yield return null;
        yield return new WaitForSecondsRealtime(.4f);
    }

    /// <summary>창을 열고 그 버튼을 눌러 실행한다.</summary>
    private IEnumerator Press(InGameCardBase card, string key)
    {
        foreach (var (name, value) in new[] { ("Hydration", 200f), ("Stamina", 32f), ("Satiation", 90f), ("Wakefulness", 90f), ("Health", 1000f), ("Light", 50f) }) SetStat(name, value);
        Graphics.CloseAllPopups();
        Graphics.InspectCard(card, false);
        yield return null;
        var index = card.CardModel.DismantleActions.FindIndex(a => a.ActionName.LocalizationKey == key);
        var popup = Graphics.CurrentInspectionPopup;
        popup.OnButtonClicked(index, false);
        if (popup.ConfirmPopup && popup.ConfirmPopup.gameObject.activeInHierarchy) AccessTools.Method(typeof(ActionConfirmPopup), "Confirm").Invoke(popup.ConfirmPopup, null);
        yield return Idle();
        Graphics.CloseAllPopups();
        while (GM.CurrentEventCard) yield return Click();
    }

    private static IEnumerator CancelAfter(int tick)
    {
        while (GM.CurrentTickInfo.z < tick) yield return null;
        GM.CancelAction();
    }

    private IEnumerator Put(string name, int amount, InGameCardBase container)
    {
        var add = AccessTools.GetDeclaredMethods(typeof(GameManager)).First(m => m.Name == "AddCard" && m.GetParameters().Length > 15);
        for (var i = 0; i < amount; i++)
        {
            var args = add.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
            args[0] = Card(name);
            args[1] = new SlotInfo(SlotsTypes.Inventory, -2);
            args[2] = GM.CurrentEnvironment;
            args[3] = container;
            args[4] = true;
            args[15] = new Vector2Int(GM.CurrentTickInfo.z, 0);
            args[16] = GM.PrevEnvironment;
            args[17] = GM.CurrentTravelIndex;
            GM.StartCoroutine((IEnumerator)add.Invoke(GM, args));
            if (i % 25 == 24) yield return null;
        }
        yield return new WaitForSecondsRealtime(.8f);
    }

    private IEnumerator Clear(params string[] names)
    {
        var remove = AccessTools.Method(typeof(GameManager), "RemoveCard");
        foreach (var card in GM.AllCards.Where(c => c && c.CardModel && !c.CurrentContainer && names.Contains(c.CardModel.name)).ToArray())
        {
            var args = remove.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
            args[0] = card;
            args[1] = true;
            GM.StartCoroutine((IEnumerator)remove.Invoke(GM, args));
        }
        yield return new WaitForSecondsRealtime(1f);
    }

    private IEnumerator Travel(string door)
    {
        var card = Find(door);
        yield return GameManager.PerformActionAsEnumerator(card.CardModel.DismantleActions[0], card, false);
        yield return WaitForGame();
        while (GM.CurrentEventCard) yield return Click();
    }

    private IEnumerator Enter() { yield return Travel("MudHutEntrance"); Check(GM.CurrentEnvironment.name == "Env_MudHut", "entered the hut"); }
    private IEnumerator Leave() => Travel("MudHutExit");

    private IEnumerator Improvements(string shot)
    {
        Graphics.CloseAllPopups();
        Graphics.InspectCard(GM.CurrentExplorableCard, false);
        Graphics.ExplorationDeckPopup.SelectTab(2);
        yield return Shot(shot);
        Graphics.CloseAllPopups();
        yield return null;
    }

    /// <summary>재료와 도구를 바닥에 놓고 원작의 '필요한 물품 채우기'로 넣는다.</summary>
    private IEnumerator Fill(InGameCardBase plan)
    {
        var stage = plan.BlueprintData.CurrentStage;
        var needs = plan.CardModel.BlueprintStages[stage].RequiredElements;
        foreach (var item in needs)
        {
            for (var i = 0; i < item.GetQuantity; i++) GameManager.GiveCard(item.AllCards.First(c => c), false);
            yield return new WaitForSecondsRealtime(.4f);
        }
        Graphics.CloseAllPopups();
        Graphics.InspectCard(plan, false);
        yield return null;
        Graphics.BlueprintPopup.AutoFill();
        yield return new WaitForSecondsRealtime(1f);
        var filled = string.Join(", ", needs.Select((e, i) => $"{e.GetName} {plan.CardsInInventory[i].CardAmt}/{e.GetQuantity}"));
        Check(!needs.Where((e, i) => plan.CardsInInventory[i].CardAmt != e.GetQuantity).Any(), $"{plan.CardModel.name} stage {stage} is filled: {filled}");
    }

    private IEnumerator PressBuild(string shot = null, bool ready = true)
    {
        SetStat("Light", 50f);
        if (shot != null) yield return Shot(shot);
        var button = Get<DismantleActionButton>(Graphics.BlueprintPopup, "BuildButton");
        Check(button.Interactable == ready, $"the build button is {(ready ? "ready" : "blocked")}");
        Graphics.BlueprintPopup.OnButtonClicked(-2, false);
        yield return Idle();
        yield return new WaitForSecondsRealtime(1f);
        Graphics.CloseAllPopups();
    }

    private IEnumerator Improve(string plan, string result)
    {
        var steps = Card(plan).BlueprintStages.Length;
        for (var i = Find(plan).BlueprintData.CurrentStage; i < steps; i++)
        {
            Check(Find(plan).BlueprintData.CurrentStage == i, $"{plan} is at stage {i}");
            if (Find(plan).CardsInInventory.All(s => s == null || !s.CardModel)) yield return Fill(Find(plan));
            else { Graphics.CloseAllPopups(); Graphics.InspectCard(Find(plan), false); yield return null; }
            yield return PressBuild(i == 0 ? plan : null);
        }
        yield return Idle();
        Check(Count(result) == 1, $"{plan} makes one {result}, got {Count(result)}");
    }

    private IEnumerator Build(string plan, string result)
    {
        GameManager.MakeBlueprintAvailable(Card(plan));
        yield return new WaitForSecondsRealtime(1f);
        var model = GM.BlueprintModelCards.Contains(Card(plan)) ? GM.AllCards.FirstOrDefault(c => c && c.CardModel == Card(plan)) : null;
        Check(model, plan + " is in the blueprint list");
        yield return GameManager.PerformActionAsEnumerator(model.DismantleActions[0], model, false);
        yield return Idle();
        InGameCardBase Site() => GM.AllCards.FirstOrDefault(c => c && c.CardModel == Card(plan) && c.CurrentSlotInfo.SlotType != SlotsTypes.Blueprint);
        for (var i = 0; i < Card(plan).BlueprintStages.Length; i++)
        {
            Check(Site() && Site().BlueprintData.CurrentStage == i, $"{plan} is at stage {i}");
            yield return Fill(Site());
            yield return PressBuild(i == 0 ? plan : null);
        }
        yield return Idle();
        Check(Count(result) == 1 && !Site(), $"{plan} makes one {result}, got {Count(result)}");
        yield return Clear(Card(plan).BlueprintStages.SelectMany(s => s.RequiredElements).SelectMany(e => e.AllCards).Where(c => c).Select(c => c.name).ToArray());
    }

    private IEnumerator Wait(int ticks, bool feed = true)
    {
        for (var i = 0; i < ticks; i++)
        {
            foreach (var (name, value) in new[] { ("Hydration", 200f), ("Stamina", 32f), ("Stress", 0f), ("Nausea", 0f), ("Wakefulness", 90f), ("Health", 1000f) }) SetStat(name, value);
            if (feed) SetStat("Satiation", 90f);
            foreach (var stat in GM.AllStats.Where(x => x.StatModel.name.EndsWith("RaidCounter"))) stat.CurrentBaseValue = 0f;
            var ticking = true;
            GM.StartCoroutine(Tick(() => ticking = false));
            for (var waited = 0f; ticking; waited += UnityEngine.Time.unscaledDeltaTime)
            {
                yield return null;
                if (waited < 15f) continue;
                Logger.LogWarning("SMOKE stuck: " + Blockers());
                waited = 0f;
                var popup = MBSingleton<GraphicsManager>.Instance.ActionHighlightPopup.gameObject;
                if (popup.activeSelf) popup.SetActive(false);
                if (GM.CurrentEventCard) { yield return Click(); }
            }
            while (GM.CurrentEventCard)
            {
                yield return Click();
            }
        }
        yield return new WaitForSecondsRealtime(.5f);
    }

    private static IEnumerator Tick(Action done)
    {
        yield return (IEnumerator)AccessTools.Method(typeof(GameManager), "SpendDaytimePoints")
            .Invoke(GM, new object[] { 1, true, false, true, null, FadeToBlackTypes.None, "", false, false, null, null, null });
        done();
    }

    /// <summary>시간이 흐르지 않을 때 무엇이 막고 있는지 남긴다.</summary>
    private static string Blockers()
    {
        var g = MBSingleton<GraphicsManager>.Instance;
        return $"event {(GM.CurrentEventCard ? GM.CurrentEventCard.CardModel.name : "-")}, queued {string.Join("+", GM.QueuedCardActions.Select(q => $"{q.OnCard?.CardModel?.name}:{(string)q.Action.ActionName}"))}, "
            + $"highlight {g.ActionHighlightPopup.gameObject.activeSelf}, encounter {g.EncounterPopupWindow.gameObject.activeSelf}, over {GameOverMenu.IsGameOver}/{EndgameMenu.IsGameOver}";
    }

    private IEnumerator Click()
    {
        yield return new WaitForSecondsRealtime(.5f);
        var popup = FindObjectsOfType<InspectionPopup>().FirstOrDefault(p => p.CurrentCard && p.CurrentCard == GM.CurrentEventCard);
        if (popup) popup.OnButtonClicked(0, false);
        yield return new WaitForSecondsRealtime(.5f);
    }

    private static CardData Card(string name) => GameLoad.Instance.DataBase.AllData.OfType<CardData>().First(c => c.name == name);

    private static InGameCardBase Find(string name) => GM.AllCards.First(c => c && c.CardModel && c.CardModel.name == name);

    private IEnumerator Give(string name, bool complete = false)
    {
        GameManager.GiveCard(Card(name), complete);
        yield return new WaitForSecondsRealtime(.4f);
        Check(Has(name), "gave " + name);
    }

    private static void SetStat(string name, float value)
    {
        var stat = GM.AllStats.FirstOrDefault(s => s.StatModel.name == name);
        if (stat) stat.CurrentBaseValue = value;
    }

    private static IEnumerator WaitForGame()
    {
        while (AsyncLoading.Loading || !GM || !GM.CurrentEnvironment || GameManager.PerformingAction && !GM.CurrentEventCard) yield return null;
        yield return new WaitForSecondsRealtime(1f);
    }

    private static bool Has(string name) => GM.AllCards.Any(c => c && c.CardModel && c.CardModel.name == name);

    private void Check(bool ok, string what) => Logger.Log(ok ? BepInEx.Logging.LogLevel.Info : BepInEx.Logging.LogLevel.Error, $"SMOKE {(ok ? "ok" : "NG")}: {what}");
}
