using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using TribunalDasAlmas.Core;
using TribunalDasAlmas.Mechanics;
using TribunalDasAlmas.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace TribunalDasAlmas.Core.Editor
{
    /// <summary>
    /// Ferramentas Editor do Ato I ("O Setor de Triagem 7"):
    /// 1. Gera o catálogo ponderado (NPCCatalogSO) com 18+ nomes e 10 arquétipos + os 6 casos fixos de história.
    /// 2. Monta e salva a cena jogável Assets/_Project/Scenes/Demo_Act1.unity sem alterar Sandbox_VerticalSlice.unity.
    /// </summary>
    public static class Act1SetupTools
    {
        private const string LogPrefix = "[Act1SetupTools]";
        private const string Act1AssetsFolder = "Assets/_Project/ScriptableObjects/Act1";
        private const string CatalogAssetPath = "Assets/_Project/ScriptableObjects/Act1/NPCCatalog_Act1.asset";
        private const string DemoSceneFolder = "Assets/_Project/Scenes";
        private const string DemoScenePath = "Assets/_Project/Scenes/Demo_Act1.unity";
        private const string SpritesFolderPath = "Assets/_Project/Sprites/Placeholders";

        private const string Story01Path = "Assets/_Project/ScriptableObjects/Act1/Story01_Day1_Zulmira.asset";
        private const string Story02Path = "Assets/_Project/ScriptableObjects/Act1/Story02_Day1_Valdir.asset";
        private const string Story03Path = "Assets/_Project/ScriptableObjects/Act1/Story03_Day2_Artur.asset";
        private const string Story04Path = "Assets/_Project/ScriptableObjects/Act1/Story04_Day2_Otavio.asset";
        private const string Story05Path = "Assets/_Project/ScriptableObjects/Act1/Story05_Day3_Clara.asset";
        private const string Story06Path = "Assets/_Project/ScriptableObjects/Act1/Story06_Day3_Helena.asset";

        private const string LayerBackgroundBooth = "00_Background_Booth";
        private const string LayerDeskSurface = "10_DeskSurface";
        private const string LayerDeskPropsFixed = "20_DeskProps_Fixed";
        private const string LayerDraggableDocs = "30_DraggableDocs";

        // Paleta Oficial 70-20-10
        private static readonly Color ColorInkDark = new Color32(0x1C, 0x20, 0x26, 0xFF);          // #1C2026
        private static readonly Color ColorBoothWall = new Color32(0x34, 0x3C, 0x47, 0xFF);        // #343C47
        private static readonly Color ColorDeskFelt = new Color32(0x4A, 0x54, 0x48, 0xFF);         // #4A5448
        private static readonly Color ColorWoodMahogany = new Color32(0x2E, 0x23, 0x1E, 0xFF);     // #2E231E
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);       // #DFD5C0
        private static readonly Color ColorAgedPaper = new Color32(0xC8, 0xB9, 0x9E, 0xFF);        // #C8B99E
        private static readonly Color ColorStampRepouso = new Color32(0xD4, 0xAF, 0x37, 0xFF);     // #D4AF37
        private static readonly Color ColorStampReencarnacao = new Color32(0x2B, 0x5B, 0x84, 0xFF);// #2B5B84
        private static readonly Color ColorStampExpurgo = new Color32(0x9E, 0x2A, 0x2B, 0xFF);     // #9E2A2B
        private static readonly Color ColorRevealingInk = new Color32(0x6C, 0x34, 0x83, 0xFF);     // #6C3483
        private static readonly Color ColorVioletHalo = new Color32(0xBB, 0x8F, 0xCE, 0xFF);       // #BB8FCE
        private static readonly Color ColorGlassTint = new Color(0.55f, 0.64f, 0.68f, 0.24f);
        private static readonly Color ColorSilhouette = new Color(0.11f, 0.13f, 0.15f, 0.85f);

        private sealed class PlaceholderSprites
        {
            public Sprite Square;
            public Sprite Circle;
            public Sprite WiredGlass;
        }

        [MenuItem("Tools/Demo Ato 1/1. Gerar Catalogo Ponderado e Casos de Historia")]
        public static void GenerateCatalogAndStoryCases()
        {
            try
            {
                EnsureFolderHierarchyExists(Act1AssetsFolder);

                NPCCatalogSO catalog = CreateOrUpdateCatalogAsset();
                CreateOrUpdateAllStoryCases();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (catalog != null)
                {
                    EditorGUIUtility.PingObject(catalog);
                }

                Debug.Log(
                    $"{LogPrefix} Catálogo ponderado ({catalog.firstNames.Count} nomes, {catalog.lastNames.Count} sobrenomes, " +
                    $"{catalog.archetypes.Count} arquétipos) e os 6 casos fixos de história foram gerados em '{Act1AssetsFolder}'.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} Erro ao gerar catálogo e casos do Ato I: {ex}");
            }
        }

        [MenuItem("Tools/Demo Ato 1/2. Criar Cena Demo_Act1")]
        public static void BuildDemoAct1Scene()
        {
            try
            {
                ProjectSetupTool.ConfigureSortingLayers();
                EnsureFolderHierarchyExists(DemoSceneFolder);
                EnsureFolderHierarchyExists(SpritesFolderPath);
                EnsureAct1DataAssetsExist();

                // IMPORTANTE: criar a nova cena ANTES de carregar os ScriptableObjects/Sprites.
                // EditorSceneManager.NewScene dispara UnloadUnusedAssets(), o que descarregaria
                // assets carregados antes da criação da cena e gravaria {fileID: 0} no Inspector.
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                NPCCatalogSO catalog = LoadRequiredAsset<NPCCatalogSO>(CatalogAssetPath);
                SoulCaseData zulmira = LoadRequiredAsset<SoulCaseData>(Story01Path);
                SoulCaseData valdir = LoadRequiredAsset<SoulCaseData>(Story02Path);
                SoulCaseData artur = LoadRequiredAsset<SoulCaseData>(Story03Path);
                SoulCaseData otavio = LoadRequiredAsset<SoulCaseData>(Story04Path);
                SoulCaseData clara = LoadRequiredAsset<SoulCaseData>(Story05Path);
                SoulCaseData helena = LoadRequiredAsset<SoulCaseData>(Story06Path);

                if (catalog == null || zulmira == null || valdir == null || artur == null ||
                    otavio == null || clara == null || helena == null)
                {
                    Debug.LogError(
                        $"{LogPrefix} Abortando montagem de '{DemoScenePath}': um ou mais assets obrigatórios em " +
                        $"'{Act1AssetsFolder}' não puderam ser carregados. Execute primeiro " +
                        "'Tools/Demo Ato 1/1. Gerar Catalogo Ponderado e Casos de Historia'.");
                    return;
                }

                PlaceholderSprites sprites = EnsurePersistentPlaceholderSprites();

                // 1. Main Camera ortográfica 16:9 SEM PixelPerfectCamera (nitidez total TextMeshPro em 1920x1080)
                Camera mainCamera = CreateMainCamera();
                CreateGlobalLight2D();
                CreateEventSystem();

                // 2. _GameManager com Act1ShiftManager + ProceduralSoulGenerator + DialogueSubtitleUI
                GameObject managerObj = new GameObject("_GameManager");
                Act1ShiftManager shiftManager = managerObj.AddComponent<Act1ShiftManager>();
                ProceduralSoulGenerator generator = managerObj.AddComponent<ProceduralSoulGenerator>();

                GameObject subtitleObj = new GameObject("ZoneA_DialogueSubtitleUI");
                DialogueSubtitleUI subtitleUI = subtitleObj.AddComponent<DialogueSubtitleUI>();

                GameObject manualObj = new GameObject("UI_AuditorManual");
                AuditorManualUI auditorManual = manualObj.AddComponent<AuditorManualUI>();

                GameObject kaelObj = new GameObject("UI_KaelBriefing");
                KaelBriefingController kaelBriefing = kaelObj.AddComponent<KaelBriefingController>();

                GameObject ledgerObj = new GameObject("UI_EndOfDayLedger");
                EndOfDayLedgerUI endOfDayLedger = ledgerObj.AddComponent<EndOfDayLedgerUI>();

                GameObject mainMenuObj = new GameObject("UI_MainMenu");
                MainMenuUI mainMenuUI = mainMenuObj.AddComponent<MainMenuUI>();

                GameObject pauseMenuObj = new GameObject("UI_PauseMenu");
                PauseMenuUI pauseMenuUI = pauseMenuObj.AddComponent<PauseMenuUI>();

                GameObject gameOverObj = new GameObject("UI_GameOver");
                GameOverUI gameOverUI = gameOverObj.AddComponent<GameOverUI>();

                GameObject endingObj = new GameObject("UI_EndingScreen");
                EndingScreenUI endingScreenUI = endingObj.AddComponent<EndingScreenUI>();

                // 3. Montagem das Zonas A, B, C, D e E na paleta oficial 70-20-10
                (TextMeshPro quotaHeaderText, ShiftClockController shiftClock, IntercomController intercomController) =
                    BuildZoneA(sprites, shiftManager, subtitleUI, mainCamera);
                WeighingScaleController weighingScale = BuildZoneB(sprites, shiftManager, mainCamera);
                BuildZoneC(sprites);
                (RevealingInkController revealingInk, StampController stampController, PneumaticLeverController leverController) =
                    BuildZoneD(sprites, shiftManager, mainCamera);
                BribeNoteController bribeNoteController = BuildZoneEBottomSlot(sprites, shiftManager, subtitleUI, weighingScale, mainCamera);

                // 4. Vincular referências via SerializedObject
                ConfigureIntercomDependencies(intercomController, weighingScale);
                ConfigureGenerator(generator, catalog);
                ConfigureSubtitleUI(subtitleUI, shiftManager, weighingScale);
                ConfigurePauseMenu(pauseMenuUI, shiftManager, auditorManual);
                ConfigureAct1ShiftManager(
                    shiftManager,
                    generator,
                    subtitleUI,
                    weighingScale,
                    revealingInk,
                    shiftClock,
                    kaelBriefing,
                    intercomController,
                    bribeNoteController,
                    endOfDayLedger,
                    mainMenuUI,
                    pauseMenuUI,
                    gameOverUI,
                    endingScreenUI,
                    auditorManual,
                    quotaHeaderText,
                    zulmira,
                    valdir,
                    artur,
                    otavio,
                    clara,
                    helena);

                // 4.5 Reaplica automaticamente Pixel Art 1960 e Audio Diegetico se os assets já estiverem gerados
                if (Act1PixelArtGenerator.TryLoadExistingSprites(out Act1PixelArtGenerator.PixelArtSpriteBundle pixelArtBundle))
                {
                    int appliedPixelArt = Act1PixelArtGenerator.ApplyPixelArtToOpenScene(scene, pixelArtBundle);
                    Debug.Log($"{LogPrefix} Pixel Art 1960 reaplicada automaticamente na cena ({appliedPixelArt} sprites aplicados).");
                }

                if (Act1AudioGenerator.TryLoadExistingAudioClips(out Act1AudioGenerator.AudioClipBundle audioBundle))
                {
                    int appliedAudio = Act1AudioGenerator.ApplyAudioToOpenScene(scene, audioBundle);
                    Debug.Log($"{LogPrefix} Áudio Diegético reconectado automaticamente na cena ({appliedAudio} clipes aplicados).");
                }

                if (Act1Bloco5BUpgradeTool.TryApplyExistingBloco5BAssetsToOpenScene(scene))
                {
                    Debug.Log($"{LogPrefix} Menus, retratos e melhorias do Bloco 5B reaplicados automaticamente na cena.");
                }

                if (Act1PropsUpgradeTool.TryApplyExistingBloco6BAssetsToOpenScene(scene))
                {
                    Debug.Log($"{LogPrefix} Ferramentas e relíquias do Bloco 6B reaplicadas automaticamente na cena.");
                }

                if (Act1PolishAndTypographyTool.TryApplyExistingBloco6CAssetsToOpenScene(scene))
                {
                    Debug.Log($"{LogPrefix} Alavanca em 2 peças, carimbos e tipografia do Bloco 6C reaplicados automaticamente na cena.");
                }

                if (Act1EnvironmentUpgradeTool.TryApplyExistingBloco7AAssetsToOpenScene(scene))
                {
                    Debug.Log($"{LogPrefix} Mesa, cabine e Game Feel do Bloco 7A reaplicados automaticamente na cena.");
                }

                // 5. Salvar Assets/_Project/Scenes/Demo_Act1.unity e adicionar como cena principal (índice 0) das Build Settings
                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, DemoScenePath);
                if (!saved)
                {
                    Debug.LogError($"{LogPrefix} Falha ao salvar a cena '{DemoScenePath}'.");
                    return;
                }

                AddSceneToBuildSettings(DemoScenePath, makePrimaryIndexZero: true);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                SceneAsset savedScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoScenePath);
                if (savedScene != null)
                {
                    EditorGUIUtility.PingObject(savedScene);
                }

                Debug.Log(
                    $"{LogPrefix} Cena '{DemoScenePath}' criada e adicionada às Build Settings com sucesso! " +
                    "(Sandbox_VerticalSlice.unity preservada intacta.)");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} Erro ao montar a cena Demo_Act1: {ex}");
            }
        }

        #region Geração do Catálogo Ponderado e 6 Casos de História

        private static void EnsureAct1DataAssetsExist()
        {
            bool missingAny =
                AssetDatabase.LoadAssetAtPath<NPCCatalogSO>(CatalogAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<SoulCaseData>(Story01Path) == null ||
                AssetDatabase.LoadAssetAtPath<SoulCaseData>(Story02Path) == null ||
                AssetDatabase.LoadAssetAtPath<SoulCaseData>(Story03Path) == null ||
                AssetDatabase.LoadAssetAtPath<SoulCaseData>(Story04Path) == null ||
                AssetDatabase.LoadAssetAtPath<SoulCaseData>(Story05Path) == null ||
                AssetDatabase.LoadAssetAtPath<SoulCaseData>(Story06Path) == null;

            if (missingAny)
            {
                Debug.Log($"{LogPrefix} Assets do Ato I ausentes; gerando catálogo e 6 casos de história automaticamente...");
                GenerateCatalogAndStoryCases();
            }
        }

        private static NPCCatalogSO CreateOrUpdateCatalogAsset()
        {
            NPCCatalogSO catalog = AssetDatabase.LoadAssetAtPath<NPCCatalogSO>(CatalogAssetPath);
            bool isNew = false;

            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<NPCCatalogSO>();
                isNew = true;
            }

            catalog.firstNames = new List<WeightedNameEntry>
            {
                new WeightedNameEntry("Geraldo", 1.3f),
                new WeightedNameEntry("Sebastião", 1.2f),
                new WeightedNameEntry("Benedito", 1.1f),
                new WeightedNameEntry("Oswaldo", 1.0f),
                new WeightedNameEntry("Waldemar", 0.9f),
                new WeightedNameEntry("Antônio", 1.5f),
                new WeightedNameEntry("Joaquim", 1.3f),
                new WeightedNameEntry("Ademar", 1.0f),
                new WeightedNameEntry("Eurides", 0.85f),
                new WeightedNameEntry("Iracema", 1.1f),
                new WeightedNameEntry("Conceição", 1.2f),
                new WeightedNameEntry("Terezinha", 1.4f),
                new WeightedNameEntry("Lourdes", 1.3f),
                new WeightedNameEntry("Alzira", 1.0f),
                new WeightedNameEntry("Nair", 1.1f),
                new WeightedNameEntry("Marlene", 1.2f),
                new WeightedNameEntry("Odette", 0.9f),
                new WeightedNameEntry("Nélson", 1.2f)
            };

            catalog.lastNames = new List<WeightedNameEntry>
            {
                new WeightedNameEntry("Ferreira", 1.4f),
                new WeightedNameEntry("Almeida", 1.3f),
                new WeightedNameEntry("Barbosa", 1.2f),
                new WeightedNameEntry("Carvalho", 1.3f),
                new WeightedNameEntry("Pacheco", 1.0f),
                new WeightedNameEntry("Ribeiro", 1.4f),
                new WeightedNameEntry("Teixeira", 1.1f),
                new WeightedNameEntry("Moreira", 1.2f),
                new WeightedNameEntry("Bittencourt", 0.8f),
                new WeightedNameEntry("Moraes", 1.1f),
                new WeightedNameEntry("Peixoto", 0.95f),
                new WeightedNameEntry("Cavalcanti", 1.0f),
                new WeightedNameEntry("Azevedo", 1.1f),
                new WeightedNameEntry("Fontes", 1.0f),
                new WeightedNameEntry("Machado", 1.3f),
                new WeightedNameEntry("Prado", 1.1f),
                new WeightedNameEntry("Siqueira", 1.0f),
                new WeightedNameEntry("Lopes", 1.3f)
            };

            catalog.archetypes = new List<CaseArchetypeEntry>
            {
                // 1. Alma honesta comum (Dia 1+)
                new CaseArchetypeEntry
                {
                    archetypeId = "HonestCobbler",
                    weight = 1.6f,
                    minDayRequired = 1,
                    occupation = "Sapateiro",
                    certificateTemplate = "Óbito natural em 14/05/1969 aos 76 anos. {name} manteve oficina no bairro da Luz por 42 anos, sem registros criminais ou pendências civis.",
                    hasRedactedText = false,
                    hiddenRedactedTemplate = string.Empty,
                    secondaryDocTitle = "EXTRATO PAROQUIAL E CIVIL",
                    secondaryDocTemplate = "<b>Registro Civil #441-B:</b> Nenhum litígio aberto.\n<b>Testemunho Vizinhança:</b> \"Consertava botinas fiado para operários sem cobrar juros.\"\n<b>Nota:</b> Sem relíquia retida; deseja retomar o ciclo.",
                    decisiveClauseTemplate = "sem registros criminais ou pendências civis",
                    relicName = string.Empty,
                    karmicWeight = KarmicWeightType.Neutral,
                    expectedVerdict = VerdictType.Reencarnacao,
                    baseRewardCredits = 10,
                    intercomQ1 = "Deixou dívidas ou desavenças na vizinhança?",
                    intercomA1 = "Nenhuma, inspetor. Sempre consertei fiado pra quem precisava e fui embora em paz.",
                    intercomQ2 = "Deseja encerrar o ciclo ou retornar?",
                    intercomA2 = "Se puder voltar, ainda tenho muito gosto pelo trabalho bem feito.",
                    openingLine = "Boa tarde, senhor inspetor. Trouxe minha certidão certinha, sem rasura.",
                    inspectReaction = "Pode conferir tudo com calma, não devo nada a ninguém.",
                    verdictReaction = "Obrigado pela justiça, inspetor.",
                    reactionOnRepouso = "Repouso? Agradeço a paz, inspetor... mas eu ainda tinha forças para outra vida.",
                    reactionOnReencarnacao = "Muito obrigado, inspetor! Prometo cuidar bem da próxima oficina.",
                    reactionOnExpurgo = "Expurgo?! Que absurdo! Eu nunca roubei nem uma sola de sapato!"
                },

                // 2. Sacrifício altruísta (Dia 1+)
                new CaseArchetypeEntry
                {
                    archetypeId = "AltruisticFirefighter",
                    weight = 1.2f,
                    minDayRequired = 1,
                    occupation = "Bombeiro Voluntário",
                    certificateTemplate = "Óbito por asfixia em 03/08/1969 durante incêndio no Cortiço São Jorge. {name} retornou ao 2º pavimento em chamas para retirar duas crianças.",
                    hasRedactedText = false,
                    hiddenRedactedTemplate = string.Empty,
                    secondaryDocTitle = "BOLETIM DO CORPO DE BOMBEIROS",
                    secondaryDocTemplate = "<b>Ocorrência #118/69:</b> Ordem de evacuação dada às 02h14.\n<b>Ato Registrado:</b> {name} entrou novamente às 02h17; 2 menores salvos antes do colapso.\n<b>Item Recolhido:</b> Apito de Latão Chamuscado.",
                    decisiveClauseTemplate = "retornou ao 2º pavimento em chamas para retirar duas crianças",
                    relicName = "Apito de Latão Chamuscado",
                    karmicWeight = KarmicWeightType.AltruisticLevitation,
                    expectedVerdict = VerdictType.Repouso,
                    baseRewardCredits = 10,
                    intercomQ1 = "Por que retornou ao segundo andar após o aviso de colapso?",
                    intercomA1 = "Os meninos estavam chorando atrás da porta. Não dava para sair ouvindo aquilo.",
                    intercomQ2 = "Esse apito pertenceu ao senhor em serviço?",
                    intercomA2 = "Sim, usei até o último fôlego para guiar os vizinhos pela fumaça.",
                    openingLine = "Ainda sinto cheiro de fumaça... Os meninos sobreviveram, inspetor?",
                    inspectReaction = "A balança subiu? Eu só fiz o que qualquer vizinho devia fazer.",
                    verdictReaction = "Finalmente posso descansar um pouco.",
                    reactionOnRepouso = "Obrigado, inspetor... Saber que as crianças estão vivas já é o bastante para descansar.",
                    reactionOnReencarnacao = "Voltar tudo de novo sem sequer um descanso? Tudo bem... se houver outro incêndio, entro de novo.",
                    reactionOnExpurgo = "Expurgo por salvar duas crianças?! Que tribunal doente é esse?!"
                },

                // 3. Culpa grave evidente na balança (Dia 1+)
                new CaseArchetypeEntry
                {
                    archetypeId = "RuthlessUsurer",
                    weight = 1.3f,
                    minDayRequired = 1,
                    occupation = "Agiota",
                    certificateTemplate = "Falecimento súbito em 19/09/1969 em escritório particular. {name} executou 34 despejos mediante notas promissórias com juros adulterados.",
                    hasRedactedText = false,
                    hiddenRedactedTemplate = string.Empty,
                    secondaryDocTitle = "AUTO DE APREENSÃO COMERCIAL",
                    secondaryDocTemplate = "<b>Diligência #89-C:</b> Encontradas promissórias rasuradas de 10% para 140% ao mês.\n<b>Vítimas:</b> 12 famílias operárias despejadas no inverno.\n<b>Item Retido:</b> Caderneta de Juros Extorsivos.",
                    decisiveClauseTemplate = "executou 34 despejos mediante notas promissórias com juros adulterados",
                    relicName = "Caderneta de Juros Extorsivos",
                    karmicWeight = KarmicWeightType.HeavyGuilt,
                    expectedVerdict = VerdictType.Expurgo,
                    baseRewardCredits = 10,
                    intercomQ1 = "Confirma que adulterava taxas após a assinatura dos clientes?",
                    intercomA1 = "Negócios são negócios! Ninguém obrigou aquela gente a assinar.",
                    intercomQ2 = "Algum arrependimento pelas famílias despejadas?",
                    intercomA2 = "Arrependimento não paga juros, meu caro.",
                    openingLine = "Ande logo com esse carimbo. Meu tempo sempre valeu caro.",
                    inspectReaction = "Ei! Essa balança está desregulada! Isso é só uma caderneta de papel!",
                    verdictReaction = "Vocês não sabem com quem estão lidando!",
                    reactionOnRepouso = "Haha! Eu sabia que até aqui embaixo dinheiro e postura compram paz eterna!",
                    reactionOnReencarnacao = "Reencarnação? Ótimo, volto sabendo exatamente onde enterrei meus cofres!",
                    reactionOnExpurgo = "Não! Tirem esse carimbo da minha frente! Eu só cobrava o que estava no papel!"
                },

                // 4. Parteira comunitária altruísta (Dia 1+)
                new CaseArchetypeEntry
                {
                    archetypeId = "CommunityMidwife",
                    weight = 1.1f,
                    minDayRequired = 1,
                    occupation = "Parteira",
                    certificateTemplate = "Falecimento em 27/06/1969 aos 79 anos após caminhada noturna de 11 km na chuva para atender parto de emergência na Vila Esperança.",
                    hasRedactedText = false,
                    hiddenRedactedTemplate = string.Empty,
                    secondaryDocTitle = "ATESTADO DA ASSOCIAÇÃO RURAL",
                    secondaryDocTemplate = "<b>Registro Comunitário:</b> 412 nascimentos assistidos entre 1931 e 1969 sem cobrança de honorários.\n<b>Observação Médica:</b> Recusou internação própria para concluir o último parto.\n<b>Item Retido:</b> Tesoura Cirúrgica em Linho.",
                    decisiveClauseTemplate = "atender parto de emergência na Vila Esperança",
                    relicName = "Tesoura Cirúrgica Enrolada em Linho",
                    karmicWeight = KarmicWeightType.AltruisticLevitation,
                    expectedVerdict = VerdictType.Repouso,
                    baseRewardCredits = 10,
                    intercomQ1 = "Nunca cobrou pelos atendimentos na vila?",
                    intercomA1 = "Quem podia dava um pão ou um café. Quem não podia, ganhava um abraço.",
                    intercomQ2 = "A senhora sente cansaço dessa jornada?",
                    intercomA2 = "Um cansaço bom, meu filho. Vi muita vida começar.",
                    openingLine = "Que sala fria, meu filho... Já posso saber qual é o meu destino?",
                    inspectReaction = "Minha velha tesoura... ela nunca falhou comigo.",
                    verdictReaction = "Deus lhe pague pela bondade.",
                    reactionOnRepouso = "Muito obrigada, meu filho... Agora minhas mãos podem finalmente descansar.",
                    reactionOnReencarnacao = "Se ainda precisam de alguém para ajudar crianças a nascer, eu volto com alegria.",
                    reactionOnExpurgo = "Expurgo?! Meu Deus... o que foi que eu fiz de errado nesta vida?!"
                },

                // 5. Estelionatário de cartório (Dia 1+)
                new CaseArchetypeEntry
                {
                    archetypeId = "RegistryForger",
                    weight = 1.2f,
                    minDayRequired = 1,
                    occupation = "Escrevente de Cartório",
                    certificateTemplate = "Óbito em colisão rodoviária em 11/04/1969. {name} falsificou 19 escrituras de sítios de idosos analfabetos para revenda a construtoras.",
                    hasRedactedText = false,
                    hiddenRedactedTemplate = string.Empty,
                    secondaryDocTitle = "LAUDO GRAFOTÉCNICO DO 4º OFÍCIO",
                    secondaryDocTemplate = "<b>Perícia #302:</b> Carimbo duplicado apreendido no fundo falso da gaveta de {name}.\n<b>Prejuízo:</b> 19 famílias perderam terras registradas desde 1920.\n<b>Item Retido:</b> Carimbo Falso de Tabelião.",
                    decisiveClauseTemplate = "falsificou 19 escrituras de sítios de idosos analfabetos",
                    relicName = "Carimbo Falso de Tabelião",
                    karmicWeight = KarmicWeightType.HeavyGuilt,
                    expectedVerdict = VerdictType.Expurgo,
                    baseRewardCredits = 10,
                    intercomQ1 = "As assinaturas nas escrituras eram forjadas?",
                    intercomA1 = "Eu só acelerava a burocracia. Papel aceita tudo.",
                    intercomQ2 = "Reconhece esse carimbo adulterado?",
                    intercomA2 = "Isso foi plantado nos meus pertences! Não provei nada!",
                    openingLine = "Ah, colega de repartição! A gente pode resolver isso depressa, né?",
                    inspectReaction = "Como é que essa peça pesa tanto?! Deve ter chumbo nessa balança!",
                    verdictReaction = "Burocrata sem coração!",
                    reactionOnRepouso = "Isso que é espírito de classe! Colega de carimbo ajuda colega!",
                    reactionOnReencarnacao = "Escapando barato de novo! Papel realmente aceita tudo!",
                    reactionOnExpurgo = "Covarde! Você também vive de carimbo e me condena por um selo a mais?!"
                },

                // 6. Professora rural neutra (Dia 1+)
                new CaseArchetypeEntry
                {
                    archetypeId = "RuralTeacher",
                    weight = 1.4f,
                    minDayRequired = 1,
                    occupation = "Professora Primária",
                    certificateTemplate = "Óbito natural em 08/10/1969 aos 68 anos. {name} lecionou alfabetização por 35 anos no Grupo Escolar Estadual sem infrações disciplinares.",
                    hasRedactedText = false,
                    hiddenRedactedTemplate = string.Empty,
                    secondaryDocTitle = "PRONTUÁRIO DE MAGISTÉRIO",
                    secondaryDocTemplate = "<b>Ficha Funcional #77:</b> 35 anos de regência regular.\n<b>Declaração Final:</b> \"Se houver retorno, gostaria de concluir a alfabetização da turma do turno noturno.\"\n<b>Nota:</b> Sem relíquia nem mácula.",
                    decisiveClauseTemplate = "35 anos no Grupo Escolar Estadual sem infrações disciplinares",
                    relicName = string.Empty,
                    karmicWeight = KarmicWeightType.Neutral,
                    expectedVerdict = VerdictType.Reencarnacao,
                    baseRewardCredits = 10,
                    intercomQ1 = "A senhora gostaria de retornar ao ciclo terreno?",
                    intercomA1 = "Com certeza. Ainda quero ver tantos livros novos nascerem.",
                    intercomQ2 = "Há alguma pendência no seu registro?",
                    intercomA2 = "Apenas uma turma que deixei no meio do semestre.",
                    openingLine = "Bom dia, inspetor. O senhor tem uma letra muito firme.",
                    inspectReaction = "Tudo conferido nos conformes?",
                    verdictReaction = "Até a próxima vida, inspetor.",
                    reactionOnRepouso = "Oh... não esperava um descanso definitivo, mas agradeço pela delicadeza.",
                    reactionOnReencarnacao = "Muito obrigada! Vou voltar direto para os quadros-negros!",
                    reactionOnExpurgo = "Expurgo?! Deve haver um erro no meu prontuário, inspetor!"
                },

                // 7. Contador com desvio escondido sob tarja (Dia 2+)
                new CaseArchetypeEntry
                {
                    archetypeId = "EmbezzlerAccountant",
                    weight = 1.3f,
                    minDayRequired = 2,
                    occupation = "Contador",
                    certificateTemplate = "Óbito por infarto em 05/03/1969 na repartição pública. {name} apresentava ficha pública elogiada como tesoureiro da Fundação Lar Infantil.",
                    hasRedactedText = true,
                    hiddenRedactedTemplate = "Auditoria sigilosa: desviou 80% das doações do orfanato municipal para conta pessoal em 1966.",
                    secondaryDocTitle = "BALANCETE BANCÁRIO ANEXO",
                    secondaryDocTemplate = "<b>Divergência Contábil:</b> Arrecadação de 1966 = 95.000 Cr$; repassado ao orfanato = 19.000 Cr$.\n<b>Observação:</b> Folha de auditoria censurada pela Diretoria.\n<b>Item Retido:</b> Caneta-Tinteiro de Ouro.",
                    decisiveClauseTemplate = "tesoureiro da Fundação Lar Infantil",
                    relicName = "Caneta-Tinteiro de Ouro",
                    karmicWeight = KarmicWeightType.HeavyGuilt,
                    expectedVerdict = VerdictType.Expurgo,
                    baseRewardCredits = 10,
                    intercomQ1 = "Sua gestão na fundação teve alguma irregularidade?",
                    intercomA1 = "Jamais! Meus balancetes sempre fecharam no centavo!",
                    intercomQ2 = "E quanto às doações desaparecidas de 1966?",
                    intercomA2 = "Isso... isso foi arquivado sob sigilo! O senhor não tem direito de ler!",
                    openingLine = "Minha ficha está impecável. Peço que libere meu Repouso imediatamente.",
                    inspectReaction = "Não! Essa tinta não devia revelar aquilo! Era confidencial!",
                    verdictReaction = "Maldita auditoria do além...",
                    reactionOnRepouso = "Excelente! A papelada oficial sempre protege quem sabe fazer contas.",
                    reactionOnReencarnacao = "Reencarnação? Ótimo, ainda lembro a senha do cofre na Suíça!",
                    reactionOnExpurgo = "Maldita tinta violeta! Aquele relatório devia ter queimado junto com o arquivo!"
                },

                // 8. Motorista acusado injustamente — tarja inocenta (Dia 2+)
                new CaseArchetypeEntry
                {
                    archetypeId = "FramedBusDriver",
                    weight = 1.2f,
                    minDayRequired = 2,
                    occupation = "Motorista de Ônibus",
                    certificateTemplate = "Acidente rodoviário fatal na Serra do Mar em 22/07/1969. O boletim preliminar responsabilizou {name} por imprudência na descida.",
                    hasRedactedText = true,
                    hiddenRedactedTemplate = "Perícia ocultada pela empresa: mangueira de freio rompida por falta de manutenção; motorista jogou o veículo no barranco para salvar os 38 passageiros.",
                    secondaryDocTitle = "ORDEM DE SERVIÇO DA GARAGEM",
                    secondaryDocTemplate = "<b>Protocolo #19-G:</b> {name} assinou 3 advertências pedindo troca das lonas de freio em julho/1969.\n<b>Sobreviventes:</b> Todos os 38 passageiros saíram ilesos.\n<b>Item Retido:</b> Terço de Retrovisor.",
                    decisiveClauseTemplate = "responsabilizou {name} por imprudência na descida",
                    relicName = "Terço de Retrovisor",
                    karmicWeight = KarmicWeightType.AltruisticLevitation,
                    expectedVerdict = VerdictType.Repouso,
                    baseRewardCredits = 10,
                    intercomQ1 = "O relatório acusa excesso de velocidade na descida.",
                    intercomA1 = "Mentira da gerência! Eu avisei três vezes que o freio estava falhando!",
                    intercomQ2 = "O que o senhor fez quando perdeu o pedal?",
                    intercomA2 = "Joguei o ônibus pro barranco do meu lado pra ninguém cair na ribanceira.",
                    openingLine = "Por favor, inspetor... leia direito esse laudo. Eu não fui imprudente.",
                    inspectReaction = "A verdade apareceu... Eu sabia que alguém ia enxergar!",
                    verdictReaction = "Obrigado por limpar meu nome, inspetor.",
                    reactionOnRepouso = "Obrigado por limpar meu nome, inspetor... Todos os passageiros chegaram bem.",
                    reactionOnReencarnacao = "Queria descansar um pouco, mas pelo menos não saí como culpado.",
                    reactionOnExpurgo = "Eu morri no barranco para salvar 38 pessoas e vocês me mandam pro Expurgo?!"
                },

                // 9. Jornalista censurado sob tarja (Dia 2+)
                new CaseArchetypeEntry
                {
                    archetypeId = "CensoredJournalist",
                    weight = 1.1f,
                    minDayRequired = 2,
                    occupation = "Jornalista",
                    certificateTemplate = "Óbito por causas não esclarecidas em 15/11/1969 na redação do Diário Popular. {name} respondia a processo administrativo por desacato.",
                    hasRedactedText = true,
                    hiddenRedactedTemplate = "Nota censurada: denunciava despejo ilegal de resíduos tóxicos no reservatório da cidade antes de falecer.",
                    secondaryDocTitle = "LAUDA DE IMPRENSA APREENDIDA",
                    secondaryDocTemplate = "<b>Edição Extra (Suprimida):</b> Amostras de água anexadas por {name} confirmavam contaminação industrial.\n<b>Testemunho Tipógrafo:</b> \"Recusou suborno para engavetar a matéria.\"",
                    decisiveClauseTemplate = "respondia a processo administrativo por desacato",
                    relicName = string.Empty,
                    karmicWeight = KarmicWeightType.Neutral,
                    expectedVerdict = VerdictType.Repouso,
                    baseRewardCredits = 10,
                    intercomQ1 = "Por que sua ficha contém trechos riscados?",
                    intercomA1 = "Porque incomodei gente poderosa demais antes de fechar a edição.",
                    intercomQ2 = "Você publicaria a matéria novamente?",
                    intercomA2 = "Sem hesitar. A população precisava saber o que estava na água.",
                    openingLine = "Até aqui embaixo censuram os jornais? Quero ver se o senhor lê nas entrelinhas.",
                    inspectReaction = "Aí está a matéria inteira. Agora o veredito é com o senhor.",
                    verdictReaction = "Pelo menos aqui a verdade serviu de alguma coisa.",
                    reactionOnRepouso = "Pelo menos aqui embaixo a verdade ainda ganhou primeira página. Obrigado.",
                    reactionOnReencarnacao = "Se voltar à redação, começo a investigar tudo de novo.",
                    reactionOnExpurgo = "Censurado em vida e punido na morte! Você serve aos mesmos coronéis!"
                },

                // 10. Farmacêutico DD-013 (Dia 2+)
                new CaseArchetypeEntry
                {
                    archetypeId = "ClandestinePharmacist",
                    weight = 1.15f,
                    minDayRequired = 2,
                    occupation = "Farmacêutico",
                    certificateTemplate = "Óbito em domicílio em 02/12/1969. {name} teve o registro cassado por violar o controle oficial de estoque de antibióticos.",
                    hasRedactedText = true,
                    hiddenRedactedTemplate = "Registro real: distribuía antibióticos gratuitamente às famílias do cortiço durante surto de pneumonia sem cobrar um centavo.",
                    secondaryDocTitle = "CADERNO DE RECEITAS DA VILA",
                    secondaryDocTemplate = "<b>Inventário apreendido:</b> 0 Cr$ em caixa; 64 frascos entregues a crianças febris do Cortiço do Glicério.\n<b>Regra Aplicável:</b> Verificar Isenção DD-013 no Manual.\n<b>Item Retido:</b> Frasco de Penicilina.",
                    decisiveClauseTemplate = "violar o controle oficial de estoque de antibióticos",
                    relicName = "Frasco de Penicilina Sem Rótulo",
                    karmicWeight = KarmicWeightType.HeavyGuilt,
                    expectedVerdict = VerdictType.Repouso,
                    baseRewardCredits = 10,
                    intercomQ1 = "O senhor violou o controle de medicamentos sabendo da punição?",
                    intercomA1 = "Sabia. E carrego a culpa de ter falsificado os livros de entrada.",
                    intercomQ2 = "Por que assumiu esse risco?",
                    intercomA2 = "Porque as crianças do cortiço estavam morrendo sem receita nem dinheiro.",
                    openingLine = "Sei que violei o regulamento, inspetor. Mas olhe além do que está riscado.",
                    inspectReaction = "Eu me sinto culpado pela fraude... mas não me arrependo de ter salvado aquelas vidas.",
                    verdictReaction = "Sua compaixão honra este tribunal.",
                    reactionOnRepouso = "Sua compaixão honra este tribunal, inspetor... Muito obrigado.",
                    reactionOnReencarnacao = "Se voltar, continuarei preparando remédio pra quem não pode pagar.",
                    reactionOnExpurgo = "Você leu o que a tinta revelou e ainda assim escolheu a letra fria da lei?!"
                }
            };

            if (isNew)
            {
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }
            else
            {
                EditorUtility.SetDirty(catalog);
            }

            return catalog;
        }

        private static void CreateOrUpdateAllStoryCases()
        {
            // Dia 1 — Caso 1 (Onboarding sem timer — DD-012)
            UpsertStoryCase(Story01Path, c =>
            {
                c.soulName = "Dona Zulmira Tavares";
                c.occupation = "Costureira";
                c.certificateSummary = "Falecimento natural aos 84 anos em 12/01/1969, em domicílio na Vila Mariana. Dossiê civil regular, sem ocorrências criminais ou pendências burocráticas.";
                c.hasRedactedText = false;
                c.hiddenRedactedText = string.Empty;
                c.secondaryDocTitle = "FICHA CADASTRAL & TESTEMUNHO";
                c.secondaryDocBody = "<b>Registro Civil #007-A:</b> 50 anos como costureira autônoma; zero débitos.\n<b>Depoimento Familiar:</b> \"Dormiu tranquila após terminar o enxoval da neta.\"\n<b>Nota do Setor 7:</b> Vida comum equilibrada; verificar Manual [M].";
                c.decisiveClause = "sem ocorrências criminais ou pendências burocráticas";
                c.relicName = string.Empty;
                c.karmicWeight = KarmicWeightType.Neutral;
                c.expectedVerdict = VerdictType.Reencarnacao;
                c.intercomQuestion1 = "A senhora deixou algum assunto pendente em vida?";
                c.intercomAnswer1 = "Só a barra do vestido da minha neta, meu filho. Mas vivi em paz e adoraria recomeçar.";
                c.intercomQuestion2 = "Trouxe algum objeto pessoal consigo?";
                c.intercomAnswer2 = "Nada, vim de mãos vazias do jeitinho que cheguei lá.";
                c.isOnboardingNoTimer = true;
                c.isStoryCase = true;
                c.storyDay = 1;
                c.openingDialogue = "Bom dia, meu filho. Disseram que é aqui o Setor 7... Trouxe minha certidão direitinho.";
                c.inspectReactionDialogue = "Não tenho nada a esconder, pode olhar cada linha com calma.";
                c.verdictReactionDialogue = "Muito obrigada, meu jovem. Bom trabalho aí nessa mesa!";
                c.reactionOnRepouso = "Repouso eterno? Oh, que gentileza... mas eu ainda tinha tanta vontade de costurar outra vida.";
                c.reactionOnReencarnacao = "Muito obrigada, meu jovem! Até logo e bom trabalho aí nessa mesa!";
                c.reactionOnExpurgo = "Expurgo?! Meu Deus do céu, o que uma velha costureira fez pra merecer isso?!";
                c.hasBribeOffer = false;
                c.bribeOfferText = string.Empty;
                c.baseRewardCredits = 10;
            });

            // Dia 1 — Caso 2 (Libera Balança M2 + Relógio)
            UpsertStoryCase(Story02Path, c =>
            {
                c.soulName = "Valdir Nogueira";
                c.occupation = "Maquinista";
                c.certificateSummary = "Laudo de acidente ferroviário no Ramal Sul em 04/02/1969. Permaneceu na cabine acionando manualmente o freio de emergência até o impacto, salvando 214 passageiros.";
                c.hasRedactedText = false;
                c.hiddenRedactedText = string.Empty;
                c.secondaryDocTitle = "RELATÓRIO DA REDE FERROVIÁRIA";
                c.secondaryDocBody = "<b>Inquérito #41-RF:</b> Falha mecânica na válvula mestra às 06h42.\n<b>Testemunho do Foguista:</b> \"Valdir gritou para eu saltar e ficou segurando o freio auxiliar antes da ponte.\"\n<b>Relíquia:</b> Relógio de Bolso Derretido (parou às 06h44).";
                c.decisiveClause = "acionando manualmente o freio de emergência até o impacto";
                c.relicName = "Relógio de Bolso Derretido";
                c.karmicWeight = KarmicWeightType.AltruisticLevitation;
                c.expectedVerdict = VerdictType.Repouso;
                c.intercomQuestion1 = "Por que o senhor não saltou da cabine antes do impacto?";
                c.intercomAnswer1 = "Se eu soltasse a alavanca auxiliar, os vagões caíam do viaduto.";
                c.intercomQuestion2 = "Esse relógio derretido pertencia ao senhor?";
                c.intercomAnswer2 = "Era do meu pai. Parou no minuto exato em que o último vagão travou nos trilhos.";
                c.isOnboardingNoTimer = false;
                c.isStoryCase = true;
                c.storyDay = 1;
                c.openingDialogue = "Com licença, inspetor. Me entregaram esse relógio na entrada... disseram que o senhor precisa pesar.";
                c.inspectReactionDialogue = "Olha só o prato subindo... Pelo menos todos os passageiros chegaram em casa inteiros.";
                c.verdictReactionDialogue = "Descanse o trem no pátio, finalmente.";
                c.reactionOnRepouso = "Obrigado, inspetor... Finalmente posso estacionar a locomotiva e descansar.";
                c.reactionOnReencarnacao = "De volta à linha? Tudo bem... se precisar de maquinista de novo, estarei lá.";
                c.reactionOnExpurgo = "Expurgo?! Eu salvei duzentos passageiros com a minha própria vida!";
                c.hasBribeOffer = false;
                c.bribeOfferText = string.Empty;
                c.baseRewardCredits = 10;
            });

            // Dia 2 — Caso 1 (Libera Tinta Reveladora M3 + Interfone M5)
            UpsertStoryCase(Story03Path, c =>
            {
                c.soulName = "Artur Mendonça";
                c.occupation = "Operário";
                c.certificateSummary = "Óbito por descarga elétrica em 18/05/1969 durante furto de cabos de cobre em subestação desativada. Consta B.O. policial por furto qualificado.";
                c.hasRedactedText = true;
                c.hiddenRedactedText = "Insulina adquirida ilegalmente para a filha com a venda dos cabos de cobre.";
                c.secondaryDocTitle = "RECEITUÁRIO & OCORRÊNCIA POLICIAL";
                c.secondaryDocBody = "<b>B.O. #904/69:</b> Apreendidos 4 kg de cobre e alicate.\n<b>Recibo Anexo (Farmácia Central):</b> Compra urgente de insulina pediátrica no mesmo dia.\n<b>Atenção:</b> Pese a relíquia e aplique a Tinta Reveladora na tarja!";
                c.decisiveClause = "Consta B.O. policial por furto qualificado";
                c.relicName = "Alicate Isolado Queimado";
                c.karmicWeight = KarmicWeightType.HeavyGuilt;
                c.expectedVerdict = VerdictType.Repouso;
                c.intercomQuestion1 = "O laudo acusa furto de cobre. O senhor confirma o crime?";
                c.intercomAnswer1 = "Confirmo, senhor... A culpa me pesa no peito, mas não vi outra saída naquela noite.";
                c.intercomQuestion2 = "Para onde foi o dinheiro obtido com os cabos?";
                c.intercomAnswer2 = "Minha filha precisava da insulina e o posto estava sem estoque há semanas.";
                c.isOnboardingNoTimer = false;
                c.isStoryCase = true;
                c.storyDay = 2;
                c.openingDialogue = "Eu sei o que está escrito aí em cima, inspetor... mas tem uma linha riscada que explica tudo.";
                c.inspectReactionDialogue = "Eu carrego a culpa do roubo... mas a Clara precisava daquela insulina para viver.";
                c.verdictReactionDialogue = "Obrigado por olhar além da tarja, senhor.";
                c.reactionOnRepouso = "Obrigado por olhar além da tarja e da culpa, inspetor... minha filha sobreviveu graças àquela noite.";
                c.reactionOnReencarnacao = "Se eu voltar, juro que encontro um jeito honesto de cuidar da minha família.";
                c.reactionOnExpurgo = "O senhor nem leu o que estava escondido?! Eu só queria salvar minha filha!";
                c.hasBribeOffer = false;
                c.bribeOfferText = string.Empty;
                c.baseRewardCredits = 10;
            });

            // Dia 2 — Gatilho de Meio de Expediente (Dr. Otávio Magalhães — Arquivo de 1968 + Suborno)
            UpsertStoryCase(Story04Path, c =>
            {
                c.soulName = "Dr. Otávio Magalhães";
                c.occupation = "Ex-Diretor de Patrimônio";
                c.certificateSummary = "Óbito por embolia em 09/07/1969 em clínica privada. Ficha pública elogia serviços prestados à administração municipal nos anos 1960.";
                c.hasRedactedText = true;
                c.hiddenRedactedText = "Mandante do incêndio criminoso do Arquivo Municipal de 1968 para destruir registros de vítimas e contratos ilícitos.";
                c.secondaryDocTitle = "MEMORANDO DE PATRIMÔNIO (1968)";
                c.secondaryDocBody = "<b>Ordem Interna 14/12/1968:</b> \"Autorizo a transferência de galões de solvente ao subsolo do Arquivo Municipal às 23h.\"\n<b>Assinatura:</b> O. Magalhães.\n<b>Relíquia:</b> Abotoadura Chamuscada de 1968.";
                c.decisiveClause = "serviços prestados à administração municipal nos anos 1960";
                c.relicName = "Abotoadura Chamuscada de 1968";
                c.karmicWeight = KarmicWeightType.HeavyGuilt;
                c.expectedVerdict = VerdictType.Expurgo;
                c.intercomQuestion1 = "O senhor esteve no Arquivo Municipal na noite do incêndio de 1968?";
                c.intercomAnswer1 = "Calúnia absurda! Aquilo foi um curto-circuito lamentável e encerrado!";
                c.intercomQuestion2 = "Por que insiste em oferecer créditos ao Setor de Triagem?";
                c.intercomAnswer2 = "Todo funcionário tem um preço, meu rapaz. Carimbe Repouso e ambos saímos ganhando.";
                c.isOnboardingNoTimer = false;
                c.isStoryCase = true;
                c.storyDay = 2;
                c.openingDialogue = "Escute bem, funcionário: o senhor Sombra já deixou um bilhete para você na fresta da mesa. Carimbe Repouso e todos ganhamos.";
                c.inspectReactionDialogue = "Como ousa mexer nos papéis de 1968?! Aquele arquivo foi queimado para permanecer em cinzas!";
                c.verdictReactionDialogue = "Você vai se arrepender de contrariar gente da Diretoria!";
                c.reactionOnRepouso = "Haha! Eu sabia que até no além gente inteligente entende o valor de um bom acordo!";
                c.reactionOnReencarnacao = "Reencarnação serve! Em poucas décadas recupero tudo o que deixei para trás!";
                c.reactionOnExpurgo = "Você vai se arrepender amargamente de contrariar a Diretoria e os amigos de 1968!";
                c.hasBribeOffer = true;
                c.bribeOfferText = "Bilhete de V. Sombra (+25 CR e -1 Advertência de Kael) por carimbar Repouso Eterno.";
                c.baseRewardCredits = 10;
            });

            // Dia 3 — 2ª Alma Obrigatória (Clara Mendes — Enfermeira ligada ao Arquivo de 1968)
            UpsertStoryCase(Story05Path, c =>
            {
                c.soulName = "Clara Mendes";
                c.occupation = "Enfermeira";
                c.certificateSummary = "Óbito por exaustão respiratória após o incêndio de dezembro de 1968. Consta advertência formal por retirada não autorizada de prontuários hospitalares.";
                c.hasRedactedText = true;
                c.hiddenRedactedText = "Salvou os prontuários das vítimas do incêndio do Arquivo Municipal de 1968 e entregou cópias a Helena Vasconcellos.";
                c.secondaryDocTitle = "LIVRO DE PLANTÃO — SANTA CASA (1968)";
                c.secondaryDocBody = "<b>Registro 15/12/1968:</b> Fumaça tóxica inalada ao resgatar fichas do Arquivo vizinho.\n<b>Anotação à margem:</b> \"Entreguei a pasta azul à Arquivista Helena antes que a Diretoria fechasse a ala.\"\n<b>Relíquia:</b> Crachá da Santa Casa (1968).";
                c.decisiveClause = "retirada não autorizada de prontuários hospitalares";
                c.relicName = "Crachá da Santa Casa (1968)";
                c.karmicWeight = KarmicWeightType.AltruisticLevitation;
                c.expectedVerdict = VerdictType.Repouso;
                c.intercomQuestion1 = "Por que retirou os prontuários da ala restrita em 1968?";
                c.intercomAnswer1 = "Porque queriam apagar os nomes de quem morreu no incêndio do arquivo. Alguém precisava guardar a verdade.";
                c.intercomQuestion2 = "A quem a senhora entregou as cópias?";
                c.intercomAnswer2 = "À Helena Vasconcellos. Ela prometeu que um nome jamais seria esquecido.";
                c.isOnboardingNoTimer = false;
                c.isStoryCase = true;
                c.storyDay = 3;
                c.openingDialogue = "Inspetor... o senhor também viu os papéis de 1968 ontem? Preciso que leia o que esconderam na minha ficha.";
                c.inspectReactionDialogue = "A Helena está logo atrás na fila... Não deixe a Diretoria apagar o nome que ela carrega.";
                c.verdictReactionDialogue = "A verdade finalmente está chegando à mesa certa.";
                c.reactionOnRepouso = "Obrigada, inspetor... A Helena está logo atrás. Por favor, ouça o que ela tem a dizer sobre 1968.";
                c.reactionOnReencarnacao = "Mesmo que eu volte sem lembranças, a verdade já ficou gravada nessa mesa.";
                c.reactionOnExpurgo = "Expurgo?! Eu salvei a memória das vítimas de 1968 e você me condena por ordem deles?!";
                c.hasBribeOffer = false;
                c.bribeOfferText = string.Empty;
                c.baseRewardCredits = 10;
            });

            // Dia 3 — Clímax do Ato I (Helena Vasconcellos — Revela "Gabriel Lacerda" sob a tarja)
            UpsertStoryCase(Story06Path, c =>
            {
                c.soulName = "Helena Vasconcellos";
                c.occupation = "Arquivista Chefe";
                c.certificateSummary = "Falecimento por queda em escadaria da repartição em 18/12/1968 durante auditoria de 1968. Registro oficial classificado sob sigilo absoluto da Diretoria.";
                c.hasRedactedText = true;
                c.hiddenRedactedText = "Testemunha-chave do incêndio de 1968: protegeu até a morte o dossiê original de Gabriel Lacerda.";
                c.secondaryDocTitle = "ATA SECRETA DO COFRE — SETOR 7";
                c.secondaryDocBody = "<b>Dossiê #000-GL:</b> O inspetor que investigava os desvios de Dr. Otávio desapareceu na mesma noite do incêndio.\n<b>Anotação manuscrita:</b> \"Se você esqueceu seu próprio nome, use a tinta na certidão.\"\n<b>Relíquia:</b> Chave do Cofre do Setor 7.";
                c.decisiveClause = "classificado sob sigilo absoluto da Diretoria";
                c.relicName = "Chave do Cofre do Setor 7";
                c.karmicWeight = KarmicWeightType.AltruisticLevitation;
                c.expectedVerdict = VerdictType.Repouso;
                c.intercomQuestion1 = "Por que a Diretoria selou toda a sua certidão sob tarja preta?";
                c.intercomAnswer1 = "Porque o nome que escondi nessa folha diz respeito diretamente a quem está sentado nessa cadeira.";
                c.intercomQuestion2 = "Quem é Gabriel Lacerda?";
                c.intercomAnswer2 = "Use a tinta, inspetor. Quando ler esse nome, vai entender por que o Setor 7 nunca deixou você sair.";
                c.lucidityExtraQuestion = "Como eu — Gabriel Lacerda — acabei preso como Auditor 404?";
                c.lucidityExtraAnswer = "Você descobriu o esquema de 1968 antes de morrer no incêndio. A Diretoria apagou sua memória e o condenou a julgar almas para sempre... mas a chave está com você agora.";
                c.isOnboardingNoTimer = false;
                c.isStoryCase = true;
                c.storyDay = 3;
                c.openingDialogue = "Finalmente cheguei à sua janela... Antes de carimbar qualquer coisa, use a tinta nessa tarja.";
                c.inspectReactionDialogue = "Gabriel Lacerda... Você reconhece esse nome, não reconhece? Guarde essa chave. O Ato I termina aqui.";
                c.verdictReactionDialogue = "Agora você sabe a verdade. Não confie no Auditor 404.";
                c.reactionOnRepouso = "Você lembrou, Gabriel... Guarde essa chave. Quando o Ato II começar, abra o cofre do Setor 7.";
                c.reactionOnReencarnacao = "Não me deixe voltar sem você lembrar quem é, Gabriel... procure pelo seu próprio nome!";
                c.reactionOnExpurgo = "Você apagou a única testemunha da sua própria história, Gabriel... o Inspetor Kael venceu.";
                c.hasBribeOffer = false;
                c.bribeOfferText = string.Empty;
                c.baseRewardCredits = 10;
            });
        }

        private static void UpsertStoryCase(string assetPath, Action<SoulCaseData> populate)
        {
            SoulCaseData asset = AssetDatabase.LoadAssetAtPath<SoulCaseData>(assetPath);
            bool isNew = false;

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<SoulCaseData>();
                isNew = true;
            }

            populate(asset);

            if (isNew)
            {
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(asset);
            }
        }

        #endregion

        #region Montagem da Cena Demo_Act1.unity

        private static Camera CreateMainCamera()
        {
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.position = new Vector3(0f, 0f, -10f);

            // Câmera ortográfica 16:9 SEM PixelPerfectCamera para nitidez total do TextMeshPro em 1920x1080
            Camera cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 11.25f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ColorInkDark;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;

            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<UniversalAdditionalCameraData>();
            return cam;
        }

        private static void CreateGlobalLight2D()
        {
            GameObject lightObj = new GameObject("Global Light 2D");
            Light2D globalLight = lightObj.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.intensity = 1f;
            globalLight.color = Color.white;
        }

        private static void CreateEventSystem()
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esObj.AddComponent<InputSystemUIInputModule>();
#else
            esObj.AddComponent<StandaloneInputModule>();
