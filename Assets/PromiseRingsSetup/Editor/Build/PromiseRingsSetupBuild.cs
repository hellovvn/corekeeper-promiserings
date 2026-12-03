// PromiseRings setup, phase 2: does the Editor clicking for you.
//   CreateModAndItem  = Mod SDK Window "Create Mod" + "Require for multiplayer" + CoreLib dependency,
//                       rename Scripts~ -> Scripts, build the 60 ring prefabs,
//                       their EntityAuthoringDataBlocks and TextDataBlocks (name + tooltip),
//                       and the Keepsake Bench (one prefab per page from CoreLib's template + sprite skin + text).
//   BuildAndInstall   = Mod SDK Window "Build and Install Mod".
// Run headless:
//   Unity.exe -batchmode -projectPath <project> -executeMethod PromiseRingsSetup.Setup.CreateModAndItem -quit
//   Unity.exe -batchmode -projectPath <project> -executeMethod PromiseRingsSetup.Setup.BuildAndInstall -quit
//   Unity.exe -batchmode -projectPath <project> -executeMethod PromiseRingsSetup.Setup.CreateAndBuild -quit   (both, with the tests in between)
//   Unity.exe -batchmode -projectPath <project> -executeMethod PromiseRingsSetup.Setup.RunTests -quit         (only the tests)
// Each step skips itself if already done, so re-running is safe.
// Editor-only and outside Assets/PromiseRings, so it never ships with the mod.
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CoreLib.Submodule.Entity;
using CoreLib.Submodule.Entity.Component;
using CoreLib.Submodule.EquipmentSlot.Component;
using Pug.Sprite;
using PugMod;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

// The editor tests (Assets/PromiseRingsSetup/Editor/Tests) check the generated rings against these lists.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PromiseRingsSetup.Tests")]

namespace PromiseRingsSetup
{
    public static class Setup
    {
        const string ModName = "PromiseRings";
        internal const string ModDir = "Assets/" + ModName;
        internal const string DataDir = ModDir + "/Data";
        // The rings: every stone shape in every colour (60 items). Internal names must match
        // PromiseRingsMod.RingObjectName and the sprite file names from
        // tools/make_ring_perspective.py --install, and must never change once people have
        // them in saves (from the Workshop release on). Each has its own icon, prefab and text.
        internal static readonly (string id, string title)[] Shapes =
        {
            ("Heart", "Heart"), ("Star", "Star"), ("Moon", "Moon"), ("Bow", "Bow"), ("Note", "Music Note"),
        };
        // Rarity sets the name colour in the tooltip. Every ring is Epic (pink/purple name):
        // the game never lets Legendary items be trashed, and the user wants one name colour.
        // Glow = the game's LightSourceAuthoring "glows when held in hand" light, like glowing
        // plants, in a soft version of the stone's colour (fully saturated was far too strong
        // in game). No drawn aura on the icon. The dropped-ring beam is tinted per colour in
        // Scripts/RingDropEffects.cs.
        // Named after gemstones; id = the colour part of the item ID, title = how players see it.
        internal static readonly (string id, string title, Rarity rarity, Color glow)[] Colours =
        {
            ("Ruby", "Ruby", Rarity.Epic, new Color(1f, 0.45f, 0.55f)),
            ("FireOpal", "Fire Opal", Rarity.Epic, new Color(1f, 0.7f, 0.4f)),
            ("Citrine", "Citrine", Rarity.Epic, new Color(1f, 0.86f, 0.45f)),
            ("RoseQuartz", "Rose Quartz", Rarity.Epic, new Color(1f, 0.66f, 0.82f)),
            ("Pearl", "Pearl", Rarity.Epic, new Color(1f, 0.97f, 0.96f)),
            ("Diamond", "Diamond", Rarity.Epic, new Color(0.78f, 0.92f, 1f)),
            ("Emerald", "Emerald", Rarity.Epic, new Color(0.45f, 0.95f, 0.65f)),
            ("Turquoise", "Turquoise", Rarity.Epic, new Color(0.45f, 1f, 0.95f)),
            ("Sapphire", "Sapphire", Rarity.Epic, new Color(0.45f, 0.62f, 1f)),
            ("Amethyst", "Amethyst", Rarity.Epic, new Color(0.75f, 0.55f, 1f)),
            ("Tanzanite", "Tanzanite", Rarity.Epic, new Color(0.72f, 0.7f, 1f)),
            ("Onyx", "Onyx", Rarity.Epic, new Color(0.7f, 0.68f, 0.82f)),
        };

