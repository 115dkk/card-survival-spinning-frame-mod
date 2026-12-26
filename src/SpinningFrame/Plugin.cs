using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace SpinningFrame;

[BepInPlugin("115dkk.SpinningFrame", "SpinningFrame", "0.1.0")]
public class Plugin : BaseUnityPlugin
{
    internal static ManualLogSource Log;
    internal static string Folder;

    private void Awake()
    {
        Log = Logger;
        Folder = Path.GetDirectoryName(Info.Location);
        var harmony = new Harmony("115dkk.SpinningFrame");
        ModLanguage.Init(harmony, Folder);
        harmony.PatchAll(typeof(Plugin));
        harmony.PatchAll(typeof(Content));
        harmony.PatchAll(typeof(Machine));
        harmony.PatchAll(typeof(Drives));
        harmony.PatchAll(typeof(Crusher));
        GameManager.OnActionPerformed += Machine.AfterAction;
        GameManager.OnCardSpawned += Machine.Created;
    }

    [HarmonyPostfix, HarmonyPriority(Priority.Last)]
    [HarmonyPatch(typeof(GameLoad), nameof(GameLoad.LoadGameFilesData))]
    private static void AfterDataLoaded()
    {
        try
        {
            Content.Install();
        }
        catch (Exception e)
        {
            Log.LogError(e);
        }
    }
}
