using System;
using System.Collections.Generic;
using UnityEngine;

namespace TribunalDasAlmas.Core
{
    /// <summary>
    /// Gera instâncias em runtime de SoulCaseData a partir de um NPCCatalogSO usando
    /// roleta ponderada (weighted random), garantindo não repetir o mesmo nome nem o mesmo
    /// arquétipo consecutivamente no mesmo dia.
    /// </summary>
    public class ProceduralSoulGenerator : MonoBehaviour
    {
        private const string LogPrefix = "[ProceduralSoulGenerator]";

        [Header("Catálogo Ponderado")]
        [SerializeField] private NPCCatalogSO catalog;

        private readonly HashSet<string> _usedNamesToday = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<int> _usedVisualSeedsToday = new HashSet<int>();
        private readonly List<SoulCaseData> _spawnedRuntimeCases = new List<SoulCaseData>();

        private string _lastArchetypeId;
        private string _lastGeneratedName;

        public NPCCatalogSO Catalog
        {
            get => catalog;
            set => catalog = value;
        }

        private void OnDestroy()
        {
            CleanupRuntimeCases();
        }

        /// <summary>
        /// Reinicia o histórico de nomes e último arquétipo ao iniciar um novo dia.
        /// </summary>
        public void ResetDayHistory()
        {
            _usedNamesToday.Clear();
            _usedVisualSeedsToday.Clear();
            _lastArchetypeId = null;
            _lastGeneratedName = null;
        }

        /// <summary>
        /// Registra um nome de NPC fixo de história para evitar colisão no mesmo dia.
        /// </summary>
        public void ReserveNameForToday(string fullName)
        {
            if (!string.IsNullOrWhiteSpace(fullName))
            {
                _usedNamesToday.Add(fullName.Trim());
            }
        }

        /// <summary>
        /// Gera uma nova instância de SoulCaseData compatível com o dia informado (minDayRequired <= currentDay).
        /// Dispara Debug.LogError explícito e retorna null caso o NPCCatalogSO não esteja configurado.
        /// </summary>
        public SoulCaseData GenerateSoulForDay(int currentDay)
        {
            int safeDay = Mathf.Clamp(currentDay, 1, 3);

            if (catalog == null)
            {
                Debug.LogError(
                    $"{LogPrefix} Referência 'catalog' (NPCCatalogSO) está nula no _GameManager! " +
                    "Execute 'Tools/Demo Ato 1/1. Gerar Catalogo Ponderado e Casos de Historia' e " +
                    "'Tools/Demo Ato 1/2. Criar Cena Demo_Act1' (ou vincule NPCCatalog_Act1.asset no Inspector).");
                return null;
            }

            if (catalog.archetypes == null || catalog.archetypes.Count == 0)
            {
                Debug.LogError($"{LogPrefix} NPCCatalogSO '{catalog.name}' não possui arquétipos cadastrados.");
                return null;
            }

            if (catalog.firstNames == null || catalog.firstNames.Count == 0 ||
                catalog.lastNames == null || catalog.lastNames.Count == 0)
            {
                Debug.LogError($"{LogPrefix} NPCCatalogSO '{catalog.name}' não possui listas válidas de nomes/sobrenomes.");
                return null;
            }

            CaseArchetypeEntry chosenArchetype = PickWeightedArchetype(safeDay);
            if (chosenArchetype == null)
            {
                Debug.LogError($"{LogPrefix} Nenhum arquétipo elegível (minDayRequired <= {safeDay}, weight > 0) encontrado em '{catalog.name}'.");
                return null;
            }

            string fullName = GenerateUniqueName();
            _usedNamesToday.Add(fullName);
            _lastGeneratedName = fullName;
            _lastArchetypeId = string.IsNullOrWhiteSpace(chosenArchetype.archetypeId)
                ? chosenArchetype.occupation
                : chosenArchetype.archetypeId;

            SoulCaseData runtimeCase = ScriptableObject.CreateInstance<SoulCaseData>();
            runtimeCase.name = $"Procedural_Day{safeDay}_{fullName.Replace(' ', '_')}";
            runtimeCase.soulName = fullName;
            runtimeCase.occupation = string.IsNullOrWhiteSpace(chosenArchetype.occupation) ? "Cidadão" : chosenArchetype.occupation;
            runtimeCase.certificateSummary = FormatTemplate(chosenArchetype.certificateTemplate, fullName, runtimeCase.occupation);
            runtimeCase.hasRedactedText = chosenArchetype.hasRedactedText;
            runtimeCase.hiddenRedactedText = chosenArchetype.hasRedactedText
                ? FormatTemplate(chosenArchetype.hiddenRedactedTemplate, fullName, runtimeCase.occupation)
                : string.Empty;
            runtimeCase.relicName = chosenArchetype.relicName ?? string.Empty;
            runtimeCase.karmicWeight = chosenArchetype.karmicWeight;
            runtimeCase.expectedVerdict = chosenArchetype.expectedVerdict;
            runtimeCase.intercomQuestion1 = chosenArchetype.intercomQ1 ?? string.Empty;
            runtimeCase.intercomAnswer1 = FormatTemplate(chosenArchetype.intercomA1, fullName, runtimeCase.occupation);
            runtimeCase.intercomQuestion2 = chosenArchetype.intercomQ2 ?? string.Empty;
            runtimeCase.intercomAnswer2 = FormatTemplate(chosenArchetype.intercomA2, fullName, runtimeCase.occupation);
            runtimeCase.isOnboardingNoTimer = false;
            runtimeCase.isStoryCase = false;
            runtimeCase.storyDay = safeDay;
            runtimeCase.openingDialogue = FormatTemplate(chosenArchetype.openingLine, fullName, runtimeCase.occupation);
            runtimeCase.inspectReactionDialogue = FormatTemplate(chosenArchetype.inspectReaction, fullName, runtimeCase.occupation);
            runtimeCase.verdictReactionDialogue = !string.IsNullOrWhiteSpace(chosenArchetype.verdictReaction)
                ? FormatTemplate(chosenArchetype.verdictReaction, fullName, runtimeCase.occupation)
                : "Que a sentença do Setor 7 se cumpra...";
            runtimeCase.hasBribeOffer = false;
            runtimeCase.bribeOfferText = string.Empty;
            runtimeCase.baseRewardCredits = chosenArchetype.baseRewardCredits > 0 ? chosenArchetype.baseRewardCredits : 10;

            runtimeCase.secondaryDocTitle = string.IsNullOrWhiteSpace(chosenArchetype.secondaryDocTitle)
                ? "EXTRATO DE OCORRÊNCIAS"
                : chosenArchetype.secondaryDocTitle;
            runtimeCase.secondaryDocBody = FormatTemplate(chosenArchetype.secondaryDocTemplate, fullName, runtimeCase.occupation);
            runtimeCase.decisiveClause = FormatTemplate(chosenArchetype.decisiveClauseTemplate, fullName, runtimeCase.occupation);

            runtimeCase.reactionOnRepouso = FormatTemplate(chosenArchetype.reactionOnRepouso, fullName, runtimeCase.occupation);
            runtimeCase.reactionOnReencarnacao = FormatTemplate(chosenArchetype.reactionOnReencarnacao, fullName, runtimeCase.occupation);
            runtimeCase.reactionOnExpurgo = FormatTemplate(chosenArchetype.reactionOnExpurgo, fullName, runtimeCase.occupation);

            runtimeCase.customPortrait = null;
            runtimeCase.modularPortraitSeed = GenerateUniqueVisualSeed();

            _spawnedRuntimeCases.Add(runtimeCase);
            return runtimeCase;
        }

