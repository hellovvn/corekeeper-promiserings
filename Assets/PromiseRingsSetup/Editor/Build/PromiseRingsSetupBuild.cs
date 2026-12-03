// PromiseRings setup, phase 2: does the Editor clicking for you.
//   CreateModAndItem  = Mod SDK Window "Create Mod" + "Require for multiplayer" + CoreLib dependency,
//                       rename Scripts~ -> Scripts, build the 30 ring prefabs,
//                       their EntityAuthoringDataBlocks and TextDataBlocks (name + tooltip).
//   BuildAndInstall   = Mod SDK Window "Build and Install Mod".
// Run headless:
//   Unity.exe -batchmode -projectPath <project> -executeMethod PromiseRingsSetup.Setup.CreateModAndItem -quit
//   Unity.exe -batchmode -projectPath <project> -executeMethod PromiseRingsSetup.Setup.BuildAndInstall -quit
// Each step skips itself if already done, so re-running is safe.
// Editor-only and outside Assets/PromiseRings, so it never ships with the mod.
using System.IO;
using CoreLib.Submodule.EquipmentSlot.Component;
using PugMod;
using UnityEditor;
using UnityEngine;

namespace PromiseRingsSetup
{
    public static class Setup
    {
        const string ModName = "PromiseRings";
        const string ModDir = "Assets/" + ModName;
        const string DataDir = ModDir + "/Data";
        // The rings: every stone shape in every colour (30 items). Internal names must match
        // PromiseRingsMod.RingObjectName and the sprite file names from
        // tools/make_ring_perspective.py --install, and must never change once people have
        // them in saves (from the Workshop release on). Each has its own icon, prefab and text.
        static readonly (string id, string title)[] Shapes =
        {
            ("Heart", "Heart"), ("Star", "Star"), ("Moon", "Moon"), ("Bow", "Bow"), ("Note", "Music Note"),
        };
        // Rarity sets the name colour in the tooltip: Epic = pink/purple, Rare = blue
        // (both seen in game); Uncommon (green) and Legendary (orange) not checked in game yet.
        // Glow = the game's LightSourceAuthoring "glows when held in hand" light, like glowing
        // plants, in a soft version of the stone's colour (fully saturated was far too strong
        // in game). No drawn aura on the icon.
        static readonly (string id, Rarity rarity, Color glow)[] Colours =
        {
            ("Pink", Rarity.Epic, new Color(1f, 0.66f, 0.82f)),
            ("Blue", Rarity.Rare, new Color(0.38f, 0.86f, 0.95f)),
            ("Green", Rarity.Uncommon, new Color(0.56f, 0.95f, 0.6f)),
            ("Yellow", Rarity.Legendary, new Color(1f, 0.88f, 0.5f)),
            ("Purple", Rarity.Epic, new Color(0.8f, 0.64f, 1f)),
            ("Teal", Rarity.Rare, new Color(0.4f, 1f, 0.78f)),
        };

        static string ItemName(string shape, string colour) => $"PromiseRing{shape}{colour}";

        static System.Collections.Generic.IEnumerable<(string name, string title, Rarity rarity, Color glow)> Items()
        {
            foreach (var (shape, shapeTitle) in Shapes)
                foreach (var (colour, rarity, glow) in Colours)
                    yield return (ItemName(shape, colour), $"{colour} {shapeTitle} Promise Ring", rarity, glow);
        }

