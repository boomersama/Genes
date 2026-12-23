using System.Collections.Generic;
using System.Xml;
using UnityEngine;
using Verse;

// Existing gene packs refer to these types and fields by name in XML, so none of them can be renamed.
namespace SpawnThoseGenes;

/// <summary>Germline genes to roll for one xenotype. The defName is the xenotype's (or HAR race's) defName.</summary>
public class SpawnThoseGenesXenotypes : Def
{
    public List<EndogeneGroup> Groups = new();
}

/// <summary>At most one gene is picked from each group.</summary>
public class EndogeneGroup
{
    public List<EndogeneChance> Endogenes = new();

    /// <summary>
    /// Picks a gene with a single roll. Chances adding up to less than 1 leave a chance of picking nothing.
    /// Above 1 they act as weights and a gene is always picked.
    /// </summary>
    public GeneDef Roll()
    {
        if (Endogenes.NullOrEmpty())
        {
            return null;
        }

        float total = 0f;
        foreach (EndogeneChance option in Endogenes)
        {
            total += Mathf.Max(option.chance, 0f);
        }

        float roll = Rand.Value * Mathf.Max(total, 1f);
        GeneDef last = null;
        foreach (EndogeneChance option in Endogenes)
        {
            if (option.chance <= 0f)
            {
                continue;
            }
            last = option.geneDef;
            roll -= option.chance;
            if (roll < 0f)
            {
                return last;
            }
        }

        // Only rounding gets this far when a gene is guaranteed.
        return total > 1f ? last : null;
    }
}

/// <summary>Written in XML as &lt;GeneDefName&gt;chance&lt;/GeneDefName&gt;.</summary>
public class EndogeneChance
{
    public GeneDef geneDef;

    public float chance;

    public void LoadDataFromXmlCustom(XmlNode xmlRoot)
    {
        DirectXmlCrossRefLoader.RegisterObjectWantsCrossRef(this, nameof(geneDef), xmlRoot.Name);
        string value = xmlRoot.FirstChild?.Value;
        if (value.NullOrEmpty())
        {
            Log.Warning($"[RCP Genes] {xmlRoot.Name} has no spawn chance, so it will never spawn.");
            return;
        }
        chance = ParseHelper.FromString<float>(value);
    }
}
