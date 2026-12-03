// PromiseRings setup, phase 2: does the Editor clicking for you.
//   CreateModAndItem  = Mod SDK Window "Create Mod" + "Require for multiplayer" + CoreLib dependency,
//                       rename Scripts~ -> Scripts, build the pink + blue ring prefabs,
//                       their EntityAuthoringDataBlocks and TextDataBlocks (name + tooltip),
//                       and the Keepsake Bench (CoreLib WorkbenchDefinition + sprite skin + text).
//   BuildAndInstall   = Mod SDK Window "Build and Install Mod".
// Run headless:
//   Unity.exe -batchmode -projectPath <project> -executeMethod PromiseRingsSetup.Setup.CreateModAndItem -quit
//   Unity.exe -batchmode -projectPath <project> -executeMethod PromiseRingsSetup.Setup.BuildAndInstall -quit
// Each step skips itself if already done, so re-running is safe.
// Editor-only and outside Assets/PromiseRings, so it never ships with the mod.
using System.IO;
using System.Collections.Generic;
using CoreLib.Submodule.Entity;
using CoreLib.Submodule.EquipmentSlot.Component;
using Pug.Sprite;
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
        // The rings. Internal names must match PromiseRingsMod.RingObjectNames and must never
        // change once people have them in saves. Each has its own icon, prefab and text.
        // (The internal names say "FriendshipRing" for save compatibility; players see "Promise Ring".)
        // Rarity sets the name colour in the tooltip: Epic = pink/purple, Rare = blue.
        // Glow = the game's LightSourceAuthoring "glows when held in hand" light, like glowing
        // plants; no drawn aura on the icon.
        static readonly (string name, string title, Rarity rarity, Color glow)[] Items =
        {
            // pastel pink / soft teal-blue (fully saturated was far too strong in game)
            ("FriendshipRingPink", "Pink Promise Ring", Rarity.Epic, new Color(1f, 0.66f, 0.82f)),
            ("FriendshipRingBlue", "Blue Promise Ring", Rarity.Rare, new Color(0.38f, 0.86f, 0.95f)),
        };
        // How the game uses this (read from LightSourceConverter / ConditionsEffectsHandler):
        // handGlow becomes ActAsLightSourceWhenHeldInHandCD with range = round(intensity), and
        // range is the light's radius in tiles. It's merged with the player's other glow
        // sources, weighted by range^2. So "intensity" here = radius in whole tiles.
        // (1 tile was too small to notice next to the player's normal light.)
        const float GlowIntensity = 3f;
        // Recipe ingredients for each ring (milestone 2). Names are the game's ObjectID names;
        // the game turns them into IDs with API.Authoring.GetObjectID, like the SDK's
        // MyNewSword example ("Wood"). They're crafted at the Keepsake Bench (below).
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
        // The original single ring (before the pink/blue split); removed if still present.
        const string LegacyItem = "FriendshipRing";

        static string PrefabPath(string item) => $"{ModDir}/Prefabs/{item}.prefab";
        static string SpritePath(string item) => $"{ModDir}/Art/{item}.png";

        const string Description =
            "\"Wherever you are, I'll find you.\"\n" +
            "Stand beside the one you love and use your rings together to bind them as one.\n" +
            "Once bound, it teleports you to your partner's side, however far apart you've wandered. (Cooldown: 5 minutes)\n" +
            "While your hearts are close, you both slowly heal.\n" +
            "Made at the Keepsake Bench.";

        // ---- Keepsake Bench (milestone 8) ----
        // Internal name: must match PromiseRingsMod.KeepsakeBenchId and must never change once
        // people have the bench in saves. No ':' so the item text is simply "Items/<id>".
        const string BenchId = "PromiseRingsKeepsakeBench";
        const string BenchTitle = "Keepsake Bench";
        const string BenchDescription = "A velvet-lined bench where Promise Rings are made.";
        // Crafted at the Basic Workbench (added in Scripts/KeepsakeBenchRecipes.cs, which also
        // makes it free while TestMode is on).
        static readonly (string objectName, int amount)[] BenchRecipe =
        {
            ("Wood", 8),
            ("CopperBar", 3),
            ("Fiber", 5),
        };
        // CoreLib's placed workbench sprite (the target of CoreLib's own WorkbenchRootSkin.asset).
        // Our SpriteAssetSkin swaps its four rotation views for ours.
        const long CoreLibWorkbenchSpriteLow = 2464823251674967291;
        const long CoreLibWorkbenchSpriteHigh = 1246935150965431416;
        const string BenchSkinName = "KeepsakeBenchSkin";
        const string BenchDefinitionPath = ModDir + "/Workbenches/KeepsakeBench.asset";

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
            RemoveLegacyItem();
            foreach (var (item, title, rarity, glow) in Items)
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
            CreateKeepsakeBench();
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

        // icon = inventory/hotbar (with the soft aura); smallIcon = held in hand / dropped (plain).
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
            Log($"{item}: icon = aura, smallIcon = plain");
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

        // ---- Keepsake Bench (milestone 8) -----------------------------------------------
        // CoreLib's EntityModule builds the bench at load from a WorkbenchDefinition asset in our
        // mod (its template workbench prefab + our icon, recipe, crafting list and sprite skin).

        static void CreateKeepsakeBench()
        {
            var icon = ImportArt($"{ModDir}/Art/KeepsakeBench.png", true);
            // Placed views: 1 px below the sprite's bottom edge sits on the tile, like CoreLib's.
            var down = ImportArt($"{ModDir}/Art/KeepsakeBench_down.png", false);
            var up = ImportArt($"{ModDir}/Art/KeepsakeBench_up.png", false);
            var side = ImportArt($"{ModDir}/Art/KeepsakeBench_side.png", false);
            var side2 = ImportArt($"{ModDir}/Art/KeepsakeBench_side2.png", false);
            var skin = CreateBenchSkin((Texture2D)down, (Texture2D)up, (Texture2D)side, (Texture2D)side2);
            CreateWorkbenchDefinition((Sprite)icon, skin);
            CreateText("Items", BenchId, BenchTitle, BenchDescription);
        }

        // Same import settings as the game's pixel art: 16 px per tile, no smoothing, no compression.
        static Object ImportArt(string path, bool sprite)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) Fail($"Missing {path} (run: python tools/make_keepsake_bench.py --install)");
            importer.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (sprite) importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            Object asset = sprite ? AssetDatabase.LoadAssetAtPath<Sprite>(path) : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (asset == null) Fail($"Could not load {path}");
            return asset;
        }

        static SpriteAssetSkin CreateBenchSkin(Texture2D down, Texture2D up, Texture2D side, Texture2D side2)
        {
            if (!ScriptableDataEditorUtility.TryAddDataBlock<SpriteAssetSkin>(null, BenchSkinName, false, out var skin))
                ScriptableDataEditorUtility.TryFindDataBlock(BenchSkinName, out skin);
            if (skin == null) Fail("Could not create SpriteAssetSkin");

            using (var so = new SerializedObject(skin))
            {
                so.FindProperty("m_targetAssetRef.m_address.m_low").longValue = CoreLibWorkbenchSpriteLow;
                so.FindProperty("m_targetAssetRef.m_address.m_high").longValue = CoreLibWorkbenchSpriteHigh;
                var data = so.FindProperty("m_staticReplacementData");
                SetSpriteData(data.FindPropertyRelative("m_spriteData"), down);
                // Same order as CoreLib's WorkbenchRootSkin: side2, up, side.
                var variants = data.FindPropertyRelative("m_variants");
                variants.arraySize = 3;
                SetSpriteData(variants.GetArrayElementAtIndex(0), side2);
                SetSpriteData(variants.GetArrayElementAtIndex(1), up);
                SetSpriteData(variants.GetArrayElementAtIndex(2), side);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(skin);
            Log($"Wrote SpriteAssetSkin {AssetDatabase.GetAssetPath(skin)}");
            return skin;
        }

        static void SetSpriteData(SerializedProperty data, Texture2D texture)
        {
            data.FindPropertyRelative("texture").objectReferenceValue = texture;
            data.FindPropertyRelative("pivot").vector2Value = new Vector2(0.5f, 1f / texture.height);
            data.FindPropertyRelative("inheritPivot").boolValue = false;
        }

        static void CreateWorkbenchDefinition(Sprite icon, SpriteAssetSkin skin)
        {
            var dir = Path.GetDirectoryName(BenchDefinitionPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(ModDir, Path.GetFileName(dir));
            var def = AssetDatabase.LoadAssetAtPath<WorkbenchDefinition>(BenchDefinitionPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<WorkbenchDefinition>();
                AssetDatabase.CreateAsset(def, BenchDefinitionPath);
            }
            def.workbenchType = WorkbenchType.Simple;
            def.itemID = BenchId;
            def.rarity = Rarity.Common;               // white name
            def.bigIcon = icon;
            def.smallIcon = icon;
            def.bindToRootWorkbench = false;
            def.recipe = new List<InventoryItemAuthoring.CraftingObject>();
            foreach (var (objectName, amount) in BenchRecipe)
                def.recipe.Add(new InventoryItemAuthoring.CraftingObject { objectName = objectName, amount = amount });
            def.canCraft = new List<InventoryItemAuthoring.CraftingObject>();
            foreach (var (item, _, _, _) in Items)
                def.canCraft.Add(new InventoryItemAuthoring.CraftingObject { objectName = item, amount = 1 });
            def.relatedWorkbenches = new List<string>();
            def.refreshRelatedWorkbenchTitles = false;
            using (var so = new SerializedObject(def))
            {
                ScriptableDataEditorUtility.SetDataBlock(so.FindProperty("assetRef"), skin);
                // Crafting window title = the bench's own name.
                var titles = so.FindProperty("titles");
                titles.arraySize = 1;
                titles.GetArrayElementAtIndex(0).FindPropertyRelative("mTerm").stringValue = "Items/" + BenchId;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(def);
            Log($"Wrote WorkbenchDefinition {BenchDefinitionPath} ({BenchId})");
        }

        // ---- Remove the original single "FriendshipRing" (replaced by pink + blue) -------

        static void RemoveLegacyItem()
        {
            var paths = new[]
            {
                PrefabPath(LegacyItem),
                SpritePath(LegacyItem),
                $"{DataDir}/EntityAuthoringDataBlock/{LegacyItem}.asset",
                $"{DataDir}/TextDataBlock/Items/{LegacyItem}.asset",
            };
            foreach (var p in paths)
            {
                if (AssetDatabase.LoadMainAssetAtPath(p) != null && AssetDatabase.DeleteAsset(p))
                    Log($"Removed old {p}");
            }
            ScriptableDataEditorUtility.InvalidateDataBlockCache();
        }

        // ---- Build and Install ------------------------------------------------------------

        public static void BuildAndInstall()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ModBuilderSettings>($"{ModDir}/{ModName}.asset");
            if (settings == null) Fail("Mod not created yet, run CreateModAndItem first");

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