        internal static string ItemName(string shape, string colour) => $"PromiseRing{shape}{colour}";

        internal static System.Collections.Generic.IEnumerable<(string name, string title, Rarity rarity, Color glow)> Items()
        {
            foreach (var (shape, shapeTitle) in Shapes)
                foreach (var (colour, colourTitle, rarity, glow) in Colours)
                    yield return (ItemName(shape, colour), $"{colourTitle} {shapeTitle} Promise Ring", rarity, glow);
        }

        // How the game uses this (read from LightSourceConverter / ConditionsEffectsHandler):
        // handGlow becomes ActAsLightSourceWhenHeldInHandCD with range = round(intensity), and
        // range is the light's radius in tiles. It's merged with the player's other glow
        // sources, weighted by range^2. So "intensity" here = radius in whole tiles.
        // (1 tile was too small to notice next to the player's normal light.)
        const float GlowIntensity = 3f;
        // Recipe ingredients for each ring (milestone 2). Names are the game's ObjectID names;
        // the game turns them into IDs with API.Authoring.GetObjectID, like the SDK's
        // MyNewSword example ("Wood"). They're crafted at the Keepsake Bench (below).
        internal static readonly (string objectName, int amount)[] Recipe =
        {
            ("HeartBerry", 5),
            ("AncientGemstone", 1),
        };
        // CoreLib object type that makes the rings usable (milestone 3). Must equal
        // PromiseRingSlot.ObjectTypeId in the mod's scripts.
        internal const string RingObjectType = "PromiseRings:PromiseRing";
        // Mod name of CoreLib, as listed in its own metadata. The game loads it before us.
        const string CoreLibModName = "CoreLib";
        // Old items, removed if still present: the original single ring, the pink and blue rings
        // from before milestone 9, and the plain-colour rings (Pink, Blue, ...) that the gemstone
        // colours replaced before release.
        static readonly string[] LegacyItems = OldItems();

        static string[] OldItems()
        {
            var old = new List<string> { "FriendshipRing", "FriendshipRingPink", "FriendshipRingBlue" };
            foreach (var (shape, _) in Shapes)
                foreach (var colour in new[] { "Pink", "Blue", "Green", "Yellow", "Purple", "Teal", "Red" })
                    old.Add(ItemName(shape, colour));
            return old.ToArray();
        }

        internal static string PrefabPath(string item) => $"{ModDir}/Prefabs/{item}.prefab";
        internal static string SpritePath(string item) => $"{ModDir}/Art/{item}.png";

        const string Description =
            "\"Wherever you are, I'll find you.\"\n" +
            "Stand beside the one you love and use your rings together to bind them as one.\n" +
            "Once bound, it teleports you to your partner's side, however far apart you've wandered. (Cooldown: 5 minutes)\n" +
            "While your hearts are close, you both slowly heal.\n" +
            "Made at the Keepsake Bench.";

        // ---- Keepsake Bench (milestone 8) ----
        // Internal name: must match PromiseRingsMod.KeepsakeBenchId and must never change once
        // people have the bench in saves. No ':' so the item text is simply "Items/<id>".
        internal const string BenchId = "PromiseRingsKeepsakeBench";
        internal const string BenchTitle = "Keepsake Bench";
        const string BenchDescription = "A velvet-lined bench where Promise Rings are made.";
        // Crafted at the Basic Workbench (added in Scripts/KeepsakeBenchRecipes.cs, which also
        // makes it free while TestMode is on).
        internal static readonly (string objectName, int amount)[] BenchRecipe =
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
        // Where the benches used to be defined (CoreLib WorkbenchDefinition), removed on setup.
        const string BenchDefinitionPath = ModDir + "/Workbenches/KeepsakeBench.asset";
        // CoreLib's 1-tile workbench template (same one its EntityModule uses).
        const string BenchTemplatePath = "Packages/ck.modding.corelib/CoreLib/Entity/Entity/TemplateWorkbenchEntity.prefab";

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
            // Name shown for the mod in the game's mod list.
            settings.metadata.displayName = "Promise Rings";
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

