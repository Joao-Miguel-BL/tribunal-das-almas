using System;
using System.Collections.Generic;
using UnityEngine;

namespace TribunalDasAlmas.Core
{
    /// <summary>
    /// Gênero usado para parear o primeiro nome sorteado com um retrato compatível.
    /// </summary>
    public enum PortraitGender
    {
        Any = 0,
        Male = 1,
        Female = 2
    }

    /// <summary>
    /// Entrada textual com peso para seleção por roleta ponderada (weighted random).
    /// </summary>
    [Serializable]
    public class WeightedNameEntry
    {
        public string value;
        [Min(0.01f)]
        public float weight = 1f;
        public PortraitGender gender = PortraitGender.Any;

        public WeightedNameEntry() { }

        public WeightedNameEntry(string value, float weight = 1f, PortraitGender gender = PortraitGender.Any)
        {
            this.value = value;
            this.weight = Mathf.Max(0.01f, weight);
            this.gender = gender;
        }
    }

    /// <summary>
    /// Arquétipo ponderado de alma para geração procedural durante os expedientes do Ato I.
    /// </summary>
    [Serializable]
    public class CaseArchetypeEntry
    {
        public string archetypeId;
        [Min(0.01f)]
        public float weight = 1f;
        [Range(1, 5)]
        public int minDayRequired = 1;

        [Header("Dados da Certidão (Documento 1)")]
        public string occupation;
        [TextArea(3, 6)]
        public string certificateTemplate;
        public bool hasRedactedText;
        [TextArea(2, 5)]
        public string hiddenRedactedTemplate;

        [Header("Documento 2 — Extrato / Carta Anexa (Bloco 2B)")]
        public string secondaryDocTitle;
        [TextArea(3, 6)]
        public string secondaryDocTemplate;
        public string decisiveClauseTemplate;

        [Header("Relíquia e Julgamento")]
        public string relicName;
        public KarmicWeightType karmicWeight = KarmicWeightType.Neutral;
        public VerdictType expectedVerdict = VerdictType.Reencarnacao;
        public int baseRewardCredits = 15;

        [Header("Interfone (M5)")]
        public string intercomQ1;
        [TextArea(2, 4)]
        public string intercomA1;
        public string intercomQ2;
        [TextArea(2, 4)]
        public string intercomA2;

        [Header("Legendas Diegéticas")]
        [TextArea(2, 4)]
        public string openingLine;
        [TextArea(2, 4)]
        public string inspectReaction;
        [TextArea(2, 4)]
        public string verdictReaction;

        [Header("Reações Específicas ao Veredito (Bloco 2B)")]
        [TextArea(2, 4)]
        public string reactionOnRepouso;
        [TextArea(2, 4)]
        public string reactionOnReencarnacao;
        [TextArea(2, 4)]
        public string reactionOnExpurgo;
    }

    /// <summary>
    /// Catálogo ponderado de nomes brasileiros dos anos 1960 e arquétipos de caso
    /// utilizado pelo ProceduralSoulGenerator no Ato I.
    /// </summary>
    [CreateAssetMenu(
        fileName = "NPCCatalog_Act1",
        menuName = "Tribunal das Almas/NPC Catalog (Ato I)",
        order = 2)]
    public class NPCCatalogSO : ScriptableObject
    {
        [Header("Nomes Brasileiros (Anos 1960)")]
        public List<WeightedNameEntry> firstNames = new List<WeightedNameEntry>();
        public List<WeightedNameEntry> lastNames = new List<WeightedNameEntry>();

        [Header("Arquétipos de Caso Ponderados")]
        public List<CaseArchetypeEntry> archetypes = new List<CaseArchetypeEntry>();

        [Header("Retratos Pixel Art dos NPCs Aleatórios (Bloco 6A)")]
        public List<Sprite> maleNpcPortraits = new List<Sprite>();
        public List<Sprite> femaleNpcPortraits = new List<Sprite>();

        [Header("Sprites de Relíquias (Bloco 6B)")]
        public Sprite relicPocketWatch;
        public Sprite relicInsulin;
        public Sprite relicGoldRing;
        public Sprite relicArchiveKey;
        public Sprite relicBurnedNotebook;
        public Sprite relicGenericLocket;
    }
}