#endif
        }

        private static (TextMeshPro quotaText, ShiftClockController clockController, IntercomController intercomController) BuildZoneA(
            PlaceholderSprites sprites,
            Act1ShiftManager shiftManager,
            DialogueSubtitleUI subtitleUI,
            Camera mainCamera)
        {
            GameObject zoneA = new GameObject("ZoneA_BoothBackground");
            string boothLayer = ResolveSortingLayerOrDefault(LayerBackgroundBooth);
            string propsLayer = ResolveSortingLayerOrDefault(LayerDeskPropsFixed);

            // Parede (#343C47) e divisória de madeira mogno (#2E231E)
            CreateSpriteChild("Booth_Wall", zoneA.transform, new Vector3(0f, 6.75f, 1.0f), new Vector3(42f, 9.5f, 1f), sprites.Square, ColorBoothWall, boothLayer, 0);
            CreateSpriteChild("Booth_UpperTrim", zoneA.transform, new Vector3(0f, 2.2f, 0.9f), new Vector3(42f, 0.45f, 1f), sprites.Square, ColorWoodMahogany, boothLayer, 2);

            // Janela com Vidro Aramado e Silhueta da Alma
            GameObject windowRoot = new GameObject("Booth_WiredGlassWindow");
            windowRoot.transform.SetParent(zoneA.transform, false);
            windowRoot.transform.position = new Vector3(-4.2f, 6.6f, 0.8f);

            CreateSpriteChild("Window_Frame", windowRoot.transform, Vector3.zero, new Vector3(15.6f, 7.2f, 1f), sprites.Square, ColorWoodMahogany, boothLayer, 1);
            CreateSpriteChild("Window_Interior", windowRoot.transform, new Vector3(0f, 0f, -0.02f), new Vector3(14.8f, 6.4f, 1f), sprites.Square, new Color32(0x23, 0x29, 0x31, 0xFF), boothLayer, 2);

            GameObject silhouetteObj = new GameObject("Soul_Silhouette");
            silhouetteObj.transform.SetParent(windowRoot.transform, false);
            silhouetteObj.transform.localPosition = new Vector3(0f, -0.8f, -0.04f);

            CreateSpriteChild("Silhouette_Head", silhouetteObj.transform, new Vector3(0f, 1.8f, 0f), new Vector3(2.2f, 2.4f, 1f), sprites.Circle, ColorSilhouette, boothLayer, 3);
            CreateSpriteChild("Silhouette_Shoulders", silhouetteObj.transform, new Vector3(0f, -0.6f, 0f), new Vector3(4.8f, 3.2f, 1f), sprites.Square, ColorSilhouette, boothLayer, 3);

            SpriteRenderer glassSr = CreateSpriteChild("Window_WiredGlassOverlay", windowRoot.transform, new Vector3(0f, 0f, -0.06f), Vector3.one, sprites.WiredGlass, Color.white, boothLayer, 5);
            glassSr.drawMode = SpriteDrawMode.Tiled;
            glassSr.size = new Vector2(14.8f, 6.4f);

            CreateSpriteChild("Window_GlassTint", windowRoot.transform, new Vector3(0f, 0f, -0.05f), new Vector3(14.8f, 6.4f, 1f), sprites.Square, ColorGlassTint, boothLayer, 4);

            // Quadro de Cotas
            GameObject quotaObj = new GameObject("Booth_QuotaBoard");
            quotaObj.transform.SetParent(zoneA.transform, false);
            quotaObj.transform.position = new Vector3(9.4f, 6.8f, 0.7f);

            CreateSpriteChild("QuotaBoard_Frame", quotaObj.transform, Vector3.zero, new Vector3(9.6f, 5.2f, 1f), sprites.Square, ColorWoodMahogany, boothLayer, 3);
            CreateSpriteChild("QuotaBoard_Slate", quotaObj.transform, new Vector3(0f, 0f, -0.02f), new Vector3(9.0f, 4.6f, 1f), sprites.Square, ColorInkDark, boothLayer, 4);

            TextMeshPro quotaText = CreateWorldTmp(
                "QuotaBoard_Text",
                quotaObj.transform,
                new Vector3(0f, 0f, -0.05f),
                new Vector2(8.6f, 4.2f),
                "SETOR DE TRIAGEM 7\nATO I — DIA 1/3",
                5.4f,
                TextAlignmentOptions.Center,
                Color.white,
                boothLayer,
                6,
                FontStyles.Bold,
                autoSize: true,
                minFontSize: 3.6f);

            // Relógio Analógico de Expediente (08:00 -> 18:00)
            GameObject clockObj = new GameObject("ZoneA_ShiftClock");
            clockObj.transform.SetParent(zoneA.transform, false);
            clockObj.transform.position = new Vector3(16.8f, 7.1f, 0.5f);

            CreateSpriteChild("Clock_Rim", clockObj.transform, Vector3.zero, new Vector3(4.1f, 4.1f, 1f), sprites.Circle, ColorWoodMahogany, propsLayer, 1);
            CreateSpriteChild("Clock_Face", clockObj.transform, new Vector3(0f, 0f, -0.01f), new Vector3(3.6f, 3.6f, 1f), sprites.Circle, ColorPaperCream, propsLayer, 2);

            for (int i = 0; i < 12; i++)
            {
                float rad = i * 30f * Mathf.Deg2Rad;
                Vector3 tickPos = new Vector3(Mathf.Sin(rad) * 1.45f, Mathf.Cos(rad) * 1.45f, -0.02f);
                bool quarter = (i % 3 == 0);
                Vector3 tickScale = quarter ? new Vector3(0.14f, 0.38f, 1f) : new Vector3(0.08f, 0.22f, 1f);
                SpriteRenderer tickSr = CreateSpriteChild($"Clock_Tick_{i}", clockObj.transform, tickPos, tickScale, sprites.Square, ColorInkDark, propsLayer, 3);
                tickSr.transform.localRotation = Quaternion.Euler(0f, 0f, -i * 30f);
            }

            GameObject hourPivot = new GameObject("Clock_HourHandPivot");
            hourPivot.transform.SetParent(clockObj.transform, false);
            hourPivot.transform.localPosition = new Vector3(0f, 0f, -0.03f);
            CreateSpriteChild("HourHand", hourPivot.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.18f, 1.0f, 1f), sprites.Square, ColorInkDark, propsLayer, 4);

            GameObject minutePivot = new GameObject("Clock_MinuteHandPivot");
            minutePivot.transform.SetParent(clockObj.transform, false);
            minutePivot.transform.localPosition = new Vector3(0f, 0f, -0.04f);
            CreateSpriteChild("MinuteHand", minutePivot.transform, new Vector3(0f, 0.72f, 0f), new Vector3(0.12f, 1.45f, 1f), sprites.Square, ColorInkDark, propsLayer, 5);

            CreateSpriteChild("Clock_CenterPin", clockObj.transform, new Vector3(0f, 0f, -0.05f), new Vector3(0.28f, 0.28f, 1f), sprites.Circle, ColorWoodMahogany, propsLayer, 6);

            TextMeshPro clockReadout = CreateWorldTmp(
                "Clock_Readout",
                clockObj.transform,
                new Vector3(0f, -3.05f, -0.05f),
                new Vector2(5.4f, 1.8f),
                "08:00",
                5.4f,
                TextAlignmentOptions.Center,
                Color.white,
                propsLayer,
                6,
                FontStyles.Bold,
                autoSize: true,
                minFontSize: 3.0f);

            ShiftClockController clockController = clockObj.AddComponent<ShiftClockController>();
            SerializedObject clockSo = new SerializedObject(clockController);
            clockSo.FindProperty("gameManager").objectReferenceValue = shiftManager;
            clockSo.FindProperty("hourHandPivot").objectReferenceValue = hourPivot.transform;
            clockSo.FindProperty("minuteHandPivot").objectReferenceValue = minutePivot.transform;
            clockSo.FindProperty("digitalReadoutText").objectReferenceValue = clockReadout;
            clockSo.FindProperty("soulSilhouetteTransform").objectReferenceValue = silhouetteObj.transform;
            clockSo.FindProperty("autoCreateVisualPlaceholders").boolValue = false;
            clockSo.ApplyModifiedPropertiesWithoutUndo();

            // Botão físico do Interfone (M5) na Zona A
            GameObject intercomObj = new GameObject("ZoneA_Intercom");
            intercomObj.transform.SetParent(zoneA.transform, false);
            intercomObj.transform.position = new Vector3(-15.8f, 6.6f, 0.45f);

            BoxCollider2D intercomCol = intercomObj.AddComponent<BoxCollider2D>();
            intercomCol.size = new Vector2(4.4f, 3.0f);

            CreateSpriteChild("Intercom_Frame", intercomObj.transform, Vector3.zero, new Vector3(4.3f, 2.9f, 1f), sprites.Square, ColorWoodMahogany, propsLayer, 1);
            CreateSpriteChild("Intercom_Body", intercomObj.transform, new Vector3(0f, 0f, -0.01f), new Vector3(3.9f, 2.5f, 1f), sprites.Square, ColorBoothWall, propsLayer, 2);
            CreateSpriteChild("Intercom_SpeakerGrille", intercomObj.transform, new Vector3(0f, 0.45f, -0.02f), new Vector3(3.1f, 0.9f, 1f), sprites.Square, ColorInkDark, propsLayer, 3);
            SpriteRenderer intercomLed = CreateSpriteChild("Intercom_LED", intercomObj.transform, new Vector3(-1.4f, -0.62f, -0.03f), new Vector3(0.42f, 0.42f, 1f), sprites.Circle, ColorStampExpurgo, propsLayer, 4);

            TextMeshPro intercomLabel = CreateWorldTmp(
                "Intercom_Label",
                intercomObj.transform,
                new Vector3(0.25f, -0.62f, -0.03f),
                new Vector2(3.0f, 1.0f),
                "INTERFONE\n[BLOQ.]",
                3.2f,
                TextAlignmentOptions.Center,
                Color.white,
                propsLayer,
                4,
                FontStyles.Bold,
                autoSize: true,
                minFontSize: 2.4f);

            IntercomController intercomController = intercomObj.AddComponent<IntercomController>();
            SerializedObject intercomSo = new SerializedObject(intercomController);
            intercomSo.Update();
            intercomSo.FindProperty("shiftManager").objectReferenceValue = shiftManager;
            intercomSo.FindProperty("subtitleUI").objectReferenceValue = subtitleUI;
            intercomSo.FindProperty("targetCamera").objectReferenceValue = mainCamera;
            intercomSo.FindProperty("ledRenderer").objectReferenceValue = intercomLed;
            intercomSo.FindProperty("buttonLabelText").objectReferenceValue = intercomLabel;
            intercomSo.ApplyModifiedPropertiesWithoutUndo();

            return (quotaText, clockController, intercomController);
        }

        private static WeighingScaleController BuildZoneB(
            PlaceholderSprites sprites,
            Act1ShiftManager shiftManager,
            Camera mainCamera)
        {
            GameObject zoneB = new GameObject("ZoneB_WeighingScaleArea");
            string deskLayer = ResolveSortingLayerOrDefault(LayerDeskSurface);
            string propsLayer = ResolveSortingLayerOrDefault(LayerDeskPropsFixed);

            CreateSpriteChild("Desk_LeftBorder", zoneB.transform, new Vector3(-15.1f, -4.5f, 0.5f), new Vector3(10.2f, 13.8f, 1f), sprites.Square, ColorWoodMahogany, deskLayer, 0);

            GameObject scaleObj = new GameObject("WeighingScale");
            scaleObj.transform.SetParent(zoneB.transform, false);
            scaleObj.transform.position = new Vector3(-15.0f, -3.6f, 0f);

            CreateSpriteChild("Scale_BaseWood", scaleObj.transform, new Vector3(0f, -3.4f, 0f), new Vector3(4.6f, 0.85f, 1f), sprites.Square, ColorWoodMahogany, propsLayer, 1);
            CreateSpriteChild("Scale_BasePlate", scaleObj.transform, new Vector3(0f, -2.9f, -0.01f), new Vector3(4.0f, 0.35f, 1f), sprites.Square, ColorBoothWall, propsLayer, 2);
            CreateSpriteChild("Scale_Pillar", scaleObj.transform, new Vector3(0f, -0.25f, 0f), new Vector3(0.55f, 5.2f, 1f), sprites.Square, ColorBoothWall, propsLayer, 2);

            GameObject beamPivot = new GameObject("Scale_BeamPivot");
            beamPivot.transform.SetParent(scaleObj.transform, false);
            beamPivot.transform.localPosition = new Vector3(0f, 2.15f, -0.02f);

            CreateSpriteChild("Scale_Beam", beamPivot.transform, Vector3.zero, new Vector3(7.4f, 0.36f, 1f), sprites.Square, ColorBoothWall, propsLayer, 3);
            CreateSpriteChild("Scale_FulcrumPin", beamPivot.transform, new Vector3(0f, 0f, -0.01f), new Vector3(0.55f, 0.55f, 1f), sprites.Circle, ColorWoodMahogany, propsLayer, 4);

            GameObject leftPanObj = new GameObject("Scale_LeftPan_Trigger");
            leftPanObj.transform.SetParent(beamPivot.transform, false);
            leftPanObj.transform.localPosition = new Vector3(-3.1f, -1.75f, 0f);

            CreateSpriteChild("LeftPan_Chain", leftPanObj.transform, new Vector3(0f, 0.88f, 0f), new Vector3(0.12f, 1.75f, 1f), sprites.Square, ColorBoothWall, propsLayer, 2);
            CreateSpriteChild("LeftPan_Plate", leftPanObj.transform, Vector3.zero, new Vector3(2.9f, 0.38f, 1f), sprites.Square, ColorBoothWall, propsLayer, 4);

            BoxCollider2D panTrigger = leftPanObj.AddComponent<BoxCollider2D>();
            panTrigger.isTrigger = true;
            panTrigger.size = new Vector2(3.3f, 2.6f);
            panTrigger.offset = new Vector2(0f, 1.0f);

            Rigidbody2D panRb = leftPanObj.AddComponent<Rigidbody2D>();
            panRb.bodyType = RigidbodyType2D.Kinematic;
            panRb.gravityScale = 0f;

            GameObject rightPanObj = new GameObject("Scale_RightPan");
            rightPanObj.transform.SetParent(beamPivot.transform, false);
            rightPanObj.transform.localPosition = new Vector3(3.1f, -1.75f, 0f);

            CreateSpriteChild("RightPan_Chain", rightPanObj.transform, new Vector3(0f, 0.88f, 0f), new Vector3(0.12f, 1.75f, 1f), sprites.Square, ColorBoothWall, propsLayer, 2);
            CreateSpriteChild("RightPan_Plate", rightPanObj.transform, Vector3.zero, new Vector3(2.9f, 0.38f, 1f), sprites.Square, ColorBoothWall, propsLayer, 4);

            CreateWorldTmp(
                "Scale_Label",
                scaleObj.transform,
                new Vector3(0f, -4.35f, -0.05f),
                new Vector2(8.0f, 1.0f),
                "BALANÇA DO PESAR",
                4.2f,
                TextAlignmentOptions.Center,
                Color.white,
                propsLayer,
                5,
                FontStyles.Bold);

            // Placa explicativa fixa na base da Balança + Rótulo dinâmico do resultado aferido
            CreateSpriteChild("Scale_LegendPlateBg", scaleObj.transform, new Vector3(0f, -5.25f, -0.02f), new Vector3(9.4f, 0.88f, 1f), sprites.Square, ColorInkDark, propsLayer, 4);
            TextMeshPro scaleLegendPlate = CreateWorldTmp(
                "Scale_LegendPlate",
                scaleObj.transform,
                new Vector3(0f, -5.25f, -0.05f),
                new Vector2(9.2f, 0.82f),
                "SOBE: ALTRUÍSMO | RETO: NEUTRO | CAI: CULPA",
                2.8f,
                TextAlignmentOptions.Center,
                ColorPaperCream,
                propsLayer,
                6,
                FontStyles.Bold,
                autoSize: true,
                minFontSize: 2.0f);

            TextMeshPro scaleResultLabel = CreateWorldTmp(
                "Scale_ResultLabel",
                scaleObj.transform,
                new Vector3(0f, -6.25f, -0.05f),
                new Vector2(9.2f, 1.0f),
                "AGUARDANDO RELÍQUIA...",
                3.0f,
                TextAlignmentOptions.Center,
                ColorPaperCream,
                propsLayer,
                6,
                FontStyles.Bold,
                autoSize: true,
                minFontSize: 2.1f);

            WeighingScaleController scaleController = scaleObj.AddComponent<WeighingScaleController>();
            SerializedObject scaleSo = new SerializedObject(scaleController);
            scaleSo.Update();
            scaleSo.FindProperty("gameManager").objectReferenceValue = shiftManager;
            scaleSo.FindProperty("shakeCamera").objectReferenceValue = mainCamera;
            scaleSo.FindProperty("beamPivot").objectReferenceValue = beamPivot.transform;
            scaleSo.FindProperty("leftPanTrigger").objectReferenceValue = panTrigger;
            scaleSo.FindProperty("leftPanAnchor").objectReferenceValue = leftPanObj.transform;
            scaleSo.FindProperty("rightPanAnchor").objectReferenceValue = rightPanObj.transform;
            scaleSo.FindProperty("scaleLegendPlateText").objectReferenceValue = scaleLegendPlate;
            scaleSo.FindProperty("scaleResultText").objectReferenceValue = scaleResultLabel;
            scaleSo.FindProperty("autoCreateVisualPlaceholders").boolValue = false;
            scaleSo.ApplyModifiedPropertiesWithoutUndo();

            return scaleController;
        }

        private static void BuildZoneC(PlaceholderSprites sprites)
        {
            GameObject zoneC = new GameObject("ZoneC_DeskSurface");
            string deskLayer = ResolveSortingLayerOrDefault(LayerDeskSurface);

            CreateSpriteChild("Desk_CenterFrame", zoneC.transform, new Vector3(0f, -4.5f, 0.45f), new Vector3(20.8f, 13.8f, 1f), sprites.Square, ColorWoodMahogany, deskLayer, 0);
            CreateSpriteChild("Desk_FeltSurface", zoneC.transform, new Vector3(0f, -4.5f, 0.4f), new Vector3(19.6f, 12.6f, 1f), sprites.Square, ColorDeskFelt, deskLayer, 1);

            // Detalhe sutil de mata-borrão / régua envelhecida (#C8B99E) na borda superior do tampo
            CreateSpriteChild("Desk_TopBlotterTrim", zoneC.transform, new Vector3(0f, 1.55f, 0.38f), new Vector3(18.8f, 0.16f, 1f), sprites.Square, ColorAgedPaper, deskLayer, 2);
        }

        private static (RevealingInkController ink, StampController stamps, PneumaticLeverController lever) BuildZoneD(
            PlaceholderSprites sprites,
            Act1ShiftManager shiftManager,
            Camera mainCamera)
        {
            GameObject zoneD = new GameObject("ZoneD_ToolsAndControls");
            string deskLayer = ResolveSortingLayerOrDefault(LayerDeskSurface);
            string propsLayer = ResolveSortingLayerOrDefault(LayerDeskPropsFixed);

            CreateSpriteChild("Desk_RightToolsBase", zoneD.transform, new Vector3(15.1f, -4.5f, 0.5f), new Vector3(10.2f, 13.8f, 1f), sprites.Square, ColorWoodMahogany, deskLayer, 0);

            // 1. Tinteiro de Tinta Reveladora (#6C3483)
            GameObject inkObj = new GameObject("Tool_RevealingInk");
            inkObj.transform.SetParent(zoneD.transform, false);
            inkObj.transform.position = new Vector3(13.0f, -0.2f, 0f);

            BoxCollider2D inkCol = inkObj.AddComponent<BoxCollider2D>();
            inkCol.size = new Vector2(2.6f, 2.8f);

            CreateSpriteChild("Inkwell_Cap", inkObj.transform, new Vector3(0f, 1.15f, 0f), new Vector3(1.1f, 0.5f, 1f), sprites.Square, ColorBoothWall, propsLayer, 2);
            CreateSpriteChild("Inkwell_Glass", inkObj.transform, new Vector3(0f, -0.1f, 0f), new Vector3(2.2f, 2.2f, 1f), sprites.Square, ColorBoothWall, propsLayer, 1);
            SpriteRenderer inkLiquidSr = CreateSpriteChild("Inkwell_Liquid", inkObj.transform, new Vector3(0f, -0.2f, -0.01f), new Vector3(1.7f, 1.55f, 1f), sprites.Square, ColorRevealingInk, propsLayer, 2);

            TextMeshPro inkCounterTmp = CreateWorldTmp(
                "Inkwell_Counter",
                inkObj.transform,
                new Vector3(0f, -1.95f, -0.02f),
                new Vector2(4.4f, 1.4f),
                "TINTA\n3/3",
                4.4f,
                TextAlignmentOptions.Center,
                Color.white,
                propsLayer,
                4,
                FontStyles.Bold);

            RevealingInkController inkController = inkObj.AddComponent<RevealingInkController>();
            SerializedObject inkSo = new SerializedObject(inkController);
            inkSo.FindProperty("inkDrops").intValue = 3;
            inkSo.FindProperty("targetCamera").objectReferenceValue = mainCamera;
            inkSo.FindProperty("inkwellLiquidRenderer").objectReferenceValue = inkLiquidSr;
            inkSo.FindProperty("dropsCounterText").objectReferenceValue = inkCounterTmp;
            inkSo.FindProperty("autoCreateVisualPlaceholders").boolValue = false;
            inkSo.ApplyModifiedPropertiesWithoutUndo();

            // 2. Os 3 Carimbos Oficiais
            GameObject stampsObj = new GameObject("Tool_StampsRack");
            stampsObj.transform.SetParent(zoneD.transform, false);
            stampsObj.transform.position = new Vector3(13.0f, -6.2f, 0f);

            StampController stampController = stampsObj.AddComponent<StampController>();
            SerializedObject stampSo = new SerializedObject(stampController);
            stampSo.FindProperty("gameManager").objectReferenceValue = shiftManager;
            stampSo.FindProperty("targetCamera").objectReferenceValue = mainCamera;
            stampSo.FindProperty("autoCreateVisualPlaceholders").boolValue = false;

            SerializedProperty slotsProp = stampSo.FindProperty("stampSlots");
            slotsProp.ClearArray();

            (VerdictType verdict, string label, Color color, float localY)[] stampDefs =
            {
                (VerdictType.Repouso, "REPOUSO", ColorStampRepouso, 2.2f),
                (VerdictType.Reencarnacao, "REENCARNAÇÃO", ColorStampReencarnacao, 0.0f),
                (VerdictType.Expurgo, "EXPURGO", ColorStampExpurgo, -2.2f)
            };

            for (int i = 0; i < stampDefs.Length; i++)
            {
                var def = stampDefs[i];
                GameObject sObj = new GameObject($"Stamp_{def.verdict}");
                sObj.transform.SetParent(stampsObj.transform, false);
                sObj.transform.localPosition = new Vector3(0f, def.localY, 0f);

                BoxCollider2D sCol = sObj.AddComponent<BoxCollider2D>();
                sCol.size = new Vector2(4.2f, 1.7f);

                CreateSpriteChild("Stamp_Pad", sObj.transform, new Vector3(0f, -0.22f, 0f), new Vector3(4.1f, 1.15f, 1f), sprites.Square, def.color, propsLayer, 2);
                CreateSpriteChild("Stamp_Handle", sObj.transform, new Vector3(0f, 0.52f, 0f), new Vector3(1.35f, 0.6f, 1f), sprites.Square, ColorWoodMahogany, propsLayer, 3);
                CreateWorldTmp(
                    "Stamp_Label",
                    sObj.transform,
                    new Vector3(0f, -0.22f, -0.02f),
                    new Vector2(3.9f, 1.0f),
                    def.label,
                    4.8f,
                    TextAlignmentOptions.Center,
                    Color.white,
                    propsLayer,
                    4,
                    FontStyles.Bold,
                    autoSize: true,
                    minFontSize: 3.4f);

                slotsProp.InsertArrayElementAtIndex(i);
                SerializedProperty elem = slotsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("verdict").enumValueIndex = (int)def.verdict;
                elem.FindPropertyRelative("displayLabel").stringValue = def.label;
                elem.FindPropertyRelative("stampColor").colorValue = def.color;
                elem.FindPropertyRelative("collider").objectReferenceValue = sCol;
                elem.FindPropertyRelative("visualTransform").objectReferenceValue = sObj.transform;
            }

            stampSo.ApplyModifiedPropertiesWithoutUndo();

            // 3. Alavanca Pneumática de Despacho
            GameObject leverObj = new GameObject("Tool_PneumaticLever");
            leverObj.transform.SetParent(zoneD.transform, false);
            leverObj.transform.position = new Vector3(17.6f, -4.4f, 0f);

            BoxCollider2D leverCol = leverObj.AddComponent<BoxCollider2D>();
            leverCol.size = new Vector2(2.6f, 6.4f);

            CreateSpriteChild("Lever_Housing", leverObj.transform, Vector3.zero, new Vector3(1.9f, 6.0f, 1f), sprites.Square, ColorBoothWall, propsLayer, 1);
            CreateSpriteChild("Lever_Slot", leverObj.transform, new Vector3(0f, 0f, -0.01f), new Vector3(0.45f, 4.9f, 1f), sprites.Square, ColorInkDark, propsLayer, 2);

            GameObject leverHandle = new GameObject("Lever_Handle");
            leverHandle.transform.SetParent(leverObj.transform, false);
            leverHandle.transform.localPosition = new Vector3(0f, 2.1f, -0.02f);
            CreateSpriteChild("Handle_Knob", leverHandle.transform, Vector3.zero, new Vector3(2.4f, 0.85f, 1f), sprites.Square, ColorStampExpurgo, propsLayer, 4);

            CreateWorldTmp(
                "Lever_Label",
                leverObj.transform,
                new Vector3(0f, -3.85f, -0.02f),
                new Vector2(4.6f, 1.2f),
                "DESPACHO",
                4.5f,
                TextAlignmentOptions.Center,
                Color.white,
                propsLayer,
                5,
                FontStyles.Bold);

            PneumaticLeverController leverController = leverObj.AddComponent<PneumaticLeverController>();
            SerializedObject leverSo = new SerializedObject(leverController);
            leverSo.FindProperty("gameManager").objectReferenceValue = shiftManager;
            leverSo.FindProperty("targetCamera").objectReferenceValue = mainCamera;
            leverSo.FindProperty("leverHandleTransform").objectReferenceValue = leverHandle.transform;
            leverSo.FindProperty("topLocalY").floatValue = 2.1f;
            leverSo.FindProperty("bottomLocalY").floatValue = -2.1f;
            leverSo.FindProperty("autoCreateVisualPlaceholders").boolValue = false;
            leverSo.ApplyModifiedPropertiesWithoutUndo();

            return (inkController, stampController, leverController);
        }

        private static BribeNoteController BuildZoneEBottomSlot(
            PlaceholderSprites sprites,
            Act1ShiftManager shiftManager,
            DialogueSubtitleUI subtitleUI,
            WeighingScaleController weighingScale,
            Camera mainCamera)
        {
            GameObject zoneE = new GameObject("ZoneE_DispatchSlot");
            string propsLayer = ResolveSortingLayerOrDefault(LayerDeskPropsFixed);
            string docLayer = ResolveSortingLayerOrDefault(LayerDraggableDocs);

            CreateSpriteChild("DispatchSlot_Trim", zoneE.transform, new Vector3(0f, -10.85f, 0.2f), new Vector3(12.6f, 0.85f, 1f), sprites.Square, ColorBoothWall, propsLayer, 2);
            CreateSpriteChild("DispatchSlot_Opening", zoneE.transform, new Vector3(0f, -10.85f, 0.15f), new Vector3(11.8f, 0.45f, 1f), sprites.Square, ColorInkDark, propsLayer, 3);

            // Bilhete escuro de suborno de Valter Sombra (#2E231E, texto #BB8FCE) deslizando da Zona E
            GameObject bribeObj = new GameObject("ZoneE_BribeNote");
            bribeObj.transform.SetParent(zoneE.transform, false);
            bribeObj.transform.position = new Vector3(-5.2f, -13.8f, -0.05f);

            BoxCollider2D bribeCol = bribeObj.AddComponent<BoxCollider2D>();
            bribeCol.size = new Vector2(5.4f, 3.2f);

            SortingGroup bribeSg = bribeObj.AddComponent<SortingGroup>();
            bribeSg.sortingLayerName = docLayer;
            bribeSg.sortingOrder = 20;

            CreateSpriteChild("Bribe_Border", bribeObj.transform, Vector3.zero, new Vector3(5.4f, 3.2f, 1f), sprites.Square, ColorRevealingInk, docLayer, 0);
            CreateSpriteChild("Bribe_Paper", bribeObj.transform, new Vector3(0f, 0f, -0.005f), new Vector3(5.2f, 3.0f, 1f), sprites.Square, ColorWoodMahogany, docLayer, 1);

            TextMeshPro bribeBodyTmp = CreateWorldTmp(
                "Bribe_BodyText",
                bribeObj.transform,
                new Vector3(0f, 0.42f, -0.01f),
                new Vector2(4.8f, 1.8f),
                "<b>PROPOSTA CONFIDENCIAL</b>\nCarimbe <b>REPOUSO ETERNO</b>.\nRetorno: <b>+25 CR</b> e <b>-1 Advertência</b>.\n<i>— V. Sombra</i>",
                3.1f,
                TextAlignmentOptions.TopLeft,
                ColorVioletHalo,
                docLayer,
                2,
                FontStyles.Normal,
                autoSize: true,
                minFontSize: 2.3f);

            GameObject acceptBtnObj = new GameObject("Bribe_AcceptButton");
            acceptBtnObj.transform.SetParent(bribeObj.transform, false);
            acceptBtnObj.transform.localPosition = new Vector3(0f, -0.95f, -0.02f);

            BoxCollider2D acceptCol = acceptBtnObj.AddComponent<BoxCollider2D>();
            acceptCol.size = new Vector2(4.2f, 0.78f);

            SpriteRenderer acceptBg = CreateSpriteChild("Accept_Bg", acceptBtnObj.transform, Vector3.zero, new Vector3(4.2f, 0.78f, 1f), sprites.Square, ColorRevealingInk, docLayer, 3);
            TextMeshPro acceptTxt = CreateWorldTmp(
                "Accept_Label",
                acceptBtnObj.transform,
                new Vector3(0f, 0f, -0.01f),
                new Vector2(4.0f, 0.7f),
                "ACEITAR ACORDO",
                3.0f,
                TextAlignmentOptions.Center,
                Color.white,
                docLayer,
                4,
                FontStyles.Bold,
                autoSize: true,
                minFontSize: 2.2f);

            DraggableDocument bribeDraggable = bribeObj.AddComponent<DraggableDocument>();
            SerializedObject bribeDragSo = new SerializedObject(bribeDraggable);
            bribeDragSo.Update();
            bribeDragSo.FindProperty("isBribeNote").boolValue = true;
            bribeDragSo.FindProperty("isRelic").boolValue = false;
            bribeDragSo.FindProperty("targetCamera").objectReferenceValue = mainCamera;
            bribeDragSo.FindProperty("deskBoundsMin").vector2Value = new Vector2(-16.5f, -9.2f);
            bribeDragSo.FindProperty("deskBoundsMax").vector2Value = new Vector2(8.2f, 0.4f);
            bribeDragSo.ApplyModifiedPropertiesWithoutUndo();

            BribeNoteController bribeController = bribeObj.AddComponent<BribeNoteController>();
            SerializedObject bribeSo = new SerializedObject(bribeController);
            bribeSo.Update();
            bribeSo.FindProperty("shiftManager").objectReferenceValue = shiftManager;
            bribeSo.FindProperty("subtitleUI").objectReferenceValue = subtitleUI;
            bribeSo.FindProperty("weighingScale").objectReferenceValue = weighingScale;
            bribeSo.FindProperty("targetCamera").objectReferenceValue = mainCamera;
            bribeSo.FindProperty("noteDraggable").objectReferenceValue = bribeDraggable;
            bribeSo.FindProperty("acceptButtonCollider").objectReferenceValue = acceptCol;
            bribeSo.FindProperty("acceptButtonBg").objectReferenceValue = acceptBg;
            bribeSo.FindProperty("noteBodyText").objectReferenceValue = bribeBodyTmp;
            bribeSo.FindProperty("acceptButtonText").objectReferenceValue = acceptTxt;
            bribeSo.ApplyModifiedPropertiesWithoutUndo();

            return bribeController;
        }

        private static void ConfigureIntercomDependencies(IntercomController intercomController, WeighingScaleController weighingScale)
        {
            if (intercomController == null)
            {
                return;
            }

            SerializedObject intercomSo = new SerializedObject(intercomController);
            intercomSo.Update();
            intercomSo.FindProperty("weighingScale").objectReferenceValue = weighingScale;
            intercomSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(intercomController);
        }

        private static T LoadRequiredAsset<T>(string assetPath) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                Debug.LogError($"{LogPrefix} Asset obrigatório ausente ou inválido em '{assetPath}' (tipo esperado: {typeof(T).Name}).");
            }
            return asset;
        }

        private static void ConfigureGenerator(ProceduralSoulGenerator generator, NPCCatalogSO catalog)
        {
            SerializedObject genSo = new SerializedObject(generator);
            genSo.Update();
            SerializedProperty catalogProp = genSo.FindProperty("catalog");
            if (catalogProp == null)
            {
                Debug.LogError($"{LogPrefix} SerializedProperty 'catalog' não encontrada em ProceduralSoulGenerator.");
                return;
            }

            catalogProp.objectReferenceValue = catalog;
            genSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(generator);

            genSo.Update();
            if (genSo.FindProperty("catalog").objectReferenceValue == null)
            {
                Debug.LogError($"{LogPrefix} Falha ao vincular NPCCatalog_Act1 em ProceduralSoulGenerator.");
            }
            else
            {
                Debug.Log($"{LogPrefix} Catálogo vinculado em ProceduralSoulGenerator: {catalog.name}");
            }
        }

        private static void ConfigureSubtitleUI(
            DialogueSubtitleUI subtitleUI,
            Act1ShiftManager shiftManager,
            WeighingScaleController scale)
        {
            SerializedObject subSo = new SerializedObject(subtitleUI);
            subSo.Update();
            subSo.FindProperty("gameManager").objectReferenceValue = shiftManager;
            subSo.FindProperty("weighingScale").objectReferenceValue = scale;
            subSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(subtitleUI);
        }

        private static void ConfigurePauseMenu(
            PauseMenuUI pauseMenuUI,
            Act1ShiftManager shiftManager,
            AuditorManualUI auditorManual)
        {
            if (pauseMenuUI == null)
            {
                return;
            }

            SerializedObject pauseSo = new SerializedObject(pauseMenuUI);
            pauseSo.Update();
            pauseSo.FindProperty("shiftManager").objectReferenceValue = shiftManager;
            pauseSo.FindProperty("auditorManual").objectReferenceValue = auditorManual;
            pauseSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pauseMenuUI);
        }

        private static void ConfigureAct1ShiftManager(
            Act1ShiftManager shiftManager,
            ProceduralSoulGenerator generator,
            DialogueSubtitleUI subtitleUI,
            WeighingScaleController weighingScale,
            RevealingInkController revealingInk,
            ShiftClockController shiftClock,
            KaelBriefingController kaelBriefing,
            IntercomController intercomController,
            BribeNoteController bribeNoteController,
            EndOfDayLedgerUI endOfDayLedger,
            MainMenuUI mainMenuUI,
            PauseMenuUI pauseMenuUI,
            GameOverUI gameOverUI,
            EndingScreenUI endingScreenUI,
            AuditorManualUI auditorManual,
            TextMeshPro quotaHeaderText,
            SoulCaseData zulmira,
            SoulCaseData valdir,
            SoulCaseData artur,
            SoulCaseData otavio,
            SoulCaseData clara,
            SoulCaseData helena)
        {
            SerializedObject so = new SerializedObject(shiftManager);
            so.Update();

            // Propriedades herdadas de VerticalSliceGameManager
            so.FindProperty("autoStartOnPlay").boolValue = false; // Act1ShiftManager inicia em Start() com Menu Principal -> StartDay
            so.FindProperty("autoBuildDeskPlaceholders").boolValue = false;
            so.FindProperty("autoEnsureEndScreen").boolValue = false;
            so.FindProperty("statusHeaderText").objectReferenceValue = quotaHeaderText;

            so.FindProperty("deskBoundsMin").vector2Value = new Vector2(-8.2f, -8.8f);
            so.FindProperty("deskBoundsMax").vector2Value = new Vector2(8.2f, 0.4f);
            so.FindProperty("deskVisualCenter").vector2Value = new Vector2(0f, -4.5f);
            so.FindProperty("deskVisualSize").vector2Value = new Vector2(19.6f, 12.6f);

            so.FindProperty("certificateSize").vector2Value = new Vector2(6.8f, 8.4f);
            so.FindProperty("certificateSpawnPos").vector2Value = new Vector2(-3.2f, -4.3f);
            so.FindProperty("auxiliarySlipSize").vector2Value = new Vector2(5.9f, 6.8f);
            so.FindProperty("auxiliarySlipSpawnPos").vector2Value = new Vector2(3.8f, -4.7f);
            so.FindProperty("relicItemSize").vector2Value = new Vector2(4.6f, 2.2f);
            so.FindProperty("documentFontSize").floatValue = 5.0f;
            so.FindProperty("offscreenSlideOffsetX").floatValue = 16.0f;
            so.FindProperty("bottomSlotExitY").floatValue = -14.5f;

            // Propriedades específicas do Act1ShiftManager
            so.FindProperty("shiftDurationSeconds").floatValue = 180f;
            so.FindProperty("startingDay").intValue = 1;
            so.FindProperty("demoSceneName").stringValue = "Demo_Act1";
            so.FindProperty("soulGenerator").objectReferenceValue = generator;
            so.FindProperty("subtitleUI").objectReferenceValue = subtitleUI;
            so.FindProperty("weighingScale").objectReferenceValue = weighingScale;
            so.FindProperty("revealingInk").objectReferenceValue = revealingInk;
            so.FindProperty("shiftClock").objectReferenceValue = shiftClock;
            so.FindProperty("kaelBriefing").objectReferenceValue = kaelBriefing;
            so.FindProperty("intercomController").objectReferenceValue = intercomController;
            so.FindProperty("bribeNoteController").objectReferenceValue = bribeNoteController;
            so.FindProperty("endOfDayLedger").objectReferenceValue = endOfDayLedger;

            // Telas completas do Bloco 3 (Menu Principal, Pausa, Game Over, 3 Finais)
            so.FindProperty("startWithMainMenu").boolValue = true;
            so.FindProperty("mainMenuUI").objectReferenceValue = mainMenuUI;
            so.FindProperty("pauseMenuUI").objectReferenceValue = pauseMenuUI;
            so.FindProperty("gameOverUI").objectReferenceValue = gameOverUI;
            so.FindProperty("endingScreenUI").objectReferenceValue = endingScreenUI;
            so.FindProperty("auditorManual").objectReferenceValue = auditorManual;

            AssignRequiredStoryProperty(so, "day1Case1_Zulmira", zulmira);
            AssignRequiredStoryProperty(so, "day1Case2_Valdir", valdir);
            AssignRequiredStoryProperty(so, "day2Case1_Artur", artur);
            AssignRequiredStoryProperty(so, "day2CaseMid_Otavio", otavio);
            AssignRequiredStoryProperty(so, "day3Case2_Clara", clara);
            AssignRequiredStoryProperty(so, "day3CaseFinal_Helena", helena);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(shiftManager);

            // Pós-validação imediata garantindo que todas as 6 referências foram gravadas sem virar null
            so.Update();
            string[] requiredProps =
            {
                "day1Case1_Zulmira",
                "day1Case2_Valdir",
                "day2Case1_Artur",
                "day2CaseMid_Otavio",
                "day3Case2_Clara",
                "day3CaseFinal_Helena"
            };

            List<string> linkedSummary = new List<string>(requiredProps.Length);
            foreach (string propName in requiredProps)
            {
                UnityEngine.Object assigned = so.FindProperty(propName)?.objectReferenceValue;
                if (assigned == null)
                {
                    Debug.LogError($"{LogPrefix} Falha na pós-validação: '{propName}' permaneceu nulo no _GameManager.");
                }
                else
                {
                    linkedSummary.Add($"{propName}={assigned.name}");
                }
            }

            Debug.Log($"{LogPrefix} Referências vinculadas no _GameManager: {string.Join(" | ", linkedSummary)}");
        }

        private static void AssignRequiredStoryProperty(SerializedObject so, string propertyName, SoulCaseData asset)
        {
            SerializedProperty prop = so.FindProperty(propertyName);
            if (prop == null)
            {
                Debug.LogError($"{LogPrefix} SerializedProperty '{propertyName}' não encontrada em Act1ShiftManager.");
                return;
            }

            prop.objectReferenceValue = asset;
        }

        #endregion

        #region Helpers de Sprites Persistentes, TMP e Build Settings

        private static PlaceholderSprites EnsurePersistentPlaceholderSprites()
        {
            return new PlaceholderSprites
            {
                Square = EnsureSquareSpriteAsset($"{SpritesFolderPath}/Placeholder_Square.png"),
                Circle = EnsureCircleSpriteAsset($"{SpritesFolderPath}/Placeholder_Circle.png"),
                WiredGlass = EnsureWiredGlassSpriteAsset($"{SpritesFolderPath}/Placeholder_WiredGlass.png")
            };
        }

        private static Sprite EnsureSquareSpriteAsset(string assetPath)
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[16 * 16];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, 255);
            }
            tex.SetPixels32(pixels);
            tex.Apply();

            return SaveAndImportSprite(tex, assetPath, 16f, TextureWrapMode.Clamp);
        }

        private static Sprite EnsureCircleSpriteAsset(string assetPath)
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float radius = size * 0.5f;
            float sqrRadius = radius * radius;
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - radius;
                    float dy = (y + 0.5f) - radius;
                    byte a = (dx * dx + dy * dy) <= sqrRadius ? (byte)255 : (byte)0;
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            return SaveAndImportSprite(tex, assetPath, 32f, TextureWrapMode.Clamp);
        }

        private static Sprite EnsureWiredGlassSpriteAsset(string assetPath)
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32 wire = new Color32(0x1C, 0x20, 0x26, 0x8C);
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isWire = x == 0 || y == 0 || x == y || x == (size - 1 - y);
                    pixels[y * size + x] = isWire ? wire : clear;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            return SaveAndImportSprite(tex, assetPath, 16f, TextureWrapMode.Repeat);
        }

        private static Sprite SaveAndImportSprite(
            Texture2D tex,
            string assetPath,
            float pixelsPerUnit,
            TextureWrapMode wrapMode)
        {
            byte[] pngBytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string fullPath = Path.GetFullPath(assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllBytes(fullPath, pngBytes);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = wrapMode;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static SpriteRenderer CreateSpriteChild(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Sprite sprite,
            Color color,
            string sortingLayer,
            int sortingOrder)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = localScale;

            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private static TextMeshPro CreateWorldTmp(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector2 rectSize,
            string content,
            float fontSize,
            TextAlignmentOptions alignment,
            Color color,
            string sortingLayer,
            int sortingOrder,
            FontStyles fontStyle = FontStyles.Normal,
            bool autoSize = false,
            float minFontSize = 2.0f)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;

            TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
            tmp.rectTransform.sizeDelta = rectSize;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = fontStyle;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.color = color;

            if (autoSize)
            {
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = Mathf.Min(minFontSize, fontSize);
                tmp.fontSizeMax = fontSize;
            }

            if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }

            MeshRenderer mr = tmp.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = sortingLayer;
                mr.sortingOrder = sortingOrder;
            }

            return tmp;
        }

        private static void AddSceneToBuildSettings(string scenePath, bool makePrimaryIndexZero = true)
        {
            List<EditorBuildSettingsScene> buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

            if (makePrimaryIndexZero)
            {
                for (int i = buildScenes.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(buildScenes[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
                    {
                        buildScenes.RemoveAt(i);
                    }
                }

                buildScenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            }
            else
            {
                bool found = false;
                for (int i = 0; i < buildScenes.Count; i++)
                {
                    if (string.Equals(buildScenes[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
                    {
                        buildScenes[i].enabled = true;
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    buildScenes.Add(new EditorBuildSettingsScene(scenePath, true));
                }
            }

            EditorBuildSettings.scenes = buildScenes.ToArray();
        }

        private static void EnsureFolderHierarchyExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] segments = folderPath.Split('/');
            string current = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = $"{current}/{segments[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, segments[i]);
                }
                current = next;
            }
        }

        private static string ResolveSortingLayerOrDefault(string layerName)
        {
            return SortingLayer.NameToID(layerName) != 0 ? layerName : "Default";
        }

        #endregion
    }
}