        // ---- Keepsake Bench (milestone 8) -----------------------------------------------
        // One prefab per page, made from CoreLib's workbench template (see CreateBenchPrefabs),
        // plus our sprite skin for the placed bench and the text.

        static void CreateKeepsakeBench()
        {
            var icon = ImportArt($"{ModDir}/Art/KeepsakeBench.png", true);
            // Placed views: 1 px below the sprite's bottom edge sits on the tile, like CoreLib's.
            var down = ImportArt($"{ModDir}/Art/KeepsakeBench_down.png", false);
            var up = ImportArt($"{ModDir}/Art/KeepsakeBench_up.png", false);
            var side = ImportArt($"{ModDir}/Art/KeepsakeBench_side.png", false);
            var side2 = ImportArt($"{ModDir}/Art/KeepsakeBench_side2.png", false);
            // Hooked up to the bench when the game loads (PromiseRingsMod.SkinKeepsakeBenches).
            CreateBenchSkin((Texture2D)down, (Texture2D)up, (Texture2D)side, (Texture2D)side2);
            RemoveWorkbenchDefinitions();
            CreateBenchPrefabs((Sprite)icon);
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

        // A crafting window holds 6 recipes and the game shows at most 3 windows (18 recipes);
        // more makes it log an error with a stack trace on every open (laggy) and hide the rest.
        // So the rings are split into one page per shape (12 colours = 2 windows), the way CoreLib
        // chains its own root workbench: page 1 (Hearts) is the bench you build and place; the
        // other pages are extra workbench items nobody can craft, listed in page 1's
        // includeCraftedObjectsFromBuildings, which the crafting window switches to with its arrows.
        //
        // Each page is a normal item prefab + EntityAuthoringDataBlock, like the rings, made from
        // CoreLib's workbench template exactly the way CoreLib's EntityModule.AddWorkbenchDefinition
        // does it at load. (CoreLib 5.0.1 builds WorkbenchDefinition benches but never registers
        // them with the game unless some mod binds an item to its root workbench, so they got no
        // ObjectID: they couldn't be crafted or spawned.) CoreLib still finds these prefabs by
        // their SupportsCoreLib component, for the page titles. The sprite skin
        // (ModReskinCondition) is added when the game loads, in PromiseRingsMod.SkinKeepsakeBenches,
        // because that component empties its own list in the Editor.
        static void CreateBenchPrefabs(Sprite icon)
        {
            var template = ImportBenchTemplate();
            try { BuildBenchPages(template, icon); }
            finally { AssetDatabase.DeleteAsset(BenchTemplateCopyPath); }
        }

        // CoreLib's template refers to the game's components by the DLL GUIDs of CoreLib's own
        // Unity project; ours were imported with different ones, so in our Editor they'd all be
        // missing scripts. A DLL component's fileID is a hash of its class name and is the same
        // everywhere, so swapping the GUIDs is enough. (Checked: all 13 fileIDs in the template
        // match these DLLs' classes.)
        static readonly (string theirs, string dll)[] TemplateDllGuids =
        {
            ("3392f4c23e1d8662d749dabb2361ee02", "Pug.ECS.Authoring.dll"),    // InventoryItemAuthoring, MineableAuthoring, ...
            ("f8b40f5d7f8d7c18ee25ec4e04143ad5", "Animation.Authoring.dll"),  // AnimationAuthoring
            ("eafa8b18b36bc2c13769445b0c6b65b1", "Interaction.Authoring.dll"), // Interaction.LocalInteractableAuthoring
        };
        const string BenchTemplateCopyPath = "Assets/PromiseRingsSetup/TemplateWorkbenchEntity.prefab";

        static GameObject ImportBenchTemplate()
        {
            var source = FileUtil.GetPhysicalPath(BenchTemplatePath);
            if (!File.Exists(source)) Fail($"Missing CoreLib's workbench template at {BenchTemplatePath}");
            var yaml = File.ReadAllText(source);
            foreach (var (theirs, dll) in TemplateDllGuids)
            {
                var ours = AssetDatabase.AssetPathToGUID("Assets/Plugins/CoreKeeper/" + dll);
                if (string.IsNullOrEmpty(ours)) Fail($"Game DLL {dll} not imported");
                yaml = yaml.Replace("guid: " + theirs, "guid: " + ours);
            }
            File.WriteAllText(BenchTemplateCopyPath, yaml);
            AssetDatabase.ImportAsset(BenchTemplateCopyPath, ImportAssetOptions.ForceSynchronousImport);
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(BenchTemplateCopyPath);
            if (template == null) Fail("Could not import the workbench template copy");
            foreach (var c in template.GetComponents<Component>())
                if (c == null) Fail("The workbench template still has a missing script");
            if (template.GetComponent<InventoryItemAuthoring>() == null) Fail("Template has no InventoryItemAuthoring");
            return template;
        }

        static void BuildBenchPages(GameObject template, Sprite icon)
        {
            int pages = Shapes.Length;
            var extraPages = new List<string>();
            for (int page = 1; page < pages; page++) extraPages.Add(BenchPageId(page));

            for (int page = 0; page < pages; page++)
            {
                var (shape, shapeTitle) = Shapes[page];
                var id = BenchPageId(page);
                var go = (GameObject)Object.Instantiate(template);
                go.name = id;
                GameObject prefab;
                try
                {
                    // TemplateObject -> ObjectAuthoring (placeable building, CoreLib's workbench graphic)
                    var templateObject = go.GetComponent<TemplateObject>();
                    var obj = templateObject.Convert();
                    Object.DestroyImmediate(templateObject);
                    obj.objectName = id;
                    obj.rarity = Rarity.Common; // white name

                    var inv = go.GetComponent<InventoryItemAuthoring>();
                    inv.icon = icon;
                    inv.smallIcon = icon;
                    inv.requiredObjectsToCraft = new List<InventoryItemAuthoring.CraftingObject>();
                    if (page == 0)
                        foreach (var (objectName, amount) in BenchRecipe)
                            inv.requiredObjectsToCraft.Add(new InventoryItemAuthoring.CraftingObject { objectName = objectName, amount = amount });

                    var loc = go.AddComponent<LocalizationAuthoring>();
                    loc.termKey = id;

                    // Every networked prefab needs its own ghost ID. Derived from the item name so it
                    // stays the same each time the setup runs.
                    SetGhostPrefabId(go, StableGuid(id));

                    var crafting = go.AddComponent<ModCraftingAuthoring>();
                    crafting.craftingType = CraftingType.Simple;
                    crafting.canCraftObjects = new List<InventoryItemAuthoring.CraftingObject>();
                    foreach (var (colour, _, _, _) in Colours)
                        crafting.canCraftObjects.Add(new InventoryItemAuthoring.CraftingObject { objectName = ItemName(shape, colour), amount = 1 });
                    crafting.includeCraftedObjectsFromBuildings = page == 0 ? new List<string>(extraPages) : new List<string>();

                    // Each page shows its own window title ("Heart Rings").
                    go.AddComponent<ModRefreshCraftingBuildingTitles>().refreshBuildingTitles = true;
                    var titleKey = BenchTitleKey(id);
                    var ui = go.AddComponent<ModCraftingUISetting>();
                    int windows = (crafting.canCraftObjects.Count + 5) / 6;
                    using (var so = new SerializedObject(ui))
                    {
                        var titles = so.FindProperty("titles");
                        titles.arraySize = windows;
                        for (int w = 0; w < windows; w++)
                            titles.GetArrayElementAtIndex(w).FindPropertyRelative("mTerm").stringValue = "Items/" + titleKey;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }

                    go.AddComponent<SupportsCoreLib>().bindToRootWorkbench = false;

                    prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(id), out bool ok);
                    if (!ok || prefab == null) Fail($"SaveAsPrefabAsset failed for {id}");
                }
                finally { Object.DestroyImmediate(go); }

                CreateAuthoringDataBlock(prefab, id);
                CreateText("Items", id, BenchTitle, BenchDescription);
                CreateText("Items", BenchTitleKey(id), $"{shapeTitle} Rings", BenchDescription);
                Log($"Wrote bench page {PrefabPath(id)} ({shape} rings)");
            }
        }

