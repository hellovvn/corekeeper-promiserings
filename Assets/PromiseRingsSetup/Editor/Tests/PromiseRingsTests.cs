// Editor tests for Promise Rings: everything that can be checked without the game running.
// They read the generated prefabs and DataBlocks, so run them after CreateModAndItem.
// PromiseRingsSetup.Setup.CreateAndBuild runs them before it builds and stops if one fails;
// PromiseRingsSetup.Setup.RunTests runs them on their own.
// Teleporting, bonding, messages, effects and looks need the game: see docs/TESTING.md.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CoreLib.Submodule.Entity.Component;
using CoreLib.Submodule.EquipmentSlot.Component;
using NUnit.Framework;
using Pug.Sprite;
using PromiseRings;
using PugMod;
using UnityEditor;
using UnityEngine;

namespace PromiseRingsSetup.Tests
{
    public class PromiseRingsTests
    {
        const string ScriptsDir = Setup.ModDir + "/Scripts";
        const string ArtScript = "tools/make_ring_perspective.py";
        const int RecipesPerWindow = 6, MaxRecipes = 18;

        static string[] ColourIds => Setup.Colours.Select(c => c.id).ToArray();

        // ---- 1. The ring list matches everywhere ------------------------------------------

        [Test]
        public void ColoursMatchBetweenModAndSetup()
        {
            CollectionAssert.AreEqual(ColourIds, PromiseRingsMod.RingColours, "Colour IDs (PromiseRingsMod.RingColours vs Setup.Colours)");
            CollectionAssert.AreEqual(Setup.Colours.Select(c => c.title).ToArray(), PromiseRingsMod.RingColourTitles, "Colour names players see");
        }

        [Test]
        public void ShapesMatchBetweenModAndSetup()
        {
            CollectionAssert.AreEqual(Setup.Shapes.Select(s => s.id).ToArray(), PromiseRingsMod.RingShapes, "Shape IDs");
            CollectionAssert.AreEqual(Setup.Shapes.Select(s => s.title).ToArray(), PromiseRingsMod.RingShapeTitles, "Shape names players see");
        }

        [Test]
        public void ArtScriptHasTheSameColoursAndShapes()
        {
            Assert.IsTrue(File.Exists(ArtScript), $"{ArtScript} not found");
            var py = File.ReadAllText(ArtScript);
            var palettes = Regex.Match(py, @"RING_PALETTES = \{(.*?)\n\}", RegexOptions.Singleline);
            Assert.IsTrue(palettes.Success, "RING_PALETTES not found in the art script");
            var colours = Regex.Matches(palettes.Groups[1].Value, @"^\s*""(\w+)"":", RegexOptions.Multiline)
                .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            CollectionAssert.AreEqual(ColourIds, colours, "Colours in tools/make_ring_perspective.py RING_PALETTES");

            var shapes = Regex.Match(py, @"RING_SHAPES = \[(.*?)\]", RegexOptions.Singleline);
            Assert.IsTrue(shapes.Success, "RING_SHAPES not found in the art script");
            var shapeIds = Regex.Matches(shapes.Groups[1].Value, @"\(""(\w+)""").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            CollectionAssert.AreEqual(PromiseRingsMod.RingShapes, shapeIds, "Shapes in tools/make_ring_perspective.py RING_SHAPES");
        }

        [Test]
        public void EveryColourHasADropBeamTint()
        {
            Assert.AreEqual(PromiseRingsMod.RingColours.Length, RingDropEffects.Tints.Length,
                "RingDropEffects.Tints needs one entry per colour, in the same order");
        }

        [Test]
        public void ModAndSetupAgreeOnTheBenchId()
        {
            Assert.AreEqual(Setup.BenchId, PromiseRingsMod.KeepsakeBenchId);
        }

        // ---- 2. Every ring is complete -----------------------------------------------------

        static IEnumerable<string> RingNames() => Setup.Items().Select(i => i.name);

