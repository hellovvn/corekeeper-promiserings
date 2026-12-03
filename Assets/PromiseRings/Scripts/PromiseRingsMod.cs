using System.Collections.Generic;
using System.Linq;
using CoreLib;
using CoreLib.Submodule.Entity;
using CoreLib.Submodule.Entity.Component;
using CoreLib.Submodule.EquipmentSlot;
using Pug.Sprite;
using PugMod;
using UnityEngine;

namespace PromiseRings
{
    /// <summary>
    /// Entry point of the mod. The game finds any class implementing IMod in our
    /// assembly and calls these methods. (Same pattern as the SDK's
    /// Examples/ModUtilities/EnableConsole.cs.)
    ///
    /// The rings and the Keepsake Bench are data (prefabs + DataBlocks). This class
    /// lists the ring names and, at startup, registers the ring's equipment slot,
    /// skins the bench and hands the Sweethearts icon over when it loads.
    /// </summary>
    public class PromiseRingsMod : IMod
    {
        public const string Version = "0.9.0";

        // Every stone shape comes in every colour (60 rings). Must match the setup script
        // (PromiseRingsSetup.Setup.ItemName) and the sprite names from
        // tools/make_ring_perspective.py --install.
        public static readonly string[] RingShapes = { "Heart", "Star", "Moon", "Bow", "Note" };
        // How each shape is written in the ring's name ("Rose Quartz Music Note Promise Ring").
        public static readonly string[] RingShapeTitles = { "Heart", "Star", "Moon", "Bow", "Music Note" };
        // Colours are named after gemstones. RingColours is the part of the item ID,
        // RingColourTitles how players see it (same order).
        public static readonly string[] RingColours =
            { "Ruby", "FireOpal", "Citrine", "RoseQuartz", "Pearl", "Diamond", "Emerald", "Turquoise", "Sapphire", "Amethyst", "Tanzanite", "Onyx" };
        public static readonly string[] RingColourTitles =
            { "Ruby", "Fire Opal", "Citrine", "Rose Quartz", "Pearl", "Diamond", "Emerald", "Turquoise", "Sapphire", "Amethyst", "Tanzanite", "Onyx" };

        // The "Object Name" on a ring prefab's Object Authoring, e.g. PromiseRingStarCitrine.
        // Must never change once the mod is released: saves reference these names.
        public static string RingObjectName(string shape, string colour) =>
            "PromiseRing" + shape + colour;

        // Any of these counts as "a Promise Ring"; any ring pairs with any other.
        public static readonly string[] RingObjectNames = AllRings(false);

        // Display names, in the same order (a bonded ring is shown as "<owner>'s <name>").
        // Must match the item titles in the setup script: "<Colour> <Shape> Promise Ring".
        public static readonly string[] RingDisplayNames = AllRings(true);

        static string[] AllRings(bool displayNames)
        {
            var names = new string[RingShapes.Length * RingColours.Length];
            int i = 0;
            for (int s = 0; s < RingShapes.Length; s++)
                for (int c = 0; c < RingColours.Length; c++)
                    names[i++] = displayNames
                        ? RingColourTitles[c] + " " + RingShapeTitles[s] + " Promise Ring"
                        : RingObjectName(RingShapes[s], RingColours[c]);
            return names;
        }

        // Milestone 8: internal name of the Keepsake Bench (its prefab's Object Name; the other
        // pages are this + 2..5).
        // Must never change once people have the bench in saves.
        public const string KeepsakeBenchId = "PromiseRingsKeepsakeBench";

        /// <summary>Index of <paramref name="id"/> in <see cref="RingObjectNames"/>, or -1 if it isn't a ring.</summary>
        public static int RingIndex(ObjectID id)
        {
            if (id == ObjectID.None) return -1;
            return RingIndexMap().TryGetValue(id, out int index) ? index : -1;
        }

        // ObjectID -> index in RingObjectNames. It's asked for every item name, tooltip and
        // dropped item the game shows, so the 60 names are looked up once, not on every call.
        // Mod IDs are assigned at load: until all rings have one, the map is rebuilt (right away
        // while none has, then every RetryEvery calls). Readers get a finished map (swapped in whole).
        static volatile Dictionary<ObjectID, int> ringIndexById = new Dictionary<ObjectID, int>();
        static int callsSinceRetry;
        static bool warnedMissingRings;
        const int RetryEvery = 256;

        static Dictionary<ObjectID, int> RingIndexMap()
        {
            var map = ringIndexById;
            if (map.Count == RingObjectNames.Length) return map;
            if (map.Count > 0 && ++callsSinceRetry < RetryEvery) return map;
            callsSinceRetry = 0;

            var fresh = new Dictionary<ObjectID, int>(RingObjectNames.Length);
            for (int i = 0; i < RingObjectNames.Length; i++)
            {
                var ringId = API.Authoring.GetObjectID(RingObjectNames[i]);
                if (ringId != ObjectID.None && !fresh.ContainsKey(ringId)) fresh[ringId] = i;
            }
            if (fresh.Count > 0 && fresh.Count < RingObjectNames.Length && !warnedMissingRings)
            {
                warnedMissingRings = true;
                var missing = RingObjectNames.Where(n => API.Authoring.GetObjectID(n) == ObjectID.None);
                Debug.LogWarning($"[PromiseRings] Some rings have no ObjectID: {string.Join(", ", missing)}");
            }
            ringIndexById = fresh;
            return fresh;
        }