        internal static string BenchTitleKey(string id) => id + "Title";

        static void SetGhostPrefabId(GameObject go, string prefabId)
        {
            foreach (var component in go.GetComponents<MonoBehaviour>())
            {
                if (component == null) continue;
                using (var so = new SerializedObject(component))
                {
                    var prop = so.FindProperty("prefabId");
                    if (prop == null || prop.propertyType != SerializedPropertyType.String) continue;
                    prop.stringValue = prefabId;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    return;
                }
            }
            Fail($"{go.name} has no GhostAuthoringComponent");
        }

        static string StableGuid(string name)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
                return new System.Guid(md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes("PromiseRings:" + name))).ToString("N");
        }

        // The benches used to be CoreLib WorkbenchDefinition assets; CoreLib would build a second,
        // broken copy of each if they were left in the mod.
        static void RemoveWorkbenchDefinitions()
        {
            for (int page = 0; page < Shapes.Length; page++)
            {
                var path = BenchPagePath(page);
                if (AssetDatabase.LoadMainAssetAtPath(path) != null && AssetDatabase.DeleteAsset(path))
                    Log($"Removed old {path}");
            }
            var dir = Path.GetDirectoryName(BenchDefinitionPath).Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(dir) && AssetDatabase.FindAssets("", new[] { dir }).Length == 0)
                AssetDatabase.DeleteAsset(dir);
        }

        // Page 0 is the bench itself; later pages get a number. These IDs must never change once
        // people have the bench in saves.
        internal static string BenchPageId(int page) => page == 0 ? BenchId : BenchId + (page + 1);
        static string BenchPagePath(int page) =>
            page == 0 ? BenchDefinitionPath : BenchDefinitionPath.Replace(".asset", $"{page + 1}.asset");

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

        // Both steps in one Unity session, so the build still has the RPC code Unity generated
        // when it compiled the scripts at startup (see the check in BuildAndInstall).
        // The editor tests run in between: the build stops before installing if one fails.
        public static void CreateAndBuild()
        {
            CreateModAndItem();
            RunTests();
            BuildAndInstall();
        }

        // ---- Tests ------------------------------------------------------------------------

        // Runs the editor tests (Assets/PromiseRingsSetup/Editor/Tests) in this Unity session and
        // fails if any fails. Headless on its own:
        //   Unity.exe -batchmode -projectPath <project> -executeMethod PromiseRingsSetup.Setup.RunTests -quit
        public static void RunTests()
        {
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            var results = new TestResults();
            api.RegisterCallbacks(results);
            try
            {
                var filter = new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "PromiseRingsSetup.Tests" } };
                api.Execute(new ExecutionSettings(filter) { runSynchronously = true });
            }
            finally { api.UnregisterCallbacks(results); }

            if (!results.finished) Fail("The tests didn't run (did PromiseRingsSetup.Tests compile?)");
            if (results.passed + results.failed == 0) Fail("No tests found in PromiseRingsSetup.Tests");
            if (results.failed > 0) Fail($"{results.failed} test(s) failed, {results.passed} passed (see the FAILED lines above)");
            Log($"All {results.passed} tests passed");
        }

        class TestResults : ICallbacks
        {
            public bool finished;
            public int passed, failed;
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void RunFinished(ITestResultAdaptor result) { finished = true; }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.HasChildren) return;
                if (result.TestStatus == TestStatus.Passed) passed++;
                else if (result.TestStatus == TestStatus.Failed)
                {
                    failed++;
                    Debug.LogError($"[PromiseRingsSetup] TEST FAILED: {result.Test.FullName}: {result.Message}");
                }
            }
        }

        public static void BuildAndInstall()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ModBuilderSettings>($"{ModDir}/{ModName}.asset");
            if (settings == null) Fail("Mod not created yet, run CreateModAndItem first");

            // The networking code Unity generates for our RPCs (messages, teleport, effects) only
            // exists in Temp/ while this Editor session has compiled the mod's scripts, and Temp/
            // is wiped when Unity quits. The SDK's builder copies it from there and silently skips
            // it if it's missing, which ships a mod whose messages and teleports never arrive.
            // So: keep a copy (Library/PromiseRingsGeneratedCode) labelled with a fingerprint of the
            // mod's scripts, put it back when this session didn't compile them, and refuse to build
            // when neither is there or the scripts changed since the copy was made.
            int generated = EnsureGeneratedCode();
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

        static readonly string[] GeneratedDirs = { "GeneratedCode", "NetCodeGenerated" };
        static string ProjectPath(params string[] parts) =>
            Path.GetFullPath(Path.Combine(new[] { Application.dataPath, ".." }.Concat(parts).ToArray()));
        static string GeneratedCacheDir => ProjectPath("Library", "PromiseRingsGeneratedCode");

        static int EnsureGeneratedCode()
        {
            string fingerprint = ScriptsFingerprint();
            var fingerprintFile = Path.Combine(GeneratedCacheDir, "scripts.sha256");
            int CountIn(string root) => GeneratedDirs.Sum(d =>
            {
                var path = Path.Combine(root, d, ModName);
                return Directory.Exists(path) ? Directory.GetFiles(path, "*", SearchOption.AllDirectories).Length : 0;
            });

            int inTemp = CountIn(ProjectPath("Temp"));
            if (inTemp > 0)
            {
                // Fresh from this session's compile: keep a copy for later runs.
                if (Directory.Exists(GeneratedCacheDir)) Directory.Delete(GeneratedCacheDir, true);
                foreach (var d in GeneratedDirs) CopyDir(ProjectPath("Temp", d, ModName), Path.Combine(GeneratedCacheDir, d, ModName));
                Directory.CreateDirectory(GeneratedCacheDir);
                File.WriteAllText(fingerprintFile, fingerprint);
                return inTemp;
            }

            if (File.Exists(fingerprintFile) && File.ReadAllText(fingerprintFile) == fingerprint && CountIn(GeneratedCacheDir) > 0)
            {
                foreach (var d in GeneratedDirs) CopyDir(Path.Combine(GeneratedCacheDir, d, ModName), ProjectPath("Temp", d, ModName));
                Log("Mod scripts unchanged since the last compile: reusing its generated RPC code");
                return CountIn(ProjectPath("Temp"));
            }

            Fail("No generated RPC code in Temp/GeneratedCode/" + ModName + ", and no saved copy for these exact mod scripts. " +
                 "Make Unity recompile them (change a mod script, or delete Library/Bee) and build in that session.");
            return 0;
        }

        // SHA-256 over the mod's scripts and the package list, which is all the generated code depends on.
        static string ScriptsFingerprint()
        {
            var files = Directory.GetFiles($"{ModDir}/Scripts", "*.cs", SearchOption.AllDirectories)
                .Concat(new[] { $"{ModDir}/{ModName}.asmdef", "Packages/manifest.json" })
                .Select(f => f.Replace('\\', '/')).OrderBy(f => f, System.StringComparer.Ordinal);
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var data = new MemoryStream())
            {
                foreach (var f in files)
                {
                    var name = System.Text.Encoding.UTF8.GetBytes(f + "\n");
                    data.Write(name, 0, name.Length);
                    var bytes = File.ReadAllBytes(f);
                    data.Write(bytes, 0, bytes.Length);
                }
                return System.BitConverter.ToString(sha.ComputeHash(data.ToArray())).Replace("-", "");
            }
        }

        static void CopyDir(string from, string to)
        {
            if (!Directory.Exists(from)) return;
            foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(to, file.Substring(from.Length).TrimStart('\\', '/'));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target, true);
            }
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