        private int GenerateUniqueVisualSeed()
        {
            for (int attempt = 0; attempt < 64; attempt++)
            {
                int face = UnityEngine.Random.Range(0, 5);
                int skin = UnityEngine.Random.Range(0, 4);
                int outfit = UnityEngine.Random.Range(0, 6);
                int outfitCol = UnityEngine.Random.Range(0, 4);
                int eyes = UnityEngine.Random.Range(0, 6);
                int hair = UnityEngine.Random.Range(0, 8);
                int hairCol = UnityEngine.Random.Range(0, 5);
                int detail = UnityEngine.Random.Range(0, 6);

                // Codifica uma combinação visual distinta para cada alma aleatória do expediente
                int seed = ((face * 31 + skin) * 37 + outfit * 7 + outfitCol) * 193 +
                           ((eyes * 41 + hair) * 29 + hairCol * 13 + detail);

                if (seed == 0)
                {
                    seed = 104729 + attempt;
                }

                if (_usedVisualSeedsToday.Add(seed))
                {
                    return seed;
                }
            }

            int fallback = UnityEngine.Random.Range(100000, int.MaxValue - 1);
            while (!_usedVisualSeedsToday.Add(fallback))
            {
                fallback++;
            }
            return fallback;
        }

        private CaseArchetypeEntry PickWeightedArchetype(int currentDay)
        {
            List<CaseArchetypeEntry> eligible = new List<CaseArchetypeEntry>();
            List<CaseArchetypeEntry> nonConsecutiveEligible = new List<CaseArchetypeEntry>();

            for (int i = 0; i < catalog.archetypes.Count; i++)
            {
                CaseArchetypeEntry entry = catalog.archetypes[i];
                if (entry == null || entry.weight <= 0f || entry.minDayRequired > currentDay)
                {
                    continue;
                }

                eligible.Add(entry);

                string key = string.IsNullOrWhiteSpace(entry.archetypeId) ? entry.occupation : entry.archetypeId;
                if (!string.Equals(key, _lastArchetypeId, StringComparison.OrdinalIgnoreCase))
                {
                    nonConsecutiveEligible.Add(entry);
                }
            }

            List<CaseArchetypeEntry> pool = nonConsecutiveEligible.Count > 0 ? nonConsecutiveEligible : eligible;
            if (pool.Count == 0)
            {
                return null;
            }

            float totalWeight = 0f;
            for (int i = 0; i < pool.Count; i++)
            {
                totalWeight += Mathf.Max(0.01f, pool[i].weight);
            }

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;
            for (int i = 0; i < pool.Count; i++)
            {
                cumulative += Mathf.Max(0.01f, pool[i].weight);
                if (roll <= cumulative)
                {
                    return pool[i];
                }
            }

            return pool[pool.Count - 1];
        }

