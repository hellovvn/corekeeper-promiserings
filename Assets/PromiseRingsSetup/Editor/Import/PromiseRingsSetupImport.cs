// PromiseRings setup, phase 1: pull the game's DLLs into the SDK project.
// This does exactly what "PugMod > Open Mod SDK Window > Update SDK > Update Game Files" does,
// but can be run headless:
//   Unity.exe -batchmode -projectPath <project> -executeMethod PromiseRingsSetup.Import.UpdateGameFiles -quit
// Not part of the mod itself (lives outside Assets/PromiseRings, editor-only).
using System.IO;
using PugMod;
using UnityEngine;

namespace PromiseRingsSetup
{
    public static class Import
    {
        public const string DefaultGamePath = @"C:\Program Files (x86)\Steam\steamapps\common\Core Keeper";

        public static void UpdateGameFiles()
        {
            var gamePath = System.Environment.GetEnvironmentVariable("CK_GAME_PATH");
            if (string.IsNullOrEmpty(gamePath)) gamePath = DefaultGamePath;

            if (!File.Exists(Path.Combine(gamePath, "CoreKeeper.exe")))
            {
                Debug.LogError($"[PromiseRingsSetup] CoreKeeper.exe not found in {gamePath}");
                UnityEditor.EditorApplication.Exit(1);
                return;
            }

            ImporterWindow.UpdateFromGamePath(ImporterSettings.Instance, gamePath, out var added);
            Debug.Log($"[PromiseRingsSetup] Imported {added.Count} game assemblies from {gamePath}");
        }
    }
}
