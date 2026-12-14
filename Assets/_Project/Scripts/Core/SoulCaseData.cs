using UnityEngine;

namespace TribunalDasAlmas.Core
{
    /// <summary>
    /// Classificação do peso cármico registrado na balança do Setor de Triagem 7.
    /// </summary>
    public enum KarmicWeightType
    {
        Neutral = 0,
        HeavyGuilt = 1,
        AltruisticLevitation = -1
    }

    /// <summary>
    /// Veredito oficial disponível na mesa de triagem.
    /// </summary>
    public enum VerdictType
    {
        Repouso,
        Reencarnacao,
        Expurgo
    }

    /// <summary>
    /// Estrutura de dados ScriptableObject que representa um caso completo de alma para julgamento.
    /// </summary>
    [CreateAssetMenu(
        fileName = "Case00_NovaAlma",
        menuName = "Tribunal das Almas/Soul Case Data",
        order = 1)]
    public class SoulCaseData : ScriptableObject
    {
        [Header("Identificação da Alma")]
        public string soulName;
        public string occupation;

        [Header("Certidão de Óbito e Conteúdo Oculto")]
        [TextArea(3, 8)]
        public string certificateSummary;
        public bool hasRedactedText;
        [TextArea(2, 6)]
        public string hiddenRedactedText;

        [Header("Relíquia e Balança Cármica")]
        public string relicName;
        public Sprite customRelicSprite;
        public KarmicWeightType karmicWeight = KarmicWeightType.Neutral;

        [Header("Veredito Esperado")]
        public VerdictType expectedVerdict = VerdictType.Reencarnacao;

        [Header("Diálogo do Interfone")]
        public string intercomQuestion1;
        [TextArea(2, 5)]
        public string intercomAnswer1;
        public string intercomQuestion2;
        [TextArea(2, 5)]
        public string intercomAnswer2;

        [Header("Configuração do Caso")]
        public bool isOnboardingNoTimer;

        [Header("Demo Ato I — Narrativa e Economia (Opcional / Retrocompatível)")]
        public bool isStoryCase;
        [Range(1, 3)]
        public int storyDay = 1;
        [TextArea(2, 5)]
        public string openingDialogue;
        [TextArea(2, 5)]
        public string inspectReactionDialogue;
        [TextArea(2, 5)]
        public string verdictReactionDialogue;
        public bool hasBribeOffer;
        [TextArea(2, 4)]
        public string bribeOfferText;
        public int baseRewardCredits = 10;

        [Header("Documento 2 — Extrato de Ocorrências / Carta Anexa (Bloco 2B)")]
        public string secondaryDocTitle;
        [TextArea(3, 8)]
        public string secondaryDocBody;
        public string decisiveClause;

        [Header("Reações Específicas ao Veredito (Bloco 2B)")]
        [TextArea(2, 5)]
        public string reactionOnRepouso;
        [TextArea(2, 5)]
        public string reactionOnReencarnacao;
        [TextArea(2, 5)]
        public string reactionOnExpurgo;

        [Header("Lucidez — Confronto Extra (Dia 3)")]
        public string lucidityExtraQuestion;
        [TextArea(2, 5)]
        public string lucidityExtraAnswer;

        [Header("Retrato da Alma (Bloco 5B)")]
        public Sprite customPortrait;
        public int modularPortraitSeed;

        /// <summary>
        /// Retorna a reação específica da alma para o veredito carimbado,
        /// com fallback automático para verdictReactionDialogue.
        /// </summary>
        public string GetVerdictReaction(VerdictType verdict)
        {
            string specific = verdict switch
            {
                VerdictType.Repouso => reactionOnRepouso,
                VerdictType.Reencarnacao => reactionOnReencarnacao,
                VerdictType.Expurgo => reactionOnExpurgo,
                _ => string.Empty
            };

            return !string.IsNullOrWhiteSpace(specific) ? specific : verdictReactionDialogue;
        }
    }
}