        // How the game uses this (read from LightSourceConverter / ConditionsEffectsHandler):
        // handGlow becomes ActAsLightSourceWhenHeldInHandCD with range = round(intensity), and
        // range is the light's radius in tiles. It's merged with the player's other glow
        // sources, weighted by range^2. So "intensity" here = radius in whole tiles.
        // (1 tile was too small to notice next to the player's normal light.)
        const float GlowIntensity = 3f;
        // Recipe ingredients for each ring (milestone 2). Names are the game's ObjectID names;
        // the game turns them into IDs with API.Authoring.GetObjectID, like the SDK's
        // MyNewSword example ("Wood"). Which workbench crafts them is set in code
        // (Scripts/JewelryWorkbenchRecipes.cs), because that workbench belongs to the game.
        static readonly (string objectName, int amount)[] Recipe =
        {
            ("HeartBerry", 5),
            ("AncientGemstone", 1),
        };
        // CoreLib object type that makes the rings usable (milestone 3). Must equal
        // PromiseRingSlot.ObjectTypeId in the mod's scripts.
        const string RingObjectType = "PromiseRings:PromiseRing";
        // Mod name of CoreLib, as listed in its own metadata. The game loads it before us.
        const string CoreLibModName = "CoreLib";
        // Old items, removed if still present: the original single ring, and the pink and blue
        // rings from before milestone 9 (now PromiseRingHeartPink / PromiseRingHeartBlue).
        static readonly string[] LegacyItems = { "FriendshipRing", "FriendshipRingPink", "FriendshipRingBlue" };

        static string PrefabPath(string item) => $"{ModDir}/Prefabs/{item}.prefab";
        static string SpritePath(string item) => $"{ModDir}/Art/{item}.png";

        const string Description =
            "\"Wherever you are, I'll find you.\"\n" +
            "Stand beside the one you love and use your rings together to bind them as one.\n" +
            "Once bound, it teleports you to your partner's side, however far apart you've wandered. (Cooldown: 5 minutes)\n" +
            "While your hearts are close, you both slowly heal.";

        // The game's 13 LanguageDataBlock addresses (low, high), copied from the SDK's
        // official Examples (Workbench/Data/TextDataBlock/Items/MyNewSword1.asset).
        // The third one is the primary language (English); it's the example's m_prevImportPrimaryEntry.
        static readonly long[,] Languages =
        {
            { 8319415704751845611, -6023042414290333943 },
            { -2957573344710624914, 6297677370195620808 },
            { 681352171529052915, 2314507893210082619 },
            { 6040640903323332866, 4472318406855671320 },
            { 5554070574462901973, -3923471906115629047 },
            { 4644340974835219079, -8672482724880852038 },
            { -7722434995445778156, 2655981564484923289 },
            { -2052239290651699458, -8389256263833660117 },
            { 7851011593462244222, 4794823751170882376 },
            { -998452581336238672, -1236628366252422438 },
            { 555117963105384372, 3194402766475108890 },
            { 7837645069971566515, 4238944138262099067 },
            { 7031320391619404414, 5017443214120506826 },
        };
        const int PrimaryLanguage = 2;

        public static void CreateModAndItem()
        {
            CreateMod();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            UseModDataContext();
            RemoveLegacyItems();
            foreach (var (item, title, rarity, glow) in Items())
            {
                var prefab = CreatePrefab(item);
                SetRarity(prefab, rarity);
                SetIcons(prefab, item);
                SetHeldGlow(prefab, glow);
                SetRecipe(prefab);
                SetUsable(prefab);
                CreateAuthoringDataBlock(prefab, item);
                CreateText("Items", item, title, Description);
            }
            // Milestone 6: the buff's name in the buff bar (term "Conditions/<BuffId>").
            CreateText("Conditions", SweetheartsBuffId, SweetheartsText, "");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Log("CreateModAndItem done");
        }

        // ---- Create Mod -------------------------------------------------------------------

        static void CreateMod()
        {
            var settingsPath = $"{ModDir}/{ModName}.asset";
            var settings = AssetDatabase.LoadAssetAtPath<ModBuilderSettings>(settingsPath);
            if (settings == null)
            {
                settings = ModBuilderWindow.CreateNewMod(ModName);
                if (settings == null) Fail("CreateNewMod returned null");
                Log($"Created mod at {ModDir}");
            }
            // = the "Require for multiplayer" toggle (CreateMod.cs sets exactly this)
            settings.metadata.requiredOn = ModMetadata.ModExistsOn.ClientAndServer;
            // = adding CoreLib under "Dependencies" (required): the game refuses to load us
            // without it and loads it first, so our EarlyInit can use it.
            settings.metadata.dependencies ??= new System.Collections.Generic.List<ModMetadata.Dependency>();
            if (!settings.metadata.dependencies.Exists(d => d.modName == CoreLibModName))
            {
                settings.metadata.dependencies.Add(new ModMetadata.Dependency { modName = CoreLibModName, required = true });
                Log("Added CoreLib dependency");
            }
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);