        private string GenerateUniqueName()
        {
            const int maxQuickAttempts = 60;
            for (int attempt = 0; attempt < maxQuickAttempts; attempt++)
            {
                string first = PickWeightedName(catalog.firstNames);
                string last = PickWeightedName(catalog.lastNames);
                string candidate = $"{first} {last}".Trim();

                if (!string.IsNullOrWhiteSpace(candidate) &&
                    !_usedNamesToday.Contains(candidate) &&
                    !string.Equals(candidate, _lastGeneratedName, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }

            // Se as tentativas rápidas colidirem, realiza roleta ponderada diretamente sobre
            // todas as combinações reais (18x18 = 324) ainda não usadas no dia, sem sufixos numéricos.
            List<(string fullName, float combinedWeight)> remainingPairs = CollectUnusedNameCombinations();
            if (remainingPairs.Count == 0)
            {
                // Somente se todas as 324 combinações já tiverem saído no mesmo dia, reinicia o pool do dia
                // mantendo apenas o último nome gerado fora para não repetir consecutivamente.
                _usedNamesToday.Clear();
                if (!string.IsNullOrWhiteSpace(_lastGeneratedName))
                {
                    _usedNamesToday.Add(_lastGeneratedName);
                }
                remainingPairs = CollectUnusedNameCombinations();
            }

            if (remainingPairs.Count > 0)
            {
                float totalWeight = 0f;
                for (int i = 0; i < remainingPairs.Count; i++)
                {
                    totalWeight += remainingPairs[i].combinedWeight;
                }

                float roll = UnityEngine.Random.Range(0f, totalWeight);
                float cumulative = 0f;
                for (int i = 0; i < remainingPairs.Count; i++)
                {
                    cumulative += remainingPairs[i].combinedWeight;
                    if (roll <= cumulative)
                    {
                        return remainingPairs[i].fullName;
                    }
                }

                return remainingPairs[remainingPairs.Count - 1].fullName;
            }

            return $"{PickWeightedName(catalog.firstNames)} {PickWeightedName(catalog.lastNames)}".Trim();
        }

        private List<(string fullName, float combinedWeight)> CollectUnusedNameCombinations()
        {
            List<(string fullName, float combinedWeight)> pairs = new List<(string, float)>();
            for (int i = 0; i < catalog.firstNames.Count; i++)
            {
                WeightedNameEntry f = catalog.firstNames[i];
                if (f == null || string.IsNullOrWhiteSpace(f.value) || f.weight <= 0f)
                {
                    continue;
                }

                for (int j = 0; j < catalog.lastNames.Count; j++)
                {
                    WeightedNameEntry l = catalog.lastNames[j];
                    if (l == null || string.IsNullOrWhiteSpace(l.value) || l.weight <= 0f)
                    {
                        continue;
                    }

                    string full = $"{f.value.Trim()} {l.value.Trim()}";
                    if (!_usedNamesToday.Contains(full))
                    {
                        pairs.Add((full, f.weight * l.weight));
                    }
                }
            }

            return pairs;
        }

        private static string PickWeightedName(List<WeightedNameEntry> entries)
        {
            List<WeightedNameEntry> validEntries = new List<WeightedNameEntry>(entries.Count);
            float totalWeight = 0f;

            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && !string.IsNullOrWhiteSpace(entries[i].value) && entries[i].weight > 0f)
                {
                    validEntries.Add(entries[i]);
                    totalWeight += entries[i].weight;
                }
            }

            if (validEntries.Count == 0 || totalWeight <= 0f)
            {
                return string.Empty;
            }

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;

            for (int i = 0; i < validEntries.Count; i++)
            {
                cumulative += validEntries[i].weight;
                if (roll <= cumulative)
                {
                    return validEntries[i].value.Trim();
                }
            }

            return validEntries[validEntries.Count - 1].value.Trim();
        }

        private static string FormatTemplate(string template, string fullName, string occupation)
        {
            if (string.IsNullOrEmpty(template))
            {
                return string.Empty;
            }

            return template
                .Replace("{name}", fullName)
                .Replace("{occupation}", occupation);
        }

        private void CleanupRuntimeCases()
        {
            for (int i = 0; i < _spawnedRuntimeCases.Count; i++)
            {
                if (_spawnedRuntimeCases[i] != null)
                {
                    Destroy(_spawnedRuntimeCases[i]);
                }
            }
            _spawnedRuntimeCases.Clear();
        }
    }
}