        [Test]
        public void EveryRingIsComplete([ValueSource(nameof(RingNames))] string item)
        {
            var (_, title, _, glow) = Setup.Items().First(i => i.name == item);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Setup.PrefabPath(item));
            Assert.IsNotNull(prefab, $"No prefab at {Setup.PrefabPath(item)}");
            AssertNoMissingScripts(prefab);

            var obj = prefab.GetComponent<ObjectAuthoring>();
            Assert.IsNotNull(obj, "ObjectAuthoring");
            Assert.AreEqual(item, obj.objectName, "objectName");
            Assert.AreEqual(Rarity.Epic, obj.rarity, "Every ring is Epic (Legendary items can't be trashed)");

            var block = AssetDatabase.LoadAssetAtPath<EntityAuthoringDataBlock>($"{Setup.DataDir}/EntityAuthoringDataBlock/{item}.asset");
            Assert.IsNotNull(block, "EntityAuthoringDataBlock (registers the item with the game)");
            Assert.AreEqual(prefab, block.prefab, "EntityAuthoringDataBlock.prefab");
            Assert.IsTrue(obj.authoringRef.hasAddress, "ObjectAuthoring.authoringRef is linked");
            Assert.AreEqual(block.address, obj.authoringRef.address, "authoringRef points at this ring's data block");

            var inv = prefab.GetComponent<InventoryItemAuthoring>();
            Assert.IsNotNull(inv, "InventoryItemAuthoring");
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>(Setup.SpritePath(item)), inv.icon, "Inventory icon");
            Assert.IsNotNull(inv.icon, "Inventory icon sprite");
            var held = AssetDatabase.LoadAssetAtPath<Sprite>($"{Setup.ModDir}/Art/{item}Held.png");
            Assert.IsNotNull(held, "Held sprite");
            Assert.AreEqual(held, inv.smallIcon, "Held/dropped sprite (smallIcon)");
            CollectionAssert.AreEqual(
                Setup.Recipe.Select(r => $"{r.amount} {r.objectName}").ToArray(),
                inv.requiredObjectsToCraft.Select(r => $"{r.amount} {r.objectName}").ToArray(), "Recipe");

            var light = prefab.GetComponent<LightSourceAuthoring>();
            Assert.IsNotNull(light, "LightSourceAuthoring (held glow)");
            Assert.IsTrue(light.glowsWhenHeldInHand, "Glows when held");
            Assert.AreEqual(glow, light.handGlow.color, "Glow colour");

            var type = prefab.GetComponent<ModObjectTypeAuthoring>();
            Assert.IsNotNull(type, "ModObjectTypeAuthoring (makes the ring usable)");
            Assert.AreEqual(Setup.RingObjectType, type.objectTypeId);

            var loc = prefab.GetComponent<LocalizationAuthoring>();
            Assert.IsNotNull(loc, "LocalizationAuthoring");
            Assert.AreEqual(item, loc.termKey, "termKey");

