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

        // Baralhos globais de retratos que persistem entre os Dias 1 a 5 da mesma run
        private readonly List<int> _usedMalePortraitIndices = new List<int>();
        private readonly List<int> _usedFemalePortraitIndices = new List<int>();
        private readonly Queue<int> _malePortraitQueue = new Queue<int>();
        private readonly Queue<int> _femalePortraitQueue = new Queue<int>();
        private Sprite _lastPortraitSprite;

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
        /// Preserva os baralhos de retratos entre os Dias 1, 2 e 3 da mesma campanha.
        /// </summary>
        public void ResetDayHistory()
        {
            _usedNamesToday.Clear();
            _usedVisualSeedsToday.Clear();
            _lastArchetypeId = null;
            _lastGeneratedName = null;
        }

        /// <summary>
        /// Reinicia o baralho global de retratos (masculinos e femininos) no início de uma nova run.
        /// </summary>
        public void ResetRunPortraitDeck()
        {
            _usedMalePortraitIndices.Clear();
            _usedFemalePortraitIndices.Clear();
            _malePortraitQueue.Clear();
            _femalePortraitQueue.Clear();
            _lastPortraitSprite = null;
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
            int safeDay = Mathf.Clamp(currentDay, 1, Act1UpgradeCatalog.MaxAct1Days);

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

            string fullName = GenerateUniqueNameWithGender(out PortraitGender chosenGender);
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
            runtimeCase.baseRewardCredits = chosenArchetype.baseRewardCredits >= Act1UpgradeCatalog.BaseCorrectRewardCredits
                ? chosenArchetype.baseRewardCredits
                : Act1UpgradeCatalog.BaseCorrectRewardCredits;

            runtimeCase.secondaryDocTitle = string.IsNullOrWhiteSpace(chosenArchetype.secondaryDocTitle)
                ? "EXTRATO DE OCORRÊNCIAS"
                : chosenArchetype.secondaryDocTitle;
            runtimeCase.secondaryDocBody = FormatTemplate(chosenArchetype.secondaryDocTemplate, fullName, runtimeCase.occupation);
            runtimeCase.decisiveClause = FormatTemplate(chosenArchetype.decisiveClauseTemplate, fullName, runtimeCase.occupation);

            runtimeCase.reactionOnRepouso = FormatTemplate(chosenArchetype.reactionOnRepouso, fullName, runtimeCase.occupation);
            runtimeCase.reactionOnReencarnacao = FormatTemplate(chosenArchetype.reactionOnReencarnacao, fullName, runtimeCase.occupation);
            runtimeCase.reactionOnExpurgo = FormatTemplate(chosenArchetype.reactionOnExpurgo, fullName, runtimeCase.occupation);

            runtimeCase.customPortrait = PickPortraitForGender(chosenGender);
            runtimeCase.customRelicSprite = ResolveCatalogRelicSprite(runtimeCase.relicName);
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

        private string GenerateUniqueNameWithGender(out PortraitGender chosenGender)
        {
            chosenGender = PortraitGender.Any;

            const int maxQuickAttempts = 60;
            for (int attempt = 0; attempt < maxQuickAttempts; attempt++)
            {
                WeightedNameEntry firstEntry = PickWeightedNameEntry(catalog.firstNames);
                WeightedNameEntry lastEntry = PickWeightedNameEntry(catalog.lastNames);
                string first = firstEntry != null && !string.IsNullOrWhiteSpace(firstEntry.value) ? firstEntry.value.Trim() : string.Empty;
                string last = lastEntry != null && !string.IsNullOrWhiteSpace(lastEntry.value) ? lastEntry.value.Trim() : string.Empty;
                string candidate = $"{first} {last}".Trim();

                if (!string.IsNullOrWhiteSpace(candidate) &&
                    !_usedNamesToday.Contains(candidate) &&
                    !string.Equals(candidate, _lastGeneratedName, StringComparison.OrdinalIgnoreCase))
                {
                    chosenGender = firstEntry != null ? firstEntry.gender : PortraitGender.Any;
                    return candidate;
                }
            }

            // Se as tentativas rápidas colidirem, realiza roleta ponderada diretamente sobre
            // todas as combinações reais ainda não usadas no dia, sem sufixos numéricos.
            List<(string fullName, PortraitGender gender, float combinedWeight)> remainingPairs = CollectUnusedNameCombinations();
            if (remainingPairs.Count == 0)
            {
                // Somente se todas as combinações já tiverem saído no mesmo dia, reinicia o pool do dia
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
                        chosenGender = remainingPairs[i].gender;
                        return remainingPairs[i].fullName;
                    }
                }

                var lastPair = remainingPairs[remainingPairs.Count - 1];
                chosenGender = lastPair.gender;
                return lastPair.fullName;
            }

            WeightedNameEntry fallbackFirst = PickWeightedNameEntry(catalog.firstNames);
            WeightedNameEntry fallbackLast = PickWeightedNameEntry(catalog.lastNames);
            chosenGender = fallbackFirst != null ? fallbackFirst.gender : PortraitGender.Any;
            string fVal = fallbackFirst != null && !string.IsNullOrWhiteSpace(fallbackFirst.value) ? fallbackFirst.value.Trim() : string.Empty;
            string lVal = fallbackLast != null && !string.IsNullOrWhiteSpace(fallbackLast.value) ? fallbackLast.value.Trim() : string.Empty;
            return $"{fVal} {lVal}".Trim();
        }

        private List<(string fullName, PortraitGender gender, float combinedWeight)> CollectUnusedNameCombinations()
        {
            List<(string fullName, PortraitGender gender, float combinedWeight)> pairs =
                new List<(string, PortraitGender, float)>();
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
                        pairs.Add((full, f.gender, f.weight * l.weight));
                    }
                }
            }

            return pairs;
        }

        private static WeightedNameEntry PickWeightedNameEntry(List<WeightedNameEntry> entries)
        {
            if (entries == null || entries.Count == 0)
            {
                return null;
            }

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
                return null;
            }

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;

            for (int i = 0; i < validEntries.Count; i++)
            {
                cumulative += validEntries[i].weight;
                if (roll <= cumulative)
                {
                    return validEntries[i];
                }
            }

            return validEntries[validEntries.Count - 1];
        }

        private Sprite PickPortraitForGender(PortraitGender gender)
        {
            if (catalog == null)
            {
                return null;
            }

            bool hasMale = HasAnyValidSprite(catalog.maleNpcPortraits);
            bool hasFemale = HasAnyValidSprite(catalog.femaleNpcPortraits);

            if (!hasMale && !hasFemale)
            {
                return null;
            }

            PortraitGender resolved = gender;
            if (resolved == PortraitGender.Any)
            {
                if (hasMale && hasFemale)
                {
                    resolved = UnityEngine.Random.value < 0.5f ? PortraitGender.Male : PortraitGender.Female;
                }
                else
                {
                    resolved = hasMale ? PortraitGender.Male : PortraitGender.Female;
                }
            }
            else if (resolved == PortraitGender.Male && !hasMale)
            {
                resolved = PortraitGender.Female;
            }
            else if (resolved == PortraitGender.Female && !hasFemale)
            {
                resolved = PortraitGender.Male;
            }

            return resolved == PortraitGender.Female
                ? DrawPortraitFromDeck(catalog.femaleNpcPortraits, _femalePortraitQueue, _usedFemalePortraitIndices)
                : DrawPortraitFromDeck(catalog.maleNpcPortraits, _malePortraitQueue, _usedMalePortraitIndices);
        }

        private Sprite DrawPortraitFromDeck(List<Sprite> portraitPool, Queue<int> deckQueue, List<int> usedIndices)
        {
            if (portraitPool == null || portraitPool.Count == 0)
            {
                return null;
            }

            List<int> validIndices = new List<int>(portraitPool.Count);
            for (int i = 0; i < portraitPool.Count; i++)
            {
                if (portraitPool[i] != null)
                {
                    validIndices.Add(i);
                }
            }

            if (validIndices.Count == 0)
            {
                return null;
            }

            // Filtra eventuais índices inválidos que tenham ficado na fila após edição de catálogo
            int queuedCount = deckQueue.Count;
            for (int i = 0; i < queuedCount; i++)
            {
                int q = deckQueue.Dequeue();
                if (q >= 0 && q < portraitPool.Count && portraitPool[q] != null && !usedIndices.Contains(q))
                {
                    deckQueue.Enqueue(q);
                }
            }

            if (deckQueue.Count == 0)
            {
                List<int> candidates = new List<int>(validIndices.Count);
                for (int i = 0; i < validIndices.Count; i++)
                {
                    int idx = validIndices[i];
                    if (!usedIndices.Contains(idx))
                    {
                        candidates.Add(idx);
                    }
                }

                if (candidates.Count == 0)
                {
                    usedIndices.Clear();
                    candidates.AddRange(validIndices);
                }

                // Embaralha via Fisher-Yates
                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int swapIdx = UnityEngine.Random.Range(0, i + 1);
                    int tmp = candidates[i];
                    candidates[i] = candidates[swapIdx];
                    candidates[swapIdx] = tmp;
                }

                // Garante que o primeiro rosto do novo ciclo nunca repita o último exibido
                if (candidates.Count > 1 && _lastPortraitSprite != null && portraitPool[candidates[0]] == _lastPortraitSprite)
                {
                    int altIdx = UnityEngine.Random.Range(1, candidates.Count);
                    int tmp = candidates[0];
                    candidates[0] = candidates[altIdx];
                    candidates[altIdx] = tmp;
                }

                for (int i = 0; i < candidates.Count; i++)
                {
                    deckQueue.Enqueue(candidates[i]);
                }
            }

            if (deckQueue.Count == 0)
            {
                return null;
            }

            int nextIndex = deckQueue.Dequeue();
            if (!usedIndices.Contains(nextIndex))
            {
                usedIndices.Add(nextIndex);
            }

            Sprite chosen = portraitPool[nextIndex];
            _lastPortraitSprite = chosen;
            return chosen;
        }

        private static bool HasAnyValidSprite(List<Sprite> sprites)
        {
            if (sprites == null || sprites.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < sprites.Count; i++)
            {
                if (sprites[i] != null)
                {
                    return true;
                }
            }

            return false;
        }

        private Sprite ResolveCatalogRelicSprite(string relicName)
        {
            if (catalog == null || string.IsNullOrWhiteSpace(relicName))
            {
                return null;
            }

            string n = relicName.ToLowerInvariant();
            if (n.Contains("relógio") || n.Contains("relogio") || n.Contains("bolso"))
            {
                return catalog.relicPocketWatch != null ? catalog.relicPocketWatch : catalog.relicGenericLocket;
            }

            if (n.Contains("insulina") || n.Contains("frasco") || n.Contains("penicilina") ||
                n.Contains("remédio") || n.Contains("remedio") || n.Contains("ampola"))
            {
                return catalog.relicInsulin != null ? catalog.relicInsulin : catalog.relicGenericLocket;
            }

            if (n.Contains("anel") || n.Contains("aliança") || n.Contains("alianca") ||
                n.Contains("sinete") || n.Contains("ouro") || n.Contains("abotoadura"))
            {
                return catalog.relicGoldRing != null ? catalog.relicGoldRing : catalog.relicGenericLocket;
            }

            if (n.Contains("chave") || n.Contains("arquivo") || n.Contains("cofre") ||
                n.Contains("crachá") || n.Contains("cracha"))
            {
                return catalog.relicArchiveKey != null ? catalog.relicArchiveKey : catalog.relicGenericLocket;
            }

            if (n.Contains("caderno") || n.Contains("diário") || n.Contains("diario") ||
                n.Contains("livro") || n.Contains("bloco") || n.Contains("lauda") || n.Contains("queimad"))
            {
                return catalog.relicBurnedNotebook != null ? catalog.relicBurnedNotebook : catalog.relicGenericLocket;
            }

            return catalog.relicGenericLocket;
        }

        private static string FormatTemplate(string template, string fullName, string occupation)
        {
            if (string.IsNullOrEmpty(template))
            {
                return string.Empty;
            }

            return template
                .Replace("{name}", fullName)
                .Replace("{NAME}", fullName)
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