            var staged = Path.Combine(ModDir, "Scripts~");
            var scripts = Path.Combine(ModDir, "Scripts");
            if (Directory.Exists(staged) && !Directory.Exists(scripts))
            {
                Directory.Move(staged, scripts);
                Log("Renamed Scripts~ -> Scripts");
            }
        }

        static void UseModDataContext()
        {
            ScriptableDataEditorUtility.CacheContexts();
            if (!ScriptableDataEditorUtility.TryGetContextOfDirectory(DataDir, out var ctx))
                Fail($"No Scriptable Data context for {DataDir}");
            ScriptableDataEditorUtility.SetContext(ctx);
        }

        // ---- Prefab -----------------------------------------------------------------------

        static GameObject CreatePrefab(string item)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(item));
            if (existing != null) { Log($"Prefab {item} already exists"); return existing; }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath(item));
            if (sprite == null) Fail($"No sprite at {SpritePath(item)} (check its import settings)");

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath(item)));
            var go = new GameObject(item);
            try
            {
                var obj = go.AddComponent<ObjectAuthoring>();
                obj.objectName = item;
                obj.initialAmount = 1;
                obj.objectType = ObjectType.NonUsable; // replaced at load by ModObjectTypeAuthoring (SetUsable)
                obj.rarity = Rarity.Epic;

                var inv = go.AddComponent<InventoryItemAuthoring>();
                inv.icon = sprite;
                inv.smallIcon = sprite;
                inv.isStackable = false;
                inv.requiredObjectsToCraft = new System.Collections.Generic.List<InventoryItemAuthoring.CraftingObject>();

                var loc = go.AddComponent<LocalizationAuthoring>();
                loc.termKey = item;

                var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(item), out bool ok);
                if (!ok || prefab == null) Fail("SaveAsPrefabAsset failed");
                Log($"Created prefab {PrefabPath(item)}");
                return prefab;
            }
            finally { Object.DestroyImmediate(go); }
        }

        static void SetRarity(GameObject prefab, Rarity rarity)
        {
            var obj = prefab.GetComponent<ObjectAuthoring>();
            if (obj.rarity == rarity) return;
            obj.rarity = rarity;
            EditorUtility.SetDirty(obj);
            PrefabUtility.SavePrefabAsset(prefab);
            Log($"{prefab.name} rarity -> {rarity}");
        }

        // icon = inventory/hotbar; smallIcon = held in hand / dropped (kept as a separate file
        // so the two can differ again, e.g. an aura on the inventory icon only).
        static void SetIcons(GameObject prefab, string item)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath(item));
            var held = AssetDatabase.LoadAssetAtPath<Sprite>($"{ModDir}/Art/{item}Held.png");
            if (icon == null || held == null) Fail($"Missing sprite for {item} (icon or Held)");
            var inv = prefab.GetComponent<InventoryItemAuthoring>();
            if (inv.icon == icon && inv.smallIcon == held) return;
            inv.icon = icon;
            inv.smallIcon = held;
            EditorUtility.SetDirty(inv);
            PrefabUtility.SavePrefabAsset(prefab);
            Log($"{item}: icon + smallIcon set");
        }

        static void SetHeldGlow(GameObject prefab, Color color)
        {
            var light = prefab.GetComponent<LightSourceAuthoring>();
            if (light == null) light = prefab.AddComponent<LightSourceAuthoring>();
            light.glowsWhenHeldInHand = true;
            light.handGlow = new LightSourceAuthoring.LightSourceData { color = color, intensity = GlowIntensity };
            EditorUtility.SetDirty(light);
            PrefabUtility.SavePrefabAsset(prefab);
            Log($"{prefab.name} glows when held ({color}, intensity {GlowIntensity})");
        }

        static void SetRecipe(GameObject prefab)
        {
            var inv = prefab.GetComponent<InventoryItemAuthoring>();
            inv.requiredObjectsToCraft = new System.Collections.Generic.List<InventoryItemAuthoring.CraftingObject>();
            foreach (var (objectName, amount) in Recipe)
                inv.requiredObjectsToCraft.Add(new InventoryItemAuthoring.CraftingObject { objectName = objectName, amount = amount });
            EditorUtility.SetDirty(inv);
            PrefabUtility.SavePrefabAsset(prefab);
            Log($"{prefab.name} recipe: {string.Join(" + ", System.Array.ConvertAll(Recipe, r => $"{r.amount} {r.objectName}"))}");
        }

        // Milestone 3: CoreLib swaps the item's object type for our own when the game loads it,
        // which gives the ring its own equipment slot (PromiseRingSlot) and right-click use.
        static void SetUsable(GameObject prefab)
        {
            var type = prefab.GetComponent<ModObjectTypeAuthoring>();
            if (type != null && type.objectTypeId == RingObjectType) return;
            if (type == null) type = prefab.AddComponent<ModObjectTypeAuthoring>();
            type.objectTypeId = RingObjectType;
            EditorUtility.SetDirty(type);
            PrefabUtility.SavePrefabAsset(prefab);
            Log($"{prefab.name} object type -> {RingObjectType}");
        }

        // ---- EntityAuthoringDataBlock (same as PugMod > Prefab Migration, for just our prefab)

        static void CreateAuthoringDataBlock(GameObject prefab, string item)
        {
            var objectAuthoring = prefab.GetComponent<ObjectAuthoring>();
            if (objectAuthoring.authoringRef.hasAddress) { Log($"EntityAuthoringDataBlock for {item} already linked"); return; }

            if (!ScriptableDataEditorUtility.TryAddDataBlock<EntityAuthoringDataBlock>(null, item, false, out var block))
                ScriptableDataEditorUtility.TryFindDataBlock(item, out block);
            if (block == null) Fail("Could not create EntityAuthoringDataBlock");

            block.prefab = prefab;
            EditorUtility.SetDirty(block);

            using (var so = new SerializedObject(objectAuthoring))
            {
                ScriptableDataEditorUtility.SetDataBlock(so.FindProperty("authoringRef"), block);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(objectAuthoring);
            PrefabUtility.SavePrefabAsset(prefab);
            Log($"Created EntityAuthoringDataBlock {AssetDatabase.GetAssetPath(block)}");
        }

        // ---- TextDataBlock (name + tooltip) ----------------------------------------------

        // Must match Sweethearts.BuffId (the game condition slot the buff uses).
        const string SweetheartsBuffId = "AffixUnused3";
        // {0} = health per second, filled in by the game's buff tooltip.
        const string SweetheartsText = "Sweethearts: {0} health per second";

        static void CreateText(string header, string item, string title, string description)
        {
            if (!ScriptableDataEditorUtility.TryAddDataBlock<TextDataBlock>(header, item, false, out var text))
                ScriptableDataEditorUtility.TryFindDataBlock(header, item, out text);
            if (text == null) Fail("Could not create TextDataBlock");

            using (var so = new SerializedObject(text))
            {
                so.FindProperty("m_header").stringValue = header;
                so.FindProperty("m_shouldBeLocalized").boolValue = true;

                var keys = so.FindProperty("m_localizedTexts.keys");
                var values = so.FindProperty("m_localizedTexts.values");
                int n = Languages.GetLength(0);
                keys.arraySize = n;
                values.arraySize = n;
                for (int i = 0; i < n; i++)
                {
                    SetAddress(keys.GetArrayElementAtIndex(i), i);
                    FillEntry(values.GetArrayElementAtIndex(i), i, title, description);
                }
                // = "Mark Localization as Up-To-Date"
                FillEntry(so.FindProperty("m_prevImportPrimaryEntry"), PrimaryLanguage, title, description);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(text);
            Log($"Wrote TextDataBlock {AssetDatabase.GetAssetPath(text)}");
        }

        static void SetAddress(SerializedProperty address, int lang)
        {
            address.FindPropertyRelative("m_low").longValue = Languages[lang, 0];
            address.FindPropertyRelative("m_high").longValue = Languages[lang, 1];
        }

        static void FillEntry(SerializedProperty entry, int lang, string title, string description)
        {
            SetAddress(entry.FindPropertyRelative("m_language.m_address"), lang);
            // Same English text for every language, so nobody sees a blank tooltip.
            entry.FindPropertyRelative("title").stringValue = title;
            entry.FindPropertyRelative("description").stringValue = description;
        }

        // ---- Remove old items that were replaced or renamed --------------------------------

        static void RemoveLegacyItems()
        {
            foreach (var item in LegacyItems)
            {
                var paths = new[]
                {
                    PrefabPath(item),
                    SpritePath(item),
                    $"{ModDir}/Art/{item}Held.png",
                    $"{DataDir}/EntityAuthoringDataBlock/{item}.asset",
                    $"{DataDir}/TextDataBlock/Items/{item}.asset",
                };
                foreach (var p in paths)
                {
                    if (AssetDatabase.LoadMainAssetAtPath(p) != null && AssetDatabase.DeleteAsset(p))
                        Log($"Removed old {p}");
                }
            }
            ScriptableDataEditorUtility.InvalidateDataBlockCache();
        }

        // ---- Build and Install ------------------------------------------------------------

        public static void BuildAndInstall()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ModBuilderSettings>($"{ModDir}/{ModName}.asset");
            if (settings == null) Fail("Mod not created yet, run CreateModAndItem first");

            // The networking code Unity generates for our RPCs (messages, teleport, effects) only
            // exists in Temp/ while this Editor session has compiled the mod's scripts, and Temp/
            // is wiped when Unity quits. The SDK's builder copies it from there and silently skips
            // it if it's missing, which ships a mod whose messages and teleports never arrive.
            // So refuse to build without it: run the build in the same session that compiled the
            // scripts (e.g. right after changing one), not after another headless run.
            int generated = 0;
            foreach (var dir in new[] { "GeneratedCode", "NetCodeGenerated" })
            {
                var path = Path.Combine(Application.dataPath, "..", "Temp", dir, ModName);
                if (Directory.Exists(path)) generated += Directory.GetFiles(path, "*", SearchOption.AllDirectories).Length;
            }
            if (generated == 0)
                Fail("No generated RPC code in Temp/GeneratedCode/" + ModName + ": the mod's scripts weren't compiled " +
                     "in this Unity session. Run the build in the same session as the compile (e.g. right after changing a mod script).");
            Log($"{generated} generated code file(s) found");

            var gamePath = System.Environment.GetEnvironmentVariable("CK_GAME_PATH");
            if (string.IsNullOrEmpty(gamePath)) gamePath = Import.DefaultGamePath;
            var modsDir = Path.Combine(gamePath, "CoreKeeper_Data", "StreamingAssets", "Mods");
            Directory.CreateDirectory(modsDir);

            bool result = false;
            ModBuilder.BuildMod(settings, modsDir, ok => result = ok);
            if (!result) Fail("BuildMod failed (see errors above)");
            Log($"Installed to {Path.Combine(modsDir, ModName)}");
        }

        static void Log(string msg) => Debug.Log($"[PromiseRingsSetup] {msg}");

        static void Fail(string msg)
        {
            Debug.LogError($"[PromiseRingsSetup] FAILED: {msg}");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            throw new System.Exception(msg);
        }
    }
}