            Assert.AreEqual(title, ItemTitle(item), "Item name text");
            StringAssert.EndsWith("Made at the Keepsake Bench.", ItemDescription(item), "Tooltip");
        }

        [Test]
        public void NoLeftoverRings()
        {
            var expected = new HashSet<string>(RingNames());
            var prefabs = Directory.GetFiles($"{Setup.ModDir}/Prefabs", "PromiseRing*.prefab")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => !n.StartsWith(Setup.BenchId));
            CollectionAssert.AreEquivalent(expected, prefabs, "Ring prefabs in Prefabs/ (old ones should be removed)");
            var sprites = Directory.GetFiles($"{Setup.ModDir}/Art", "PromiseRing*.png")
                .Select(Path.GetFileNameWithoutExtension)
                .Select(n => n.EndsWith("Held") ? n.Substring(0, n.Length - 4) : n)
                .Distinct();
            CollectionAssert.AreEquivalent(expected, sprites, "Ring sprites in Art/");
        }

        // ---- 3. Keepsake Bench pages ---------------------------------------------------------

        [Test]
        public void BenchHasOnePagePerShape()
        {
            var ghostIds = new HashSet<string>();
            for (int page = 0; page < Setup.Shapes.Length; page++)
            {
                var (shape, shapeTitle) = Setup.Shapes[page];
                var id = Setup.BenchPageId(page);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Setup.PrefabPath(id));
                Assert.IsNotNull(prefab, $"No bench page prefab {id}");
                AssertNoMissingScripts(prefab);
                Assert.AreEqual(id, prefab.GetComponent<ObjectAuthoring>().objectName, $"{id} objectName");
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<EntityAuthoringDataBlock>($"{Setup.DataDir}/EntityAuthoringDataBlock/{id}.asset"),
                    $"{id} EntityAuthoringDataBlock");
                Assert.AreEqual(Setup.BenchTitle, ItemTitle(id), $"{id} item name");

                var crafting = prefab.GetComponent<ModCraftingAuthoring>();
                Assert.IsNotNull(crafting, $"{id} ModCraftingAuthoring");
                var rings = Setup.Colours.Select(c => Setup.ItemName(shape, c.id)).ToArray();
                CollectionAssert.AreEqual(rings, crafting.canCraftObjects.Select(c => c.objectName).ToArray(), $"{id} lists the {shape} rings");
                Assert.LessOrEqual(crafting.canCraftObjects.Count, MaxRecipes, $"{id}: a crafting screen shows at most {MaxRecipes} recipes");

                var others = Enumerable.Range(1, Setup.Shapes.Length - 1).Select(Setup.BenchPageId).ToArray();
                CollectionAssert.AreEqual(page == 0 ? others : new string[0], crafting.includeCraftedObjectsFromBuildings.ToArray(),
                    $"{id}: only page 1 links to the other pages");

                var recipe = prefab.GetComponent<InventoryItemAuthoring>().requiredObjectsToCraft.Select(r => $"{r.amount} {r.objectName}").ToArray();
                CollectionAssert.AreEqual(page == 0 ? Setup.BenchRecipe.Select(r => $"{r.amount} {r.objectName}").ToArray() : new string[0],
                    recipe, $"{id}: only page 1 has a recipe");

                var ui = prefab.GetComponent<ModCraftingUISetting>();
                Assert.IsNotNull(ui, $"{id} ModCraftingUISetting");
                using (var so = new SerializedObject(ui))
                {
                    var titles = so.FindProperty("titles");
                    int windows = (rings.Length + RecipesPerWindow - 1) / RecipesPerWindow;
                    Assert.AreEqual(windows, titles.arraySize, $"{id}: one title per crafting window");
                    for (int w = 0; w < titles.arraySize; w++)
                        Assert.AreEqual("Items/" + Setup.BenchTitleKey(id), titles.GetArrayElementAtIndex(w).FindPropertyRelative("mTerm").stringValue);
                }
                Assert.AreEqual($"{shapeTitle} Rings", ItemTitle(Setup.BenchTitleKey(id)), $"{id} window title");

                var refresh = prefab.GetComponent<ModRefreshCraftingBuildingTitles>();
                Assert.IsTrue(refresh != null && refresh.refreshBuildingTitles, $"{id}: each page shows its own title");
                var supports = prefab.GetComponent<SupportsCoreLib>();
                Assert.IsNotNull(supports, $"{id} SupportsCoreLib (CoreLib finds the page by it)");
                Assert.IsFalse(supports.bindToRootWorkbench, $"{id} isn't bound to CoreLib's root workbench");

                var ghost = GhostPrefabId(prefab);
                Assert.IsFalse(string.IsNullOrEmpty(ghost), $"{id} has a ghost prefabId");
                Assert.IsTrue(ghostIds.Add(ghost), $"{id} ghost prefabId is unique");
            }
        }

        // ---- 4. The game's load-time code check ------------------------------------------------

        [Test]
        public void ModScriptsPassTheGamesSecurityCheck()
        {
            foreach (var file in Directory.GetFiles(ScriptsDir, "*.cs", SearchOption.AllDirectories))
            {
                var code = StripComments(File.ReadAllText(file));
                var name = Path.GetFileName(file);
                StringAssert.DoesNotContain("System.Reflection", code, $"{name}: the game refuses mods that use System.Reflection");
                StringAssert.DoesNotContain("AccessTools", code, $"{name}: AccessTools uses reflection");
                StringAssert.DoesNotContain("GetType()", code, $"{name}: GetType() is reflection");
                Assert.IsFalse(Regex.IsMatch(code, @"^\s*#if\b", RegexOptions.Multiline),
                    $"{name}: no #if in shipped scripts (the game compiles them without the Editor's defines)");
            }
        }

        // ---- 5. Test mode --------------------------------------------------------------------

        [Test]
        public void TestModeIsOff()
        {
            Assert.IsFalse(PromiseRingTeleport.TestMode,
                "The mod is on the Workshop: TestMode must be off in anything that's merged or uploaded");
        }

        // ---- 6. Naming -------------------------------------------------------------------

        [Test]
        public void RingNamesFollowTheRules()
        {
            var pattern = new Regex($"^PromiseRing({string.Join("|", PromiseRingsMod.RingShapes)})({string.Join("|", PromiseRingsMod.RingColours)})$");
            foreach (var id in PromiseRingsMod.RingObjectNames)
                StringAssert.IsMatch(pattern.ToString(), id);
            Assert.AreEqual(PromiseRingsMod.RingObjectNames.Length, PromiseRingsMod.RingObjectNames.Distinct().Count(), "IDs are unique");
            Assert.AreEqual(Setup.Shapes.Length * Setup.Colours.Length, PromiseRingsMod.RingObjectNames.Length, "One ring per shape and colour");
            CollectionAssert.AreEqual(RingNames().ToArray(), PromiseRingsMod.RingObjectNames, "Mod and setup list the rings in the same order");
            CollectionAssert.AreEqual(Setup.Items().Select(i => i.title).ToArray(), PromiseRingsMod.RingDisplayNames,
                "Display names (\"<Colour> <Shape> Promise Ring\") match the item text");
            foreach (var name in PromiseRingsMod.RingDisplayNames)
                StringAssert.EndsWith(" Promise Ring", name);
        }

        [Test]
        public void NothingIsCalledFriendshipRing()
        {
            foreach (var file in Directory.GetFiles(Setup.ModDir, "*", SearchOption.AllDirectories))
                StringAssert.DoesNotContain("Friendship", Path.GetFileName(file), "File names say Promise Ring");
            foreach (var file in Directory.GetFiles($"{Setup.DataDir}/TextDataBlock", "*.asset", SearchOption.AllDirectories))
                StringAssert.DoesNotContain("Friendship", File.ReadAllText(file), $"{Path.GetFileName(file)} text says Promise Ring");
        }

        // ---- 7. Bond names stored on a ring -----------------------------------------------

        [Test]
        public void BondNamesRoundTrip()
        {
            Assert.IsTrue(PromiseRingBond.TryParseNames(PromiseRingBond.NamesText("Alex", "Sam"), out var owner, out var partner));
            Assert.AreEqual("Alex", owner);
            Assert.AreEqual("Sam", partner);
        }

        [Test]
        public void BondNamesWithAnAmpersandRoundTrip()
        {
            Assert.IsTrue(PromiseRingBond.TryParseNames(PromiseRingBond.NamesText("Rock & Roll", "Sam & Max"), out var owner, out var partner));
            // Shown the same: only the space before each "&" is a non-breaking one.
            Assert.AreEqual("Rock & Roll", owner.Replace(' ', ' '));
            Assert.AreEqual("Sam & Max", partner.Replace(' ', ' '));
            Assert.AreEqual("A &", PromiseRingBond.TryParseNames(PromiseRingBond.NamesText("A &", "& B"), out owner, out partner)
                ? owner.Replace(' ', ' ') : null);
            Assert.AreEqual("& B", partner);
        }

        // RefreshNames rebuilds the text from what it parsed every second: that must settle.
        [TestCase("Alex", "Sam")]
        [TestCase("Rock & Roll", "Sam")]
        [TestCase("Alex", "Sam & Max")]
        [TestCase("A & B & C", " & ")]
        public void RebuildingBondNamesIsStable(string ownerName, string partnerName)
        {
            var stored = PromiseRingBond.NamesText(ownerName, partnerName);
            Assert.IsTrue(PromiseRingBond.TryParseNames(stored, out var owner, out var partner));
            Assert.AreEqual(stored, PromiseRingBond.NamesText(owner, partner));
            Assert.AreEqual(stored, PromiseRingBond.NamesText(ownerName, partner), "owner name refreshed from the player");
        }

        // A ring bonded before the fix, by "Rock & Roll" with Sam, stored "Rock & Roll & Sam".
        // With the owner online and the partner not, it's rewritten once, then stays the same.
        [Test]
        public void OldAmpersandBondNamesStopGrowing()
        {
            string stored = "Rock & Roll & Sam";
            for (int refresh = 0; refresh < 2; refresh++)
            {
                Assert.IsTrue(PromiseRingBond.TryParseNames(stored, out _, out var partner));
                stored = PromiseRingBond.NamesText("Rock & Roll", partner);
            }
            Assert.IsTrue(PromiseRingBond.TryParseNames(stored, out _, out var last));
            Assert.AreEqual(stored, PromiseRingBond.NamesText("Rock & Roll", last));
        }

        [Test]
        public void EmptyBondNamesBecomePlayer()
        {
            Assert.IsTrue(PromiseRingBond.TryParseNames(PromiseRingBond.NamesText("", ""), out var owner, out var partner));
            Assert.AreEqual("Player", owner);
            Assert.AreEqual("Player", partner);
        }

        [Test]
        public void TextWithoutBondNamesIsNotABond()
        {
            Assert.IsFalse(PromiseRingBond.TryParseNames(null, out _, out _));
            Assert.IsFalse(PromiseRingBond.TryParseNames("", out _, out _));
            Assert.IsFalse(PromiseRingBond.TryParseNames("Rose Quartz Heart Promise Ring", out _, out _));
        }

        [Test]
        public void BondKeysPackBothWays()
        {
            int bond = PromiseRingBond.Pack(1234, PromiseRingBond.TestKey);
            Assert.AreEqual(1234u, PromiseRingBond.Owner(bond));
            Assert.AreEqual(PromiseRingBond.TestKey, PromiseRingBond.Partner(bond));
        }

        // ---- helpers -------------------------------------------------------------------------

        static void AssertNoMissingScripts(GameObject prefab)
        {
            foreach (var c in prefab.GetComponents<Component>())
                Assert.IsNotNull(c, $"{prefab.name} has a missing script");
        }

        static SerializedObject TextEntry(string key, out SerializedProperty entry)
        {
            var text = AssetDatabase.LoadAssetAtPath<TextDataBlock>($"{Setup.DataDir}/TextDataBlock/Items/{key}.asset");
            Assert.IsNotNull(text, $"No TextDataBlock Items/{key}");
            var so = new SerializedObject(text);
            entry = so.FindProperty("m_prevImportPrimaryEntry");
            return so;
        }

        static string ItemTitle(string key)
        {
            using (TextEntry(key, out var entry)) return entry.FindPropertyRelative("title").stringValue;
        }

        static string ItemDescription(string key)
        {
            using (TextEntry(key, out var entry)) return entry.FindPropertyRelative("description").stringValue;
        }

        static string GhostPrefabId(GameObject prefab)
        {
            foreach (var c in prefab.GetComponents<MonoBehaviour>())
            {
                if (c == null) continue;
                using (var so = new SerializedObject(c))
                {
                    var p = so.FindProperty("prefabId");
                    if (p != null && p.propertyType == SerializedPropertyType.String) return p.stringValue;
                }
            }
            return null;
        }

        static string StripComments(string code)
        {
            code = Regex.Replace(code, @"/\*.*?\*/", "", RegexOptions.Singleline);
            return Regex.Replace(code, @"//.*$", "", RegexOptions.Multiline);
        }
    }
}
