using System.IO;
using TMPro;
using TribunalDasAlmas.Mechanics;
using TribunalDasAlmas.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TribunalDasAlmas.Core.Editor
{
    /// <summary>
    /// Ferramenta Editor do Bloco 7B (Menu 11):
    /// Expande a campanha de Demo_Act1.unity de 3 para 5 dias (135s cada),
    /// conecta o ErrorLampsHUD (5 lâmpadas de glosa + badge Ritmo),
    /// atualiza o placar de cotas para DIA 1/5 (preservando 100% o layout visual do Bloco 7A),
    /// realinha os 6 casos de história às novas datas de desbloqueio de ferramentas
    /// e garante que arquétipos com tarja preta só sorteiem a partir do Dia 3 (Tinta Reveladora).
    /// </summary>
    public static class Act1FiveDayEconomyTool
    {
        private const string LogPrefix = "[Act1FiveDayEconomyTool]";
        private const string DemoScenePath = "Assets/_Project/Scenes/Demo_Act1.unity";
        private const string Act1CasesFolder = "Assets/_Project/ScriptableObjects/Act1";
        private const string SpecialEliteFontPath = "Assets/_Project/Art/Fonts/Font_SpecialElite_SDF.asset";
        private const string PixelifySansFontPath = "Assets/_Project/Art/Fonts/Font_PixelifySans_SDF.asset";

        [MenuItem("Tools/Demo Ato 1/11. Aplicar Bloco 7B (5 Dias, Economia e Upgrades 2 Niveis)")]
        public static void ApplyBloco7B()
        {
            if (!File.Exists(Path.GetFullPath(DemoScenePath)))
            {
                Debug.LogError($"{LogPrefix} Cena '{DemoScenePath}' não encontrada. Abortando sem chamar NewScene.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
            TMP_FontAsset specialEliteFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SpecialEliteFontPath);
            TMP_FontAsset pixelifySansFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PixelifySansFontPath);

            int updatedStoryCount = UpdateStoryCasesForFiveDays();
            int updatedCatalogArchetypes = UpdateNpcCatalogForFiveDays();

            // Localiza _GameManager (Act1ShiftManager) sem recriar a cena
            Act1ShiftManager shiftManager = Object.FindFirstObjectByType<Act1ShiftManager>();
            if (shiftManager == null)
            {
                Debug.LogError($"{LogPrefix} Act1ShiftManager não encontrado na cena '{DemoScenePath}'.");
                return;
            }

            // Cria ou reutiliza UI_ErrorLampsHUD na raiz da cena e aplica tipografia oficial
            ErrorLampsHUD lampsHud = Object.FindFirstObjectByType<ErrorLampsHUD>();
            if (lampsHud == null)
            {
                GameObject hudObj = new GameObject("UI_ErrorLampsHUD");
                lampsHud = hudObj.AddComponent<ErrorLampsHUD>();
                Undo.RegisterCreatedObjectUndo(hudObj, "Create UI_ErrorLampsHUD");
            }

            SerializedObject hudSo = new SerializedObject(lampsHud);
            hudSo.Update();
            AssignObjectIfNotNull(hudSo, "titleFontAsset", specialEliteFont);
            AssignObjectIfNotNull(hudSo, "uiFontAsset", pixelifySansFont);
            hudSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(lampsHud);

            PneumaticLeverController lever = Object.FindFirstObjectByType<PneumaticLeverController>();

            SerializedObject mgrSo = new SerializedObject(shiftManager);
            mgrSo.Update();
            SerializedProperty durProp = mgrSo.FindProperty("shiftDurationSeconds");
            if (durProp != null)
            {
                durProp.floatValue = Act1UpgradeCatalog.DefaultShiftDurationSeconds;
            }

            SerializedProperty startDayProp = mgrSo.FindProperty("startingDay");
            if (startDayProp != null)
            {
                startDayProp.intValue = 1;
            }

            AssignObjectIfNotNull(mgrSo, "errorLampsHUD", lampsHud);
            AssignObjectIfNotNull(mgrSo, "pneumaticLever", lever);
            mgrSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(shiftManager);

            // Atualiza apenas o texto de preview do Placar de Cotas (DIA 1/3 -> DIA 1/5) sem alterar layout
            bool quotaUpdated = UpdateQuotaBoardPreviewText(scene);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log(
                $"{LogPrefix} Bloco 7B aplicado com sucesso em '{DemoScenePath}'!\n" +
                $"• Duração base do turno: {Act1UpgradeCatalog.DefaultShiftDurationSeconds:0}s | Campanha: {Act1UpgradeCatalog.MaxAct1Days} dias\n" +
                $"• Economia: +{Act1UpgradeCatalog.BaseCorrectRewardCredits} CR/acerto | Ritmo x3+: +{Act1UpgradeCatalog.BaseStreakBonusCredits} CR | Taxa Diária: -{Act1UpgradeCatalog.DailyPermanenceTaxCredits} CR\n" +
                $"• ErrorLampsHUD conectado: {(lampsHud != null ? lampsHud.name : "N/A")} | PneumaticLever: {(lever != null ? lever.name : "N/A")}\n" +
                $"• Placar atualizado para DIA 1/5: {quotaUpdated}\n" +
                $"• Casos de História atualizados: {updatedStoryCount}/6 | Arquétipos no Catálogo ajustados: {updatedCatalogArchetypes}");
        }

        private static int UpdateStoryCasesForFiveDays()
        {
            int count = 0;

            SoulCaseData zulmira = AssetDatabase.LoadAssetAtPath<SoulCaseData>($"{Act1CasesFolder}/Story01_Day1_Zulmira.asset");
            if (zulmira != null)
            {
                zulmira.storyDay = 1;
                zulmira.baseRewardCredits = Act1UpgradeCatalog.BaseCorrectRewardCredits;
                EditorUtility.SetDirty(zulmira);
                count++;
            }

            SoulCaseData valdir = AssetDatabase.LoadAssetAtPath<SoulCaseData>($"{Act1CasesFolder}/Story02_Day1_Valdir.asset");
            if (valdir != null)
            {
                valdir.storyDay = 2;
                valdir.relicName = "Relógio de Bolso Derretido";
                valdir.baseRewardCredits = Act1UpgradeCatalog.BaseCorrectRewardCredits;
                EditorUtility.SetDirty(valdir);
                count++;
            }

            SoulCaseData artur = AssetDatabase.LoadAssetAtPath<SoulCaseData>($"{Act1CasesFolder}/Story03_Day2_Artur.asset");
            if (artur != null)
            {
                // Dia 2 tem Balança + Relíquias ativas e Tinta bloqueada até o Dia 3:
                // Artur passa a ser 100% resolvível via Balança + Recibo Anexo (DD-013) sem tarja bloqueada.
                artur.storyDay = 2;
                artur.hasRedactedText = false;
                artur.relicName = "Cartela de Insulina Pediátrica";
                artur.baseRewardCredits = Act1UpgradeCatalog.BaseCorrectRewardCredits;
                artur.openingDialogue = "Eu sei que o B.O. me condena, inspetor... mas olhe o recibo da farmácia junto com minha relíquia.";
                artur.secondaryDocBody =
                    "<b>B.O. #904/69:</b> Apreendidos 4 kg de cobre em subestação desativada.\n" +
                    "<b>Recibo Anexo (Farmácia Central):</b> Compra urgente de insulina pediátrica feita na mesma hora com o valor exato da sucata.\n" +
                    "<b>Relíquia:</b> Cartela de Insulina Pediátrica (aplica Isenção DD-013 na Balança).";
                artur.verdictReactionDialogue = "Obrigado por enxergar além do B.O., senhor.";
                artur.reactionOnRepouso = "Obrigado por olhar além da culpa na Balança, inspetor... minha filha sobreviveu graças àquela noite.";
                artur.reactionOnExpurgo = "O senhor não viu o recibo da insulina da minha filha?! Eu só queria mantê-la viva!";
                EditorUtility.SetDirty(artur);
                count++;
            }

            SoulCaseData otavio = AssetDatabase.LoadAssetAtPath<SoulCaseData>($"{Act1CasesFolder}/Story04_Day2_Otavio.asset");
            if (otavio != null)
            {
                otavio.storyDay = 3;
                otavio.relicName = "Anel de Sinete Dourado";
                otavio.baseRewardCredits = Act1UpgradeCatalog.BaseCorrectRewardCredits;
                otavio.bribeOfferText = "Bilhete de V. Sombra (+25 CR e isenção de glosa neste dossiê) por carimbar Repouso Eterno.";
                EditorUtility.SetDirty(otavio);
                count++;
            }

            SoulCaseData clara = AssetDatabase.LoadAssetAtPath<SoulCaseData>($"{Act1CasesFolder}/Story05_Day3_Clara.asset");
            if (clara != null)
            {
                clara.storyDay = 4;
                clara.relicName = "Chave de Arquivo (1968)";
                clara.baseRewardCredits = Act1UpgradeCatalog.BaseCorrectRewardCredits;
                EditorUtility.SetDirty(clara);
                count++;
            }

            SoulCaseData helena = AssetDatabase.LoadAssetAtPath<SoulCaseData>($"{Act1CasesFolder}/Story06_Day3_Helena.asset");
            if (helena != null)
            {
                helena.storyDay = 5;
                helena.relicName = "Caderno Queimado (1968)";
                helena.baseRewardCredits = Act1UpgradeCatalog.BaseCorrectRewardCredits;
                EditorUtility.SetDirty(helena);
                count++;
            }

            return count;
        }

        private static int UpdateNpcCatalogForFiveDays()
        {
            NPCCatalogSO catalog = AssetDatabase.LoadAssetAtPath<NPCCatalogSO>($"{Act1CasesFolder}/NPCCatalog_Act1.asset");
            if (catalog == null || catalog.archetypes == null)
            {
                Debug.LogWarning($"{LogPrefix} NPCCatalog_Act1.asset não encontrado em '{Act1CasesFolder}'.");
                return 0;
            }

            int updated = 0;
            for (int i = 0; i < catalog.archetypes.Count; i++)
            {
                CaseArchetypeEntry entry = catalog.archetypes[i];
                if (entry == null)
                {
                    continue;
                }

                entry.baseRewardCredits = Act1UpgradeCatalog.BaseCorrectRewardCredits;

                // Tinta Reveladora agora libera no Dia 3: impede sorteio de tarjas pretas no Dia 2
                if (entry.hasRedactedText && entry.minDayRequired < 3)
                {
                    entry.minDayRequired = 3;
                }

                updated++;
            }

            EditorUtility.SetDirty(catalog);
            return updated;
        }

        private static bool UpdateQuotaBoardPreviewText(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name != "ZoneA_BoothBackground")
                {
                    continue;
                }

                Transform quotaTextTf = roots[i].transform.Find("ZoneA_QuotaBoard/QuotaBoard_Text");
                if (quotaTextTf == null)
                {
                    return false;
                }

                TMP_Text tmp = quotaTextTf.GetComponent<TMP_Text>();
                if (tmp == null)
                {
                    return false;
                }

                if (!string.IsNullOrEmpty(tmp.text))
                {
                    tmp.text = tmp.text.Replace("DIA 1/3", "DIA 1/5");
                    if (!tmp.text.Contains("/5"))
                    {
                        tmp.text = "SETOR DE TRIAGEM 7\nATO I — DIA 1/5";
                    }
                }
                else
                {
                    tmp.text = "SETOR DE TRIAGEM 7\nATO I — DIA 1/5";
                }

                EditorUtility.SetDirty(tmp);
                return true;
            }

            return false;
        }

        private static void AssignObjectIfNotNull(SerializedObject so, string propertyName, Object target)
        {
            if (so == null || target == null)
            {
                return;
            }

            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.objectReferenceValue = target;
            }
        }
    }
}
