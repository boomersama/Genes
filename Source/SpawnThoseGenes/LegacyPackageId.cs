using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityStubs;
using Verse;

namespace SpawnThoseGenes;

/// <summary>
/// Gene packs switch on their SpawnThoseGenes content when nera.spawnthosegenes is active, through LoadFolders.xml,
/// MayRequire, PatchOperationFindMod or a mod dependency. This makes those checks pass while this mod is active,
/// so the packs work without being changed.
/// </summary>
public class LegacyPackageId : Mod
{
    private const string PackageId = "nera.spawnthosegenes";

    private static readonly string[] ModNames = { "[BT] SpawnThoseGenes!", "[BT] SpawnThoseGenes! (1.7)" };

    private static ModContentPack self;

    public LegacyPackageId(ModContentPack content) : base(content)
    {
        self = content;

        // ModLister.GetActiveModWithIdentifier is left alone on purpose. Patching it would make the mod list
        // see this mod as incompatible with itself and as loading in the wrong order.
        var harmony = new Harmony("RCP.Genes.LegacyPackageId");
        foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(ModLister)))
        {
            string postfix = method.Name switch
            {
                nameof(ModLister.AnyModActiveNoSuffix) => nameof(AnyActive),
                nameof(ModLister.AllModsActiveNoSuffix) => nameof(AllActive),
                nameof(ModLister.HasActiveModWithName) => nameof(ActiveWithName),
                _ => null
            };
            if (postfix != null)
            {
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(LegacyPackageId), postfix));
            }
        }
        harmony.Patch(
            AccessTools.PropertyGetter(typeof(ModDependency), nameof(ModDependency.IsSatisfied)),
            postfix: new HarmonyMethod(typeof(LegacyPackageId), nameof(DependencySatisfied)));

        RefreshLoadFolders();
    }

    /// <summary>
    /// The game picks load folders before any mod code runs, so packs that asked for the old id have to pick again.
    /// Defs, patches and textures load after this point. Assemblies do not, so one in such a folder stays unloaded.
    /// </summary>
    private static void RefreshLoadFolders()
    {
        MethodInfo initLoadFolders = AccessTools.Method(typeof(ModContentPack), "InitLoadFolders");
        foreach (ModContentPack pack in LoadedModManager.RunningModsListForReading)
        {
            ModLoadFolders folders = ModLister.GetModWithIdentifier(pack.PackageId)?.loadFolders;
            if (folders == null || !folders.DefinedVersions().SelectMany(folders.FoldersForVersion).Any(DependsOnLegacyId))
            {
                continue;
            }

            initLoadFolders.Invoke(pack, null);
            foreach (string folder in pack.foldersToLoadDescendingOrder)
            {
                ContentPacks.MountLoadFolder(folder); // Skips folders that are already mounted.
            }
        }
    }

    private static bool DependsOnLegacyId(LoadFolder folder)
    {
        return Contains(folder.requiredAnyOfPackageIds)
            || Contains(folder.requiredAllOfPackageIds)
            || Contains(folder.disallowedAnyOfPackageIds);

        static bool Contains(List<string> ids) => ids != null && ids.Any(IsLegacyId);
    }

    private static bool IsLegacyId(string id) => id.Trim().EqualsIgnoreCase(PackageId);

    private static void AnyActive(IEnumerable<string> modIds, ref bool __result)
    {
        __result = __result || modIds.Any(IsLegacyId);
    }

    private static void AllActive(IEnumerable<string> modIds, ref bool __result)
    {
        if (!__result && modIds.Any(IsLegacyId))
        {
            __result = ModLister.AllModsActiveNoSuffix(modIds.Where(id => !IsLegacyId(id)));
        }
    }

    private static void ActiveWithName(string name, ref bool __result)
    {
        __result = __result || ModNames.Contains(name);
    }

    // Unlike the checks above, this one also runs in the mod list, where this mod may have just been switched off.
    private static void DependencySatisfied(ModDependency __instance, ref bool __result)
    {
        __result = __result
            || (IsLegacyId(__instance.packageId) && ModLister.GetActiveModWithIdentifier(self.PackageId) != null);
    }
}
