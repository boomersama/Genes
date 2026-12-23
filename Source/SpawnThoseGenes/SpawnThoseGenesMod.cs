using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SpawnThoseGenes;

/// <summary>
/// Adds germline genes to newly generated pawns.
/// Add-ons patch PostfixGenerator by name, so this class, that method and its parameters have to keep their names.
/// </summary>
[StaticConstructorOnStartup]
public static class SpawnThoseGenesMod
{
    private static readonly Type AlienRaceDef = AccessTools.TypeByName("AlienRace.ThingDef_AlienRace");

    // Built when the first pawn is generated, after every mod has finished changing defs.
    private static Dictionary<string, SpawnThoseGenesXenotypes> configs;

    static SpawnThoseGenesMod()
    {
        new Harmony("SpawnThoseGenesMod").Patch(
            AccessTools.Method(typeof(PawnGenerator), "GenerateGenes"),
            postfix: new HarmonyMethod(typeof(SpawnThoseGenesMod), nameof(PostfixGenerator)));
    }

    private static void PostfixGenerator(Pawn pawn, XenotypeDef xenotype, PawnGenerationRequest request)
    {
        Pawn_GeneTracker genes = pawn?.genes;
        if (genes == null || genes.UniqueXenotype || request.AllowedDevelopmentalStages == DevelopmentalStage.Newborn)
        {
            return;
        }

        if (!TryGetConfig(IsAlien(pawn.def) ? pawn.def.defName : genes.Xenotype?.defName, out SpawnThoseGenesXenotypes config)
            || config.Groups.NullOrEmpty())
        {
            return;
        }

        foreach (EndogeneGroup group in config.Groups)
        {
            GeneDef gene = group.Roll();
            if (gene != null && !genes.HasEndogene(gene))
            {
                RemoveGeneInCategory(genes, gene.endogeneCategory);
                genes.AddGene(gene, xenogene: false);
            }
        }
    }

    // Humanoid Alien Races also turns the vanilla human into an alien race, but humans still go by xenotype.
    private static bool IsAlien(ThingDef race)
    {
        return AlienRaceDef != null && race != ThingDefOf.Human && AlienRaceDef.IsInstanceOfType(race);
    }

    private static bool TryGetConfig(string defName, out SpawnThoseGenesXenotypes config)
    {
        if (configs == null)
        {
            configs = new Dictionary<string, SpawnThoseGenesXenotypes>(StringComparer.OrdinalIgnoreCase);
            foreach (SpawnThoseGenesXenotypes def in DefDatabase<SpawnThoseGenesXenotypes>.AllDefsListForReading)
            {
                configs.TryAdd(def.defName, def);
            }
        }

        config = null;
        return defName != null && configs.TryGetValue(defName, out config);
    }

    /// <summary>Makes room for a rolled gene, for example by dropping the hair color the game already picked.</summary>
    private static void RemoveGeneInCategory(Pawn_GeneTracker genes, EndogeneCategory category)
    {
        if (category == EndogeneCategory.None)
        {
            return;
        }

        List<Gene> current = genes.GenesListForReading;
        for (int i = current.Count - 1; i >= 0; i--)
        {
            if (current[i].def.endogeneCategory == category)
            {
                genes.RemoveGene(current[i]);
                return;
            }
        }
    }
}