        // Runs very early, before game content is set up.
        public void EarlyInit()
        {
            Debug.Log($"[PromiseRings] EarlyInit v{Version}");

            // Turns on the game's built-in Quantum Console (opened in game with the
            // console key). Handy for reading our log lines while testing.
            Manager.enableConsole = true;

            // Milestone 3: make the rings usable. CoreLib (a dependency, loaded before us)
            // gives our ring object type its own equipment slot, like a modded tool.
            // EMPTY_PREFAB = CoreLib's plain slot prefab (no placement cursor).
            CoreLibMod.LoadSubmodule(typeof(EquipmentSlotModule));
            EquipmentSlotModule.RegisterEquipmentSlot<PromiseRingSlot>(
                PromiseRingSlot.ObjectTypeId, EquipmentSlotModule.EMPTY_PREFAB, new PromiseRingLogic());
            Debug.Log("[PromiseRings] Registered ring equipment slot");
            if (PromiseRingTeleport.TestMode)
                Debug.LogWarning("[PromiseRings] TEST MODE: dropped rings count as teleport partners, the rings and the Keepsake Bench are free to craft");

            // Milestone 8: the Keepsake Bench. Its pages are normal item prefabs in our mod (made
            // by the setup script from CoreLib's workbench template). CoreLib's entity module runs
            // them: it finds them by their SupportsCoreLib component and gives each page its window
            // titles and the placed bench its sprites.
            CoreLibMod.LoadSubmodule(typeof(EntityModule));
            SkinKeepsakeBenches();
        }

        // Name of the bench's SpriteAssetSkin (setup script: BenchSkinName).
        const string KeepsakeBenchSkin = "KeepsakeBenchSkin";

        // Gives the placed bench our sprites instead of CoreLib's plain workbench: CoreLib applies
        // a ModReskinCondition when a bench is placed (ModWorkbenchBuilding.OnSpawn). It's added
        // here rather than in the setup script because that component empties its own list in the
        // Editor (its OnValidate expects a graphicalPrefab; ours uses CoreLib's graphicalRef).
        static void SkinKeepsakeBenches()
        {
            int skinned = 0;
            foreach (var mod in API.ModLoader.LoadedMods)
            {
                var skin = mod.Assets.OfType<SpriteAssetSkin>().FirstOrDefault(s => s != null && s.name == KeepsakeBenchSkin);
                if (skin == null) continue;
                foreach (var go in mod.Assets.OfType<GameObject>())
                {
                    var authoring = go != null ? go.GetComponent<ObjectAuthoring>() : null;
                    if (authoring == null || authoring.objectName == null || !authoring.objectName.StartsWith(KeepsakeBenchId)) continue;
                    var reskin = go.GetComponent<ModReskinCondition>();
                    if (reskin == null) reskin = go.AddComponent<ModReskinCondition>();
                    reskin.season = Season.None;
                    var skinRef = new DataBlockRef<SpriteAssetSkin>(skin.address);
                    // One entry per sprite the workbench graphic reskins (as CoreLib does).
                    reskin.reskin = new List<SpriteSkinFromEntityAndSeason.SkinAndGradientMap>
                    {
                        new SpriteSkinFromEntityAndSeason.SkinAndGradientMap { skinRef = skinRef },
                        new SpriteSkinFromEntityAndSeason.SkinAndGradientMap { skinRef = skinRef },
                    };
                    skinned++;
                }
            }
            if (skinned == 0) Debug.LogWarning("[PromiseRings] Keepsake Bench skin not found, the bench will look like CoreLib's workbench");
            else Debug.Log($"[PromiseRings] Keepsake Bench skin set on {skinned} page(s)");
        }

        // Diagnostic: once the world runs, does the game know the bench?
        public static void LogKeepsakeBenchState()
        {
            Debug.Log($"[PromiseRings] Check: {RingObjectNames[0]} has ObjectID {API.Authoring.GetObjectID(RingObjectNames[0])}, " +
                      $"{KeepsakeBenchId} has ObjectID {API.Authoring.GetObjectID(KeepsakeBenchId)}");
        }

        // Runs once all mods are loaded.
        public void Init()
        {
            Debug.Log("[PromiseRings] Init - mod loaded");
        }

        // Called for every asset in our mod's bundle as it's loaded.
        public void ModObjectLoaded(Object obj)
        {
            Sweethearts.OnModObjectLoaded(obj);
        }

        public void Update()
        {
        }

        public void Shutdown()
        {
        }
    }
}
