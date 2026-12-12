using System;
using System.Collections.Generic;
using System.IO;
using TribunalDasAlmas.Mechanics;
using TribunalDasAlmas.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TribunalDasAlmas.Core.Editor
{
    /// <summary>
    /// Ferramenta unificada do Bloco 5B (Menu 6):
    /// 1) Importa os 7 fundos de menu (Assets/_Project/Art/UI/) e os 7 retratos exclusivos (Assets/_Project/Art/Portraits/),
    ///    removendo fundo branco opaco via Flood-Fill BFS a partir das bordas quando necessário.
    /// 2) Gera as 31 camadas modulares Paper-Doll Pixel Art (Assets/_Project/Art/Portraits/Modular/).
    /// 3) Expande NPCCatalog_Act1.asset para 30x30 nomes e 18 arquétipos (8+ de Dia 1 investigativos),
    ///    vincula os 6 retratos nos casos de história e ajusta o dossiê de Valdir para o Dia 1 sem balança.
    /// 4) Atualiza a cena Demo_Act1.unity (sem recriar do zero!) com menus, retratos, ModularPortraitView,
    ///    remoção de spoilers da Balança e DayDirectiveMemoUI.
    /// </summary>
    public static class Act1Bloco5BUpgradeTool
    {
        private const string LogPrefix = "[Act1Bloco5BUpgradeTool]";
        private const string DemoScenePath = "Assets/_Project/Scenes/Demo_Act1.unity";
        private const string UiArtFolder = "Assets/_Project/Art/UI";
        private const string PortraitsFolder = "Assets/_Project/Art/Portraits";
        private const string CleanPortraitsFolder = "Assets/_Project/Art/Portraits/Clean";
        private const string ModularPortraitsFolder = "Assets/_Project/Art/Portraits/Modular";
        private const string Act1AssetsFolder = "Assets/_Project/ScriptableObjects/Act1";

        private static readonly Color32 ColOutline = new Color32(0x1C, 0x20, 0x26, 0xFF);
        private static readonly Color32 ColShadow = new Color32(0x28, 0x2E, 0x38, 0xFF);
        private static readonly Color32 ColMidNeutral = new Color32(0xC8, 0xC4, 0xBC, 0xFF);
        private static readonly Color32 ColLightNeutral = new Color32(0xEA, 0xE6, 0xDF, 0xFF);
        private static readonly Color32 ColWhite = new Color32(0xF6, 0xF4, 0xEE, 0xFF);
        private static readonly Color32 ColGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);
        private static readonly Color32 ColCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);

        public struct Bloco5BAssetBundle
        {
            public Sprite BgMainMenu;
            public Sprite BgLedger;
            public Sprite BgPause;
            public Sprite BgGameOver;
            public Sprite BgEndingFreedom;
            public Sprite BgEndingAbyss;
            public Sprite BgEndingBureaucracy;

            public Sprite PortraitKael;
            public Sprite PortraitZulmira;
            public Sprite PortraitValdir;
            public Sprite PortraitArtur;
            public Sprite PortraitOtavio;
            public Sprite PortraitClara;
            public Sprite PortraitHelena;

            public Sprite[] ModularFaces;
            public Sprite[] ModularOutfits;
            public Sprite[] ModularEyes;
            public Sprite[] ModularHair;
            public Sprite[] ModularDetails;
        }

        [MenuItem("Tools/Demo Ato 1/6. Aplicar Menus, Retratos e Melhorias Bloco 5B")]
        public static void ApplyBloco5BUpgrade()
        {
            try
            {
                EnsureFolderHierarchyExists(UiArtFolder);
                EnsureFolderHierarchyExists(PortraitsFolder);
                EnsureFolderHierarchyExists(CleanPortraitsFolder);
                EnsureFolderHierarchyExists(ModularPortraitsFolder);

                // 1. Importa 7 fundos + 7 retratos (com Flood-Fill BFS se houver fundo branco opaco)
                // 2. Gera 31 camadas modulares Paper-Doll
                Bloco5BAssetBundle bundle = PrepareAndLoadAllBloco5BAssets(generateModularLayers: true);

                // 3. Expande NPCCatalog_Act1 (30x30 nomes, 18 arquétipos) e conecta retratos nos 6 casos fixos
                int updatedCases = UpgradeCatalogAndStoryAssets(bundle);

                if (!File.Exists(Path.GetFullPath(DemoScenePath)))
                {
                    Debug.LogWarning(
                        $"{LogPrefix} Assets do Bloco 5B preparados, mas '{DemoScenePath}' não existe. " +
                        "Execute 'Tools/Demo Ato 1/2. Criar Cena Demo_Act1' primeiro.");
                    return;
                }

                // 4. Abre Demo_Act1.unity preservando tudo e aplica as evoluções do Bloco 5B
                Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                int appliedCount = ApplyBloco5BToOpenScene(scene, bundle);

                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, DemoScenePath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (!saved)
                {
                    Debug.LogError($"{LogPrefix} Falha ao salvar '{DemoScenePath}'.");
                    return;
                }

                Debug.Log(
                    $"{LogPrefix} Bloco 5B aplicado com sucesso! " +
                    $"Fundos UI conectados: {CountNonNull(bundle.BgMainMenu, bundle.BgLedger, bundle.BgPause, bundle.BgGameOver, bundle.BgEndingFreedom, bundle.BgEndingAbyss, bundle.BgEndingBureaucracy)}/7 | " +
                    $"Retratos exclusivos conectados: {CountNonNull(bundle.PortraitKael, bundle.PortraitZulmira, bundle.PortraitValdir, bundle.PortraitArtur, bundle.PortraitOtavio, bundle.PortraitClara, bundle.PortraitHelena)}/7 | " +
                    $"Camadas modulares: {bundle.ModularFaces.Length + bundle.ModularOutfits.Length + bundle.ModularEyes.Length + bundle.ModularHair.Length + bundle.ModularDetails.Length}/31 | " +
                    $"Casos de história atualizados: {updatedCases}/6 | Ligações na cena: {appliedCount}.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} Erro ao aplicar Bloco 5B: {ex}");
            }
        }

        /// <summary>
        /// Helper chamado pelo Act1SetupTools como fallback ao reconstruir a cena.
        /// </summary>
        public static bool TryApplyExistingBloco5BAssetsToOpenScene(Scene scene)
        {
            if (!scene.IsValid())
            {
                return false;
            }

            Bloco5BAssetBundle bundle = PrepareAndLoadAllBloco5BAssets(generateModularLayers: false);
            if (bundle.BgMainMenu == null && bundle.PortraitKael == null && (bundle.ModularFaces == null || bundle.ModularFaces.Length == 0))
            {
                return false;
            }

            int applied = ApplyBloco5BToOpenScene(scene, bundle);
            return applied > 0;
        }

        private static Bloco5BAssetBundle PrepareAndLoadAllBloco5BAssets(bool generateModularLayers)
        {
            Bloco5BAssetBundle bundle = new Bloco5BAssetBundle
            {
                BgMainMenu = FindAndImportSpriteByStem(UiArtFolder, "bg_main_menu"),
                BgLedger = FindAndImportSpriteByStem(UiArtFolder, "bg_ledger"),
                BgPause = FindAndImportSpriteByStem(UiArtFolder, "bg_pause"),
                BgGameOver = FindAndImportSpriteByStem(UiArtFolder, "bg_gameover"),
                BgEndingFreedom = FindAndImportSpriteByStem(UiArtFolder, "bg_ending_freedom"),
                BgEndingAbyss = FindAndImportSpriteByStem(UiArtFolder, "bg_ending_abyss"),
                BgEndingBureaucracy = FindAndImportSpriteByStem(UiArtFolder, "bg_ending_bureaucracy"),

                PortraitKael = ImportPortraitWithTransparencyProtection("portrait_kael"),
                PortraitZulmira = ImportPortraitWithTransparencyProtection("portrait_zulmira"),
                PortraitValdir = ImportPortraitWithTransparencyProtection("portrait_valdir"),
                PortraitArtur = ImportPortraitWithTransparencyProtection("portrait_artur"),
                PortraitOtavio = ImportPortraitWithTransparencyProtection("portrait_otavio"),
                PortraitClara = ImportPortraitWithTransparencyProtection("portrait_clara"),
                PortraitHelena = ImportPortraitWithTransparencyProtection("portrait_helena"),

                ModularFaces = generateModularLayers ? GenerateModularFaces() : LoadModularArray("Mod_Face_", 5),
                ModularOutfits = generateModularLayers ? GenerateModularOutfits() : LoadModularArray("Mod_Outfit_", 6),
                ModularEyes = generateModularLayers ? GenerateModularEyes() : LoadModularArray("Mod_Eyes_", 6),
                ModularHair = generateModularLayers ? GenerateModularHair() : LoadModularArray("Mod_Hair_", 8),
                ModularDetails = generateModularLayers ? GenerateModularDetails() : LoadModularArray("Mod_Detail_", 6)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return bundle;
        }

        #region Descoberta, Importação e Flood-Fill BFS dos 7 Fundos e 7 Retratos

        private static Sprite FindAndImportSpriteByStem(string folderAssetPath, string expectedStem)
        {
            string assetPath = FindImageAssetByStem(folderAssetPath, expectedStem);
            if (string.IsNullOrEmpty(assetPath))
            {
                Debug.LogWarning($"{LogPrefix} Arte esperada '{expectedStem}' (.png/.jpg/.jpeg) não encontrada em '{folderAssetPath}'.");
                return null;
            }

            ConfigureSpriteImporter(assetPath, pixelsPerUnit: 100f);
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite ImportPortraitWithTransparencyProtection(string expectedStem)
        {
            string sourcePath = FindImageAssetByStem(PortraitsFolder, expectedStem);
            if (string.IsNullOrEmpty(sourcePath))
            {
                Debug.LogWarning($"{LogPrefix} Retrato esperado '{expectedStem}' (.png/.jpg/.jpeg) não encontrado em '{PortraitsFolder}'.");
                return null;
            }

            string fullSourcePath = Path.GetFullPath(sourcePath);
            byte[] rawBytes = File.ReadAllBytes(fullSourcePath);
            Texture2D readableTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);

            if (!readableTex.LoadImage(rawBytes))
            {
                UnityEngine.Object.DestroyImmediate(readableTex);
                ConfigureSpriteImporter(sourcePath, pixelsPerUnit: 100f);
                return AssetDatabase.LoadAssetAtPath<Sprite>(sourcePath);
            }

            int w = readableTex.width;
            int h = readableTex.height;
            Color32[] pixels = readableTex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(readableTex);

            if (HasOpaqueNearWhiteCorners(pixels, w, h))
            {
                RemoveExternalWhiteBackgroundViaBfs(pixels, w, h);

                string cleanAssetPath = $"{CleanPortraitsFolder}/{expectedStem}_clean.png";
                string cleanFullPath = Path.GetFullPath(cleanAssetPath);

                Texture2D cleanTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                cleanTex.SetPixels32(pixels);
                cleanTex.Apply();
                byte[] cleanPng = cleanTex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(cleanTex);

                File.WriteAllBytes(cleanFullPath, cleanPng);
                AssetDatabase.ImportAsset(cleanAssetPath, ImportAssetOptions.ForceSynchronousImport);
                ConfigureSpriteImporter(cleanAssetPath, pixelsPerUnit: 100f);

                Debug.Log($"{LogPrefix} Fundo branco opaco removido via BFS de bordas: '{sourcePath}' -> '{cleanAssetPath}'.");
                return AssetDatabase.LoadAssetAtPath<Sprite>(cleanAssetPath);
            }

            ConfigureSpriteImporter(sourcePath, pixelsPerUnit: 100f);
            return AssetDatabase.LoadAssetAtPath<Sprite>(sourcePath);
        }

        private static bool HasOpaqueNearWhiteCorners(Color32[] pixels, int w, int h)
        {
            if (pixels == null || w < 2 || h < 2)
            {
                return false;
            }

            int[] corners =
            {
                0,
                w - 1,
                (h - 1) * w,
                (h - 1) * w + (w - 1)
            };

            int opaqueWhiteCorners = 0;
            for (int i = 0; i < corners.Length; i++)
            {
                Color c = pixels[corners[i]];
                if (c.a > 0.90f && c.r > 0.94f && c.g > 0.94f && c.b > 0.94f)
                {
                    opaqueWhiteCorners++;
                }
            }

            return opaqueWhiteCorners >= 3;
        }

        private static void RemoveExternalWhiteBackgroundViaBfs(Color32[] pixels, int w, int h)
        {
            bool[] visited = new bool[w * h];
            Queue<int> queue = new Queue<int>(w * 4);

            // Semeia todas as bordas externas quase brancas (preservando óculos/roupas brancas internas!)
            for (int x = 0; x < w; x++)
            {
                EnqueueIfBackgroundWhite(pixels, visited, queue, x);
                EnqueueIfBackgroundWhite(pixels, visited, queue, (h - 1) * w + x);
            }

            for (int y = 1; y < h - 1; y++)
            {
                EnqueueIfBackgroundWhite(pixels, visited, queue, y * w);
                EnqueueIfBackgroundWhite(pixels, visited, queue, y * w + (w - 1));
            }

            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };

            while (queue.Count > 0)
            {
                int idx = queue.Dequeue();
                pixels[idx] = new Color32(pixels[idx].r, pixels[idx].g, pixels[idx].b, 0);

                int cx = idx % w;
                int cy = idx / w;

                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d];
                    int ny = cy + dy[d];
                    if (nx >= 0 && nx < w && ny >= 0 && ny < h)
                    {
                        EnqueueIfBackgroundWhite(pixels, visited, queue, ny * w + nx);
                    }
                }
            }
        }

        private static void EnqueueIfBackgroundWhite(Color32[] pixels, bool[] visited, Queue<int> queue, int idx)
        {
            if (visited[idx])
            {
                return;
            }

            Color32 c = pixels[idx];
            if (c.a < 15)
            {
                visited[idx] = true;
                queue.Enqueue(idx);
                return;
            }

            // Branco de fundo / anti-aliasing claro neutro
            float r = c.r / 255f;
            float g = c.g / 255f;
            float b = c.b / 255f;
            float maxC = Mathf.Max(r, Mathf.Max(g, b));
            float minC = Mathf.Min(r, Mathf.Min(g, b));

            if (r > 0.90f && g > 0.90f && b > 0.90f && (maxC - minC) < 0.08f)
            {
                visited[idx] = true;
                queue.Enqueue(idx);
            }
        }

        private static string FindImageAssetByStem(string folderAssetPath, string stem)
        {
            if (!AssetDatabase.IsValidFolder(folderAssetPath))
            {
                return null;
            }

            string fullDir = Path.GetFullPath(folderAssetPath);
            if (!Directory.Exists(fullDir))
            {
                return null;
            }

            string[] files = Directory.GetFiles(fullDir);
            for (int i = 0; i < files.Length; i++)
            {
                string ext = Path.GetExtension(files[i]).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
                {
                    continue;
                }

                string fileStem = Path.GetFileNameWithoutExtension(files[i]);
                if (string.Equals(fileStem, stem, StringComparison.OrdinalIgnoreCase))
                {
                    return $"{folderAssetPath}/{Path.GetFileName(files[i])}";
                }
            }

            return null;
        }

        private static void ConfigureSpriteImporter(string assetPath, float pixelsPerUnit)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = pixelsPerUnit;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
        }

        #endregion

        #region Aplicação na Cena Demo_Act1.unity

        private static int ApplyBloco5BToOpenScene(Scene scene, Bloco5BAssetBundle bundle)
        {
            int applied = 0;

            // 1. Fundos dos 5 Menus
            MainMenuUI mainMenu = FindInScene<MainMenuUI>(scene);
            if (mainMenu != null)
            {
                SerializedObject so = new SerializedObject(mainMenu);
                so.Update();
                applied += AssignObj(so, "mainMenuBackgroundSprite", bundle.BgMainMenu);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mainMenu);
            }

            EndOfDayLedgerUI ledger = FindInScene<EndOfDayLedgerUI>(scene);
            if (ledger != null)
            {
                SerializedObject so = new SerializedObject(ledger);
                so.Update();
                applied += AssignObj(so, "ledgerBackgroundSprite", bundle.BgLedger);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ledger);
            }

            PauseMenuUI pauseMenu = FindInScene<PauseMenuUI>(scene);
            if (pauseMenu != null)
            {
                SerializedObject so = new SerializedObject(pauseMenu);
                so.Update();
                applied += AssignObj(so, "pauseBackgroundSprite", bundle.BgPause);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pauseMenu);
            }

            GameOverUI gameOver = FindInScene<GameOverUI>(scene);
            if (gameOver != null)
            {
                SerializedObject so = new SerializedObject(gameOver);
                so.Update();
                applied += AssignObj(so, "gameOverBackgroundSprite", bundle.BgGameOver);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(gameOver);
            }

            EndingScreenUI ending = FindInScene<EndingScreenUI>(scene);
            if (ending != null)
            {
                SerializedObject so = new SerializedObject(ending);
                so.Update();
                applied += AssignObj(so, "bgEndingFreedom", bundle.BgEndingFreedom);
                applied += AssignObj(so, "bgEndingAbyss", bundle.BgEndingAbyss);
                applied += AssignObj(so, "bgEndingBureaucracy", bundle.BgEndingBureaucracy);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ending);
            }

            // 2. Retrato de Kael no Briefing
            KaelBriefingController kael = FindInScene<KaelBriefingController>(scene);
            if (kael != null && bundle.PortraitKael != null)
            {
                SerializedObject so = new SerializedObject(kael);
                so.Update();
                applied += AssignObj(so, "kaelPortraitSprite", bundle.PortraitKael);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(kael);
            }

            // 3. ModularPortraitView na Cabine (Zona A -> Soul_Silhouette atrás do vidro aramado)
            Act1ShiftManager shiftManager = FindInScene<Act1ShiftManager>(scene);
            Transform silhouetteTf = FindTransform(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Soul_Silhouette");
            if (silhouetteTf != null)
            {
                silhouetteTf.localPosition = new Vector3(0f, -0.35f, -0.04f);

                SpriteRenderer headSr = FindTransform(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Soul_Silhouette/Silhouette_Head")?.GetComponent<SpriteRenderer>();
                SpriteRenderer shouldersSr = FindTransform(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Soul_Silhouette/Silhouette_Shoulders")?.GetComponent<SpriteRenderer>();
                if (headSr != null)
                {
                    headSr.enabled = false;
                    EditorUtility.SetDirty(headSr);
                }
                if (shouldersSr != null)
                {
                    shouldersSr.enabled = false;
                    EditorUtility.SetDirty(shouldersSr);
                }

                // Garante que o vidro aramado fique na frente dos retratos (orders 9 e 10)
                SpriteRenderer tintSr = FindTransform(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Window_GlassTint")?.GetComponent<SpriteRenderer>();
                SpriteRenderer wireSr = FindTransform(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Window_WiredGlassOverlay")?.GetComponent<SpriteRenderer>();
                if (tintSr != null)
                {
                    tintSr.sortingOrder = 9;
                    EditorUtility.SetDirty(tintSr);
                }
                if (wireSr != null)
                {
                    wireSr.sortingOrder = 10;
                    EditorUtility.SetDirty(wireSr);
                }

                ModularPortraitView portraitView = silhouetteTf.GetComponent<ModularPortraitView>();
                if (portraitView == null)
                {
                    portraitView = silhouetteTf.gameObject.AddComponent<ModularPortraitView>();
                }

                SerializedObject pvSo = new SerializedObject(portraitView);
                pvSo.Update();
                AssignObj(pvSo, "gameManager", shiftManager);
                AssignSpriteArray(pvSo, "baseFaces", bundle.ModularFaces);
                AssignSpriteArray(pvSo, "outfits", bundle.ModularOutfits);
                AssignSpriteArray(pvSo, "eyesExpressions", bundle.ModularEyes);
                AssignSpriteArray(pvSo, "hairAndHats", bundle.ModularHair);
                AssignSpriteArray(pvSo, "details", bundle.ModularDetails);
                pvSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(portraitView);
                applied += 6;
            }

            // 4. Remover placa spoiler da Balança do Pesar (Zona B)
            Transform scaleLegendBg = FindTransform(scene, "ZoneB_WeighingScaleArea/WeighingScale/Scale_LegendPlateBg");
            if (scaleLegendBg != null)
            {
                scaleLegendBg.gameObject.SetActive(false);
                EditorUtility.SetDirty(scaleLegendBg.gameObject);
            }
            Transform scaleLegendTxt = FindTransform(scene, "ZoneB_WeighingScaleArea/WeighingScale/Scale_LegendPlate");
            if (scaleLegendTxt != null)
            {
                scaleLegendTxt.gameObject.SetActive(false);
                EditorUtility.SetDirty(scaleLegendTxt.gameObject);
            }

            // 5. Memorando de Diretriz do Dia (DayDirectiveMemoUI) conectado no Act1ShiftManager
            DayDirectiveMemoUI memoUi = FindInScene<DayDirectiveMemoUI>(scene);
            if (memoUi == null)
            {
                GameObject memoObj = new GameObject("UI_DayDirectiveMemo");
                SceneManager.MoveGameObjectToScene(memoObj, scene);
                memoUi = memoObj.AddComponent<DayDirectiveMemoUI>();
                EditorUtility.SetDirty(memoUi);
            }

            if (shiftManager != null)
            {
                SerializedObject gmSo = new SerializedObject(shiftManager);
                gmSo.Update();
                applied += AssignObj(gmSo, "dayDirectiveMemo", memoUi);
                gmSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(shiftManager);
            }

            return applied;
        }

        #endregion

        #region Expansão do Catálogo (30x30 nomes, 18 arquétipos) & Retratos dos 6 Casos Fixos

        private static int UpgradeCatalogAndStoryAssets(Bloco5BAssetBundle bundle)
        {
            string catalogPath = $"{Act1AssetsFolder}/NPCCatalog_Act1.asset";
            NPCCatalogSO catalog = AssetDatabase.LoadAssetAtPath<NPCCatalogSO>(catalogPath);
            if (catalog != null)
            {
                PopulateExpandedCatalog(catalog);
                Act1NpcPortraitSyncTool.SyncIntoCatalog(catalog, runBfsCleanupAndImport: false, out _, out _, out _, out _, out _);
                EditorUtility.SetDirty(catalog);
            }
            else
            {
                Debug.LogWarning($"{LogPrefix} '{catalogPath}' não encontrado para expansão.");
            }

            int updated = 0;
            updated += AssignPortraitToStoryAsset($"{Act1AssetsFolder}/Story01_Day1_Zulmira.asset", bundle.PortraitZulmira, adjustValdirForDay1: false);
            updated += AssignPortraitToStoryAsset($"{Act1AssetsFolder}/Story02_Day1_Valdir.asset", bundle.PortraitValdir, adjustValdirForDay1: true);
            updated += AssignPortraitToStoryAsset($"{Act1AssetsFolder}/Story03_Day2_Artur.asset", bundle.PortraitArtur, adjustValdirForDay1: false);
            updated += AssignPortraitToStoryAsset($"{Act1AssetsFolder}/Story04_Day2_Otavio.asset", bundle.PortraitOtavio, adjustValdirForDay1: false);
            updated += AssignPortraitToStoryAsset($"{Act1AssetsFolder}/Story05_Day3_Clara.asset", bundle.PortraitClara, adjustValdirForDay1: false);
            updated += AssignPortraitToStoryAsset($"{Act1AssetsFolder}/Story06_Day3_Helena.asset", bundle.PortraitHelena, adjustValdirForDay1: false);

            AssetDatabase.SaveAssets();
            return updated;
        }

        private static int AssignPortraitToStoryAsset(string assetPath, Sprite portrait, bool adjustValdirForDay1)
        {
            SoulCaseData data = AssetDatabase.LoadAssetAtPath<SoulCaseData>(assetPath);
            if (data == null)
            {
                Debug.LogWarning($"{LogPrefix} Caso de história '{assetPath}' não encontrado.");
                return 0;
            }

            if (portrait != null)
            {
                data.customPortrait = portrait;
            }

            // Rebalanceamento Dia 1: Valdir é julgado sem balança/relíquia cruzando Certidão x Relatório Ferroviário
            if (adjustValdirForDay1)
            {
                data.certificateSummary =
                    "Óbito por impacto ferroviário às 05:42 no Ramal Sul (Km 19).\n" +
                    "Relatado desvio voluntário do Trem 04 para o desvio morto da pedreira.\n" +
                    "Constam danos estruturais à composição nº 118.";

                data.secondaryDocTitle = "INQUÉRITO DA REDE FERROVIÁRIA — RAMAL SUL";
                data.secondaryDocBody =
                    "<b>Caixa-preta & Manômetro:</b> Freios rompidos na descida de 05:38. Trem 04 carregava <b>120 passageiros</b>.\n" +
                    "<b>Parecer do Pátio:</b> Ao puxar a chave para o desvio morto, o maquinista evitou colisão frontal com o expresso escolar.\n" +
                    "<b>Registro de Vítimas:</b> 0 passageiros feridos; apenas o maquinista permaneceu na cabine até o choque.";

                data.decisiveClause = "evitou colisão frontal com o expresso escolar";
                data.openingDialogue = "Eu não tinha como parar os freios na descida... só deu tempo de jogar a alavanca pro desvio vazio.";
                data.inspectReactionDialogue = "Os cento e vinte passageiros saíram ilesos? Então valeu cada segundo naquela cabine.";
            }

            EditorUtility.SetDirty(data);
            return 1;
        }

        private static void PopulateExpandedCatalog(NPCCatalogSO catalog)
        {
            catalog.firstNames.Clear();
            string[] firstNames =
            {
                "Joaquim", "Sebastião", "Benedita", "Antônio", "Geraldo", "Teresinha", "Raimundo", "Conceição", "Osvaldo", "Margarida",
                "Vicente", "Lourdes", "Hélio", "Alzira", "Cláudio", "Neusa", "Eurico", "Iracema", "Waldemar", "Dalva",
                "Ademar", "Eunice", "Nivaldo", "Marlene", "Orlando", "Zilda", "Afonso", "Sônia", "Arlindo", "Célia"
            };
            float[] fnWeights =
            {
                1.3f, 1.2f, 1.1f, 1.4f, 1.1f, 1.0f, 1.2f, 1.0f, 1.1f, 0.95f,
                1.1f, 1.0f, 1.0f, 0.9f, 1.0f, 0.95f, 0.85f, 0.9f, 0.9f, 1.0f,
                1.0f, 0.95f, 0.9f, 1.1f, 1.0f, 0.95f, 1.0f, 1.1f, 0.9f, 1.0f
            };
            for (int i = 0; i < firstNames.Length; i++)
            {
                catalog.firstNames.Add(new WeightedNameEntry
                {
                    value = firstNames[i],
                    weight = fnWeights[i],
                    gender = Act1NpcPortraitSyncTool.ClassifyFirstName(firstNames[i])
                });
            }

            catalog.lastNames.Clear();
            string[] lastNames =
            {
                "Ferreira", "Cardoso", "Barbosa", "Monteiro", "Teixeira", "Almeida", "Batista", "Siqueira", "Pacheco", "Ribeiro",
                "Fonseca", "Pinheiro", "Rezende", "Soares", "Peixoto", "Camargo", "Gomes", "Andrade", "Machado", "Moreira",
                "Cavalcanti", "Borges", "Moraes", "Nascimento", "Azevedo", "Freitas", "Bittencourt", "Santana", "Duarte", "Lopes"
            };
            float[] lnWeights =
            {
                1.3f, 1.1f, 1.2f, 1.1f, 1.0f, 1.25f, 1.1f, 0.95f, 1.0f, 1.2f,
                1.0f, 1.0f, 0.95f, 1.15f, 0.9f, 1.0f, 1.2f, 1.1f, 1.0f, 1.1f,
                0.9f, 1.0f, 1.0f, 1.1f, 0.95f, 1.05f, 0.85f, 1.1f, 1.0f, 1.2f
            };
            for (int i = 0; i < lastNames.Length; i++)
            {
                catalog.lastNames.Add(new WeightedNameEntry { value = lastNames[i], weight = lnWeights[i] });
            }

            catalog.archetypes.Clear();

            // === 8 ARQUÉTIPOS INVESTIGATIVOS DO DIA 1 (Cruzamento Certidão × Extrato Anexo) ===
            catalog.archetypes.Add(MakeArchetype(
                "Day1_HonestShoemaker", 1.5f, 1, "Sapateiro",
                "Falecimento natural aos 72 anos em domicílio na Vila Operária (14/04/1966).\nCausa mortis: insuficiência cardíaca crônica.\nSem histórico criminal registrado.",
                "EXTRATO PAROQUIAL E CIVIL",
                "<b>Atas de 14/04/1966:</b> Médico de plantão atesta óbito natural em casa às 21h.\n<b>Vizinhança:</b> Pagou todas as dívidas do aluguel e doou as ferramentas à oficina comunitária.",
                "óbito natural em casa", "", KarmicWeightType.Neutral, VerdictType.Reencarnacao,
                "Ficou alguma pendência na oficina?", "Nenhuma, inspetor. Deixei tudo quitado e as fôrmas de madeira limpas.",
                "Gostaria de voltar à oficina?", "Se a fila permitir, ainda tenho gosto pelo ofício.",
                "Boa tarde, inspetor. Trouxe meus papéis dobrados na pasta.", "Tudo certo nos dois papéis, não devo nada a ninguém.",
                "Muito obrigado, inspetor! Que o próximo par de sapatos saia direito.", "Se a Diretoria achar justo, eu aguardo meu retorno.", "Eu nunca furtei nem enganei ninguém naquela vila!"));

            catalog.archetypes.Add(MakeArchetype(
                "Day1_HeroicFirefighter", 1.2f, 1, "Bombeiro Voluntário",
                "Asfixia por fumaça severa no incêndio do Orfanato Santa Luzia (09/09/1967).\nEntrou no prédio já evacuado segundo boato inicial.",
                "BOLETIM DO CORPO DE BOMBEIROS",
                "<b>Relatório Oficial nº 88:</b> O boato de prédio vazio era falso — <b>{NAME}</b> retornou ao 2º pavimento em chamas para retirar duas crianças presas no dormitório.\n<b>Testemunha (Madre Superiora):</b> Entregou as crianças pela janela segundos antes do teto ceder.",
                "retirar duas crianças presas no dormitório", "Apito de Latão Chamuscado", KarmicWeightType.AltruisticLevitation, VerdictType.Repouso,
                "Por que entrou depois do alarme?", "Havia duas crianças chorando no andar de cima que ninguém tinha ouvido.",
                "Arrepende-se de não ter recuado?", "Jamais. Só me arrependo de não ter fôlego pra voltar uma terceira vez.",
                "A fumaça ainda arde na garganta, inspetor... as crianças estão bem?", "Leia o boletim anexo: a Madre anotou os nomes dos pequenos.",
                "Que Deus abençoe essas crianças. Obrigado pelo descanso.", "Voltar? Se precisar salvar alguém de novo, eu entro no fogo.", "Morrer salvando inocentes merece punição neste lugar?!"));

            catalog.archetypes.Add(MakeArchetype(
                "Day1_AlibiContradictionClerk", 1.2f, 1, "Tesoureiro Municipal",
                "Declara morte acidental por queda na escada da Prefeitura em <b>12/06/1967 às 14:00</b>.\nAlega que assinava guias de férias no 2º andar.",
                "REGISTRO DE PONTO E DELEGACIA",
                "<b>CONTRADIÇÃO DE DATA/HORA:</b> Cartão de ponto aponta saída às <b>11:00</b> e o prédio estava fechado em reforma no dia 12/06.\n<b>Inquérito:</b> {NAME} desviou verba da merenda escolar e caiu enquanto fugia pelos fundos com maleta em espécie.",
                "desviou verba da merenda escolar", "Carimbo de Tesouraria", KarmicWeightType.HeavyGuilt, VerdictType.Expurgo,
                "Onde estava às 14h de 12/06?", "Na minha sala, assinando processos! Foi um acidente estúpido.",
                "Por que o prédio constava fechado?", "Ah... esqueceram de atualizar a portaria! Não olhe o livro de ponto!",
                "Houve um mal-entendido burocrático no meu acidente, inspetor.", "Esse extrato da delegacia está cheio de intrigas de oposição!",
                "Que alívio! Sabia que um colega burocrata entenderia.", "Reencarnar? Muito melhor que responder processo lá embaixo!", "Não! A prefeitura inteira fazia igual! Você não pode me expurgar!"));

            catalog.archetypes.Add(MakeArchetype(
                "Day1_FloodBoatman", 1.1f, 1, "Barqueiro Fluvial",
                "Afogamento na cheia do Rio Piracicaba em 22/01/1965.\nA embarcação transportava carga particular no momento do naufrágio.",
                "TERMO DA CAPITANIA DOS PORTOS",
                "<b>Correção do Termo nº 14:</b> A carga foi lançada ao rio por <b>{NAME}</b> para abrir espaço na canoa e resgatar <b>6 ribeirinhos ilhados</b> no telhado.\n<b>Sobreviventes:</b> Assinam abaixo-assinado confirmando que {NAME} empurrou o último idoso para a margem antes da correnteza levá-lo.",
                "resgatar 6 ribeirinhos ilhados", "Remo Partido", KarmicWeightType.AltruisticLevitation, VerdictType.Repouso,
                "O que fez com a carga paga?", "Joguei tudo na água. Madeira não vale mais que seis vidas no telhado.",
                "Sabia que a canoa não aguentaria sete?", "Sabia. Por isso saltei na margem rasa e empurrei o casco.",
                "Minha roupa ainda pinga barro daquela cheia, inspetor.", "Veja as seis assinaturas no verso do termo da Capitania.",
                "Enfim terra firme e descanso. Muito obrigado.", "Se voltar pro rio, faço a mesma travessia outra vez.", "Arrisquei tudo por seis pessoas e esse é o seu julgamento?!"));

            catalog.archetypes.Add(MakeArchetype(
                "Day1_QuackDoctor", 1.15f, 1, "Boticário",
                "Óbito por infarto em consultório particular.\nFicha declara atendimento filantrópico aos pobres do bairro.",
                "AUTO DE APREENSÃO SANITÁRIA",
                "<b>Prova Material:</b> Rótulos de vidro apreendidos contendo <b>água com açúcar e corante</b> vendidos como cura para tuberculose a preço de ouro.\n<b>Depoimento de 3 viúvas:</b> Hipotecaram móveis para pagar frascos falsificados.",
                "vendidos como cura para tuberculose", "Frasco Adulterado", KarmicWeightType.HeavyGuilt, VerdictType.Expurgo,
                "Por que os frascos tinham açúcar?", "O efeito placebo acalma o paciente! Nunca fiz mal a ninguém!",
                "E as hipotecas das viúvas?", "Cada um sabe quanto vale a própria esperança, inspetor...",
                "Sempre fui um homem de posses respeitado na praça, inspetor.", "Esse auto sanitário foi perseguição de médicos invejosos!",
                "Justiça! Um comerciante visionário merece paz!", "Se eu voltar, abro outra botica maior ainda.", "Malditos fiscais! Água açucarada não mata ninguém!"));

            catalog.archetypes.Add(MakeArchetype(
                "Day1_SeamstressHonest", 1.3f, 1, "Lavadeira",
                "Falecimento por pneumonia aos 68 anos no Hospital Santa Casa (03/11/1966).\nToda a documentação hospitalar confere com o registro civil.",
                "CADERNO DA SANTA CASA",
                "<b>Prontuário:</b> Internada por 4 dias após pegar chuva entregando roupas.\n<b>Observação Social:</b> Vida simples de trabalho honesto; deixou duas filhas criadas e nenhuma dívida pendente.",
                "nenhuma dívida pendente", "", KarmicWeightType.Neutral, VerdictType.Reencarnacao,
                "Deixou algum recado às filhas?", "Apenas que não deixem a tábua de lavar apodrecer no quintal.",
                "Está em paz com a vida que levou?", "Cansada das mãos, mas de consciência limpa.",
                "Desculpe a letra tremida no papel, inspetor, é do frio.", "Tudo conferido entre a certidão e a Santa Casa, senhor.",
                "Descanso? Não esperava tamanha graça, muito obrigada.", "Que bom poder voltar e abraçar minhas netas lá fora!", "Mas eu nunca roubei uma agulha sequer na vida!"));

            catalog.archetypes.Add(MakeArchetype(
                "Day1_FakeWitness", 1.05f, 1, "Escrevente",
                "Morte por acidente de bonde na Praça da Sé.\nDeclara nunca ter respondido a processo ético no cartório.",
                "CORREGEDORIA DO CARTÓRIO",
                "<b>CONTRADIÇÃO DE REGISTRO:</b> Processo Disciplinar nº 309-B (suspenso por morte) comprova que <b>{NAME}</b> falsificou escritura pública mediante propina, deixando uma família de colonos despejada sob chuva.",
                "falsificou escritura pública mediante propina", "Tinteiro de Cartório", KarmicWeightType.HeavyGuilt, VerdictType.Expurgo,
                "O nome na escritura 309-B é seu?", "Eu apenas bati o carimbo que o mandante ordenou!",
                "Recebeu pagamento extra fora do livro?", "Um escrevente ganha pouco... ninguém olhava aqueles sítios!",
                "Sou funcionário público como o senhor, colega. Certidão limpinha!", "Essas anotações da Corregedoria são intriga de rival!",
                "Colegas de carimbo sempre se protegem. Agradecido.", "Se voltar ao cartório, sumo com o livro antes!", "Você também vive de carimbo e me manda pro Expurgo?!"));

            catalog.archetypes.Add(MakeArchetype(
                "Day1_RailGuardCommon", 1.25f, 1, "Vigia Noturno",
                "Parada cardíaca durante ronda no depósito municipal aos 61 anos (18/05/1968).\nSem ocorrências policiais ou elogios excepcionais.",
                "LIVRO DE RONDA DO DEPÓSITO",
                "<b>Assinaturas de Turno:</b> Bateu o ponto em todos os horários das 22h às 05h.\n<b>Conferência de Estoque:</b> Cadeados intactos; nenhum furto nem ato heroico registrado.",
                "nenhum furto nem ato heroico registrado", "", KarmicWeightType.Neutral, VerdictType.Reencarnacao,
                "Aconteceu algo estranho naquela noite?", "Só a garoa fina e o apito do trem das quatro horas.",
                "Sente falta da lanterna?", "Ela pesava na mão, mas dava propósito às madrugadas.",
                "Boa noite, inspetor. O livro de ronda está todo assinado.", "Pode bater as horas no livro com a certidão, tudo certo.",
                "Descanso eterno depois de trinta anos de ronda? Que bênção.", "Obrigado, inspetor. Seguimos em frente no ciclo.", "Expurgo?! Eu só vigiei cadeados a vida inteira!"));

            // === 6 ARQUÉTIPOS DO DIA 2 (Balança + Relíquias + Tinta + Interfone) ===
            catalog.archetypes.Add(MakeArchetype(
                "Day2_GuiltyAccountant", 1.15f, 2, "Contador",
                "Infarto em escritório particular.\nDeclara prestação regular de contas para associação de aposentados.",
                "LIVRO CAIXA DA ASSOCIAÇÃO",
                "<b>Conferência:</b> Desaparecimento de 140 mil cruzeiros do fundo previdenciário sem justificativa.\n<b>Nota:</b> Saldo pessoal de {NAME} multiplicou-se no mesmo trimestre.",
                "Desaparecimento de 140 mil cruzeiros", "Anel de Ouro com Rubi", KarmicWeightType.HeavyGuilt, VerdictType.Expurgo,
                "Para onde foi o dinheiro dos idosos?", "Investimentos de alto risco... qualquer um poderia ter errado!",
                "Por que comprou ouro no mesmo mês?", "Para proteger meu patrimônio da inflação!",
                "Tudo foi contabilizado dentro da lei, inspetor.", "Esse anel é herança de família, não precisa pesar!",
                "Excelente decisão! O dinheiro bem aplicado merece paz.", "Se voltar, recupero tudo na bolsa!", "Você não entende nada de contabilidade! Isso é injusto!"));

            catalog.archetypes.Add(MakeArchetype(
                "Day2_ClandestinePharmacist", 1.2f, 2, "Farmacêutico",
                "Cassado por violar o controle oficial de estoque de antibióticos.",
                "CADERNO DE RECEITAS DA VILA",
                "<b>Auditoria do Posto:</b> Desviou 42 ampolas da cota federal.\n<b>Tarja na Certidão:</b> Requer Tinta Reveladora para verificar o destino real dos frascos.",
                "violar o controle oficial de estoque", "Frasco de Penicilina Sem Rótulo", KarmicWeightType.HeavyGuilt, VerdictType.Repouso,
                "Sabia que falsificar o livro era crime?", "Sabia. E carrego a culpa de ter falsificado os livros de entrada.",
                "Para quem entregou os antibióticos?", "Para as crianças do cortiço que morriam de pneumonia sem dinheiro.",
                "Sei que violei o regulamento, inspetor. Mas olhe além do que está riscado.", "Carrego a culpa da fraude... mas não me arrependo de salvar aquelas vidas.",
                "Sua compaixão honra este tribunal, inspetor. Muito obrigado.", "Se voltar, continuarei preparando remédio pra quem não pode pagar.", "Salvei vidas com aqueles frascos e o senhor me condena?!",
                hasRedacted: true,
                hiddenRedactedTemplate: "Registro real: distribuía antibióticos gratuitamente às famílias do cortiço durante surto de pneumonia sem cobrar um centavo."));

            catalog.archetypes.Add(MakeArchetype(
                "Day2_SilencedJournalist", 1.1f, 2, "Jornalista",
                "Atropelado na saída da gráfica; respondia a processo administrativo por desacato.",
                "LAUDA DE IMPRENSA APREENDIDA",
                "<b>Nota da Redação:</b> {NAME} levava provas fotográficas sobre despejo de resíduos tóxicos no reservatório da cidade.\n<b>Tarja na Certidão:</b> Verifique o conteúdo suprimido.",
                "respondia a processo administrativo por desacato", "Caderno de Notas Queimado", KarmicWeightType.AltruisticLevitation, VerdictType.Repouso,
                "Por que estava sob processo?", "Porque incomodei gente poderosa demais antes de fechar a edição.",
                "Publicaria a matéria mesmo ameaçado?", "Sem hesitar. A população precisava saber o que estava na água.",
                "Eles tentaram apagar até meu nome do registro de óbito.", "Aí está a matéria inteira. Agora o veredito é com o senhor.",
                "Pelo menos aqui embaixo a verdade ganhou primeira página. Obrigado.", "Se voltar à redação, começo a investigar tudo de novo.", "Eles compraram até o Além?! Que tribunal é este?!",
                hasRedacted: true,
                hiddenRedactedTemplate: "Prova revelada: denunciou despejo ilegal de resíduos tóxicos no reservatório da cidade antes de falecer."));

            catalog.archetypes.Add(MakeArchetype(
                "Day2_ForgedPensionClerk", 1.1f, 2, "Chefe de Arquivo",
                "Queda acidental em escadaria após aposentadoria.\nRecebeu medalha por 25 anos de serviço exemplar.",
                "ARQUIVO CONFIDENCIAL DO SETOR",
                "<b>Suspeita Interna:</b> Extravio recorrente de requerimentos de viúvas de operários.\n<b>Tarja:</b> Aplique Tinta Reveladora na observação final.",
                "Extravio recorrente de requerimentos", "Chave de Arquivo Enferrujada", KarmicWeightType.HeavyGuilt, VerdictType.Expurgo,
                "Por que havia pastas trancadas na sua gaveta?", "Eram só processos antigos fora do prazo regulamentar...",
                "Cobrou taxas por fora das requerentes?", "Quem tinha pressa que pagasse pelo desarquivamento!",
                "Tenho medalha de bons serviços, colega!", "Essa chave só abria o armário de formulários!",
                "Obrigado! Burocratas sempre se entendem.", "Deixe-me voltar que eu organizo tudo!", "Não! Eu cumpria os prazos do regulamento!",
                hasRedacted: true,
                hiddenRedactedTemplate: "Confissão oculta: destruía pedidos de pensão de viúvas pobres para vender os benefícios no mercado paralelo."));

            catalog.archetypes.Add(MakeArchetype(
                "Day2_MidwifeNurse", 1.15f, 2, "Parteira",
                "Falecimento por exaustão após 40 horas seguidas de atendimento em vila rural isolada.",
                "LIVRO DE NASCIMENTOS DA VILA",
                "<b>Registro Local:</b> Atravessou ponte interditada durante tempestade para socorrer parto de risco sem cobrar honorários.",
                "atravessou ponte interditada durante tempestade", "Chave de Arquivo da Clínica", KarmicWeightType.AltruisticLevitation, VerdictType.Repouso,
                "Por que foi sozinha na tempestade?", "Não havia médico na serra e a mãe não aguentaria até amanhecer.",
                "Conseguiu salvar mãe e filho?", "Os dois choraram juntos antes de eu cair na estrada de volta.",
                "Minhas mãos ainda tremem do frio da serra, inspetor.", "O livro da vila guarda o nome de cada criança que ajudei a nascer.",
                "Finalmente posso fechar os olhos em paz. Obrigada.", "Se voltar, parto de novo na mesma hora se chamarem.", "Punida por atender uma mãe sozinha na chuva?!"));

            catalog.archetypes.Add(MakeArchetype(
                "Day2_TypistCommon", 1.2f, 2, "Datilógrafa",
                "Pneumonia aguda no inverno de 1968.\nTrabalhou por 19 anos no setor de cartas registradas sem advertências.",
                "FOLHA DE PONTO DO CORREIO",
                "<b>Conduta Funcional:</b> Pontualidade constante; nenhum extravio e nenhuma condecoração extraordinária.\n<b>Relíquia:</b> Objeto pessoal retido para conferência na balança.",
                "nenhum extravio", "Relógio de Pulso Simples", KarmicWeightType.Neutral, VerdictType.Reencarnacao,
                "Gostava das máquinas do correio?", "O barulho das teclas me fazia companhia nos dias cinzentos.",
                "Ficou algo por resolver?", "Só queria mandar uma última carta pra minha irmã.",
                "Boa tarde, senhor. Conferi todas as páginas antes de entrar.", "Pode pesar o relógio, ele nunca atrasou um minuto.",
                "Descanso? Não sei se fiz tanto assim, mas agradeço.", "Obrigada, inspetor. Estou pronta para recomeçar.", "Por que o Expurgo?! Eu só datilografei cartas comuns!"));

            // === 4 ARQUÉTIPOS DO DIA 3 (Auditoria 1968 & Alta Pressão) ===
            catalog.archetypes.Add(MakeArchetype(
                "Day3_FireWhistleblower", 1.1f, 3, "Arquivista Auxiliar",
                "Desaparecido durante o incêndio do Arquivo Municipal de Dezembro de 1968.",
                "BOLETIM DE OCORRÊNCIA DE 1968",
                "<b>Registro Policial:</b> Suspeito de tentar furtar livros na madrugada do sinistro.\n<b>Tarja:</b> Aplicar Tinta Reveladora com máxima urgência.",
                "tentar furtar livros na madrugada", "Caderno Queimado do Arquivo", KarmicWeightType.HeavyGuilt, VerdictType.Repouso,
                "O que fazia no Arquivo de madrugada?", "Tentei tirar as caixas com nomes reais antes que os homens de terno jogassem gasolina!",
                "Viu alguém iniciando o fogo?", "Vi um inspetor assinando ordens no corredor enquanto as chamas subiam...",
                "Eles queimaram o prédio inteiro pra apagar o que sabíamos em 1968!", "Use a tinta na tarja! Você precisa ler quem mandou queimar!",
                "Obrigado por salvar minha verdade das cinzas de 1968.", "Se voltar, levo as cópias direto pra imprensa!", "Você também vai queimar minha ficha como fizeram em 68?!",
                hasRedacted: true,
                hiddenRedactedTemplate: "Ato real: salvou as fichas de 14 famílias perseguidas retirando-as do incêndio antes de asfixiar no porão."));

            catalog.archetypes.Add(MakeArchetype(
                "Day3_ArsonContractor", 1.15f, 3, "Zelador Terceirizado",
                "Sufocamento por monóxido de carbono em depósito fechado (Dezembro de 1968).\nFicha oficial indica falha acidental em caldeira.",
                "ORDEM DE SERVIÇO — 1968",
                "<b>Nota Fiscal Anexa:</b> Compra de 6 galões de querosene na véspera do incêndio municipal.\n<b>Tarja:</b> Confira o despacho oculto.",
                "Compra de 6 galões de querosene", "Chave Mestra do Porão 1968", KarmicWeightType.HeavyGuilt, VerdictType.Expurgo,
                "Para que comprou seis galões de querosene?", "Para limpeza de peças pesadas! Eu só cumpria ordem superior!",
                "Sabia que havia gente trancada no arquivo?", "Disseram que o turno já tinha encerrado... eu recebi dobrado pra trancar a porta!",
                "Foi acidente de caldeira, inspetor! Carimbe logo!", "Essa chave não abre nada importante, pode deixar!",
                "Excelente! Cumprir ordens sempre recompensa!", "Se voltar, nunca mais chego perto de um galão!", "Eu só segui ordens da chefia! Não me jogue no abismo!",
                hasRedacted: true,
                hiddenRedactedTemplate: "Depoimento interceptado: recebeu propina para trancar as saídas do Arquivo Municipal antes de atear fogo em 1968."));

            catalog.archetypes.Add(MakeArchetype(
                "Day3_CorruptInspector", 1.0f, 3, "Fiscal de Obras",
                "Desabamento de galpão interditado na Zona Portuária.\nLaudo inicial aponta tempestade atípica.",
                "LAUDO DE ENGENHARIA CIVIL",
                "<b>Perícia Técnica:</b> O galpão tinha rachaduras fatais ignoradas após assinatura de alvará irregular.\n<b>Tarja:</b> Desvendar nota confidencial.",
                "alvará irregular", "Anel Dourado de Engenheiro", KarmicWeightType.HeavyGuilt, VerdictType.Expurgo,
                "Assinou o alvará mesmo com as vigas podres?", "A construtora garantiu que segurava até a inauguração!",
                "Quantos operários dormiam no galpão?", "Não era minha função contar operários à noite!",
                "A chuva derrubou aquele teto, não minha caneta!", "Pode pesar meu anel, sou engenheiro diplomado!",
                "Finalmente alguém que entende riscos de obra!", "Se voltar, serei mais rigoroso nos contratos.", "A culpa foi da empreiteira! Não minha!",
                hasRedacted: true,
                hiddenRedactedTemplate: "Nota bancária oculta: recebeu comissão ilícita para liberar alvará de galpão condenado onde morreram 9 operários."));

            catalog.archetypes.Add(MakeArchetype(
                "Day3_NurseCommonDay3", 1.15f, 3, "Técnico de Raio-X",
                "Falecimento por doença pulmonar ocupacional após 22 anos no Hospital Central.\nFicha limpa, sem infrações nem atos heroicos extraordinários.",
                "PRONTUÁRIO OCUPACIONAL",
                "<b>Histórico Funcional:</b> Turnos regulares, relatórios precisos, colegas o descrevem como silencioso e correto.\n<b>Relíquia:</b> Crachá metálico do hospital para conferência.",
                "relatórios precisos", "Crachá Metálico do Hospital", KarmicWeightType.Neutral, VerdictType.Reencarnacao,
                "Trabalhou em dezembro de 1968?", "Sim, fiz algumas radiografias de queimados daquela noite triste.",
                "Reconheceu alguém do Arquivo Municipal?", "Lembro de uma mulher ferida gritando um nome... acho que era Gabriel.",
                "Boa tarde, inspetor. Não tenho pressa na fila.", "Esse crachá me acompanhou por vinte e dois anos.",
                "Descanso eterno é mais do que pedi. Obrigado.", "Obrigado, inspetor. Espero voltar em tempos mais calmos.", "Por que o Expurgo? Apenas revelei chapas médicas toda a vida!"));
        }

        private static CaseArchetypeEntry MakeArchetype(
            string id,
            float weight,
            int minDay,
            string occupation,
            string certTemplate,
            string secTitle,
            string secTemplate,
            string decisiveClause,
            string relicName,
            KarmicWeightType karmicWeight,
            VerdictType expectedVerdict,
            string q1,
            string a1,
            string q2,
            string a2,
            string opening,
            string inspect,
            string onRepouso,
            string onReenc,
            string onExpurgo,
            bool hasRedacted = false,
            string hiddenRedactedTemplate = "")
        {
            return new CaseArchetypeEntry
            {
                archetypeId = id,
                weight = weight,
                minDayRequired = minDay,
                occupation = occupation,
                certificateTemplate = certTemplate,
                hasRedactedText = hasRedacted,
                hiddenRedactedTemplate = hiddenRedactedTemplate,
                secondaryDocTitle = secTitle,
                secondaryDocTemplate = secTemplate,
                decisiveClauseTemplate = decisiveClause,
                relicName = relicName,
                karmicWeight = karmicWeight,
                expectedVerdict = expectedVerdict,
                baseRewardCredits = 10,
                intercomQ1 = q1,
                intercomA1 = a1,
                intercomQ2 = q2,
                intercomA2 = a2,
                openingLine = opening,
                inspectReaction = inspect,
                verdictReaction = expectedVerdict == VerdictType.Repouso ? onRepouso : (expectedVerdict == VerdictType.Expurgo ? onExpurgo : onReenc),
                reactionOnRepouso = onRepouso,
                reactionOnReencarnacao = onReenc,
                reactionOnExpurgo = onExpurgo
            };
        }

        #endregion

        #region Gerador Modular Paper-Doll (31 Camadas Pixel Art 64x64)

        private static Sprite[] GenerateModularFaces()
        {
            Sprite[] arr = new Sprite[5];
            for (int style = 0; style < 5; style++)
            {
                const int w = 64;
                const int h = 64;
                Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

                // Pescoço base em cinza claro modulável (colorido por SkinTones)
                DrawFilledRect(px, w, h, 27, 16, 10, 12, ColLightNeutral);
                DrawFilledRect(px, w, h, 27, 23, 10, 3, ColMidNeutral);

                float rx = style == 1 ? 12.5f : (style == 2 ? 9.5f : 11.0f); // Redondo vs afilado vs padrão
                float ry = style == 3 ? 15.0f : 13.5f;
                float cy = 38.0f;

                for (int y = 20; y < 56; y++)
                {
                    for (int x = 14; x < 50; x++)
                    {
                        float nx = (x - 32f) / rx;
                        float ny = (y - cy) / ry;
                        if (style == 4 && y < 34) // Queixo quadrado
                        {
                            nx *= 0.88f;
                        }
                        if (nx * nx + ny * ny <= 1.0f)
                        {
                            bool shaded = x > 36 || y < 29;
                            px[y * w + x] = shaded ? ColMidNeutral : ColLightNeutral;
                        }
                    }
                }

                // Orelhas
                DrawFilledRect(px, w, h, Mathf.RoundToInt(32f - rx) - 2, 34, 3, 6, ColMidNeutral);
                DrawFilledRect(px, w, h, Mathf.RoundToInt(32f + rx), 34, 3, 6, ColMidNeutral);

                // Nariz e boca neutra sutis
                DrawFilledRect(px, w, h, 31, 33, 2, 5, ColMidNeutral);
                DrawFilledRect(px, w, h, 28, 28, 8, 1, ColShadow);

                ApplyOutline(px, w, h, ColOutline);
                arr[style] = SaveModularPng(px, w, h, $"Mod_Face_{style}.png");
            }
            return arr;
        }

        private static Sprite[] GenerateModularOutfits()
        {
            Sprite[] arr = new Sprite[6];
            for (int style = 0; style < 6; style++)
            {
                const int w = 64;
                const int h = 64;
                Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

                // Torso base
                DrawFilledRect(px, w, h, 12, 0, 40, 21, ColMidNeutral);
                DrawFilledRect(px, w, h, 16, 18, 32, 4, ColLightNeutral);

                switch (style)
                {
                    case 0: // Terno e gravata
                        DrawFilledRect(px, w, h, 27, 4, 10, 17, ColWhite);
                        DrawFilledRect(px, w, h, 30, 2, 4, 16, ColOutline);
                        DrawFilledRect(px, w, h, 22, 6, 4, 14, ColShadow);
                        DrawFilledRect(px, w, h, 38, 6, 4, 14, ColShadow);
                        break;
                    case 1: // Sobretudo com gola levantada
                        DrawFilledRect(px, w, h, 10, 0, 44, 20, ColMidNeutral);
                        DrawFilledRect(px, w, h, 21, 17, 22, 8, ColLightNeutral);
                        DrawFilledRect(px, w, h, 31, 0, 2, 18, ColShadow);
                        break;
                    case 2: // Vestido gola alta + decote em V sutil
                        DrawFilledRect(px, w, h, 25, 16, 14, 7, ColLightNeutral);
                        DrawFilledRect(px, w, h, 28, 13, 8, 4, ColWhite);
                        break;
                    case 3: // Camisa com suspensórios
                        DrawFilledRect(px, w, h, 13, 0, 38, 20, ColWhite);
                        DrawFilledRect(px, w, h, 21, 0, 4, 21, ColShadow);
                        DrawFilledRect(px, w, h, 39, 0, 4, 21, ColShadow);
                        break;
                    case 4: // Jaleco / Uniforme hospitalar ou ferroviário
                        DrawFilledRect(px, w, h, 12, 0, 40, 21, ColLightNeutral);
                        DrawFilledRect(px, w, h, 31, 0, 2, 19, ColShadow);
                        DrawFilledRect(px, w, h, 36, 7, 7, 6, ColWhite);
                        break;
                    case 5: // Casaco simples / tricô
                        DrawFilledRect(px, w, h, 26, 18, 12, 3, ColShadow);
                        DrawFilledRect(px, w, h, 14, 0, 36, 18, ColMidNeutral);
                        break;
                }

                ApplyOutline(px, w, h, ColOutline);
                arr[style] = SaveModularPng(px, w, h, $"Mod_Outfit_{style}.png");
            }
            return arr;
        }

        private static Sprite[] GenerateModularEyes()
        {
            Sprite[] arr = new Sprite[6];
            for (int style = 0; style < 6; style++)
            {
                const int w = 64;
                const int h = 64;
                Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

                // Posição padrão dos olhos em torno de y=38..41, x=26 e x=37
                switch (style)
                {
                    case 0: // Cansado (pálpebras pesadas)
                        DrawFilledRect(px, w, h, 25, 39, 4, 2, ColOutline);
                        DrawFilledRect(px, w, h, 35, 39, 4, 2, ColOutline);
                        DrawFilledRect(px, w, h, 25, 42, 4, 1, ColShadow);
                        DrawFilledRect(px, w, h, 35, 42, 4, 1, ColShadow);
                        break;
                    case 1: // Sério (sobrancelha reta firme)
                        DrawFilledRect(px, w, h, 26, 39, 3, 3, ColOutline);
                        DrawFilledRect(px, w, h, 36, 39, 3, 3, ColOutline);
                        DrawFilledRect(px, w, h, 24, 44, 6, 1, ColOutline);
                        DrawFilledRect(px, w, h, 34, 44, 6, 1, ColOutline);
                        break;
                    case 2: // Desconfiado (olhar estreitado)
                        DrawFilledRect(px, w, h, 25, 39, 5, 2, ColOutline);
                        DrawFilledRect(px, w, h, 34, 39, 5, 2, ColOutline);
                        DrawFilledRect(px, w, h, 25, 43, 5, 1, ColOutline);
                        DrawFilledRect(px, w, h, 35, 44, 5, 1, ColOutline);
                        break;
                    case 3: // Óculos redondos
                        DrawRing(px, w, h, 26.5f, 40f, 3.8f, 2.2f, ColOutline);
                        DrawRing(px, w, h, 37.5f, 40f, 3.8f, 2.2f, ColOutline);
                        DrawFilledRect(px, w, h, 30, 40, 4, 1, ColOutline);
                        DrawFilledRect(px, w, h, 26, 39, 2, 2, ColWhite);
                        DrawFilledRect(px, w, h, 37, 39, 2, 2, ColWhite);
                        break;
                    case 4: // Óculos quadrados
                        DrawFilledRect(px, w, h, 23, 37, 7, 5, ColOutline);
                        DrawFilledRect(px, w, h, 24, 38, 5, 3, new Color32(0xDF, 0xE6, 0xEC, 0x85));
                        DrawFilledRect(px, w, h, 34, 37, 7, 5, ColOutline);
                        DrawFilledRect(px, w, h, 35, 38, 5, 3, new Color32(0xDF, 0xE6, 0xEC, 0x85));
                        DrawFilledRect(px, w, h, 30, 40, 4, 1, ColOutline);
                        DrawFilledRect(px, w, h, 26, 39, 2, 2, ColOutline);
                        DrawFilledRect(px, w, h, 37, 39, 2, 2, ColOutline);
                        break;
                    case 5: // Assustado (olhos arregalados + sobrancelha erguida)
                        DrawFilledRect(px, w, h, 25, 38, 4, 4, ColWhite);
                        DrawFilledRect(px, w, h, 35, 38, 4, 4, ColWhite);
                        DrawFilledRect(px, w, h, 26, 39, 2, 2, ColOutline);
                        DrawFilledRect(px, w, h, 36, 39, 2, 2, ColOutline);
                        DrawFilledRect(px, w, h, 24, 45, 5, 1, ColOutline);
                        DrawFilledRect(px, w, h, 35, 45, 5, 1, ColOutline);
                        break;
                }

                arr[style] = SaveModularPng(px, w, h, $"Mod_Eyes_{style}.png");
            }
            return arr;
        }

        private static Sprite[] GenerateModularHair()
        {
            Sprite[] arr = new Sprite[8];
            for (int style = 0; style < 8; style++)
            {
                const int w = 64;
                const int h = 64;
                Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

                switch (style)
                {
                    case 0: // Chapéu Fedora masculino
                        DrawFilledRect(px, w, h, 14, 47, 36, 3, ColMidNeutral);
                        DrawFilledRect(px, w, h, 20, 50, 24, 9, ColLightNeutral);
                        DrawFilledRect(px, w, h, 20, 50, 24, 2, ColShadow);
                        break;
                    case 1: // Boina anos 60
                        DrawFilledRect(px, w, h, 18, 48, 28, 7, ColMidNeutral);
                        DrawFilledRect(px, w, h, 15, 50, 22, 4, ColLightNeutral);
                        break;
                    case 2: // Coque clássico
                        DrawFilledRect(px, w, h, 21, 47, 22, 7, ColLightNeutral);
                        DrawFilledRect(px, w, h, 26, 54, 12, 7, ColMidNeutral);
                        DrawFilledRect(px, w, h, 19, 37, 3, 12, ColMidNeutral);
                        DrawFilledRect(px, w, h, 42, 37, 3, 12, ColMidNeutral);
                        break;
                    case 3: // Repartido lateral executivo
                        DrawFilledRect(px, w, h, 20, 47, 24, 7, ColLightNeutral);
                        DrawFilledRect(px, w, h, 20, 40, 3, 9, ColMidNeutral);
                        DrawFilledRect(px, w, h, 41, 41, 3, 8, ColMidNeutral);
                        DrawFilledRect(px, w, h, 25, 51, 2, 2, ColWhite);
                        break;
                    case 4: // Ondulado médio
                        DrawFilledRect(px, w, h, 19, 47, 26, 8, ColLightNeutral);
                        DrawFilledRect(px, w, h, 17, 28, 5, 21, ColMidNeutral);
                        DrawFilledRect(px, w, h, 42, 28, 5, 21, ColMidNeutral);
                        break;
                    case 5: // Calvo lateral
                        DrawFilledRect(px, w, h, 19, 36, 3, 8, ColMidNeutral);
                        DrawFilledRect(px, w, h, 42, 36, 3, 8, ColMidNeutral);
                        break;
                    case 6: // Chapéu feminino cloche
                        DrawFilledRect(px, w, h, 17, 45, 30, 10, ColLightNeutral);
                        DrawFilledRect(px, w, h, 19, 44, 26, 3, ColMidNeutral);
                        DrawFilledRect(px, w, h, 40, 46, 3, 3, ColGold);
                        break;
                    case 7: // Despenteado
                        DrawFilledRect(px, w, h, 19, 47, 26, 6, ColMidNeutral);
                        DrawFilledRect(px, w, h, 22, 53, 5, 4, ColLightNeutral);
                        DrawFilledRect(px, w, h, 29, 53, 6, 5, ColLightNeutral);
                        DrawFilledRect(px, w, h, 37, 52, 5, 4, ColLightNeutral);
                        break;
                }

                ApplyOutline(px, w, h, ColOutline);
                arr[style] = SaveModularPng(px, w, h, $"Mod_Hair_{style}.png");
            }
            return arr;
        }

        private static Sprite[] GenerateModularDetails()
        {
            Sprite[] arr = new Sprite[6];
            for (int style = 0; style < 6; style++)
            {
                const int w = 64;
                const int h = 64;
                Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

                switch (style)
                {
                    case 0: // Nenhum (transparente)
                        break;
                    case 1: // Bigode fino anos 60
                        DrawFilledRect(px, w, h, 26, 30, 12, 2, ColOutline);
                        break;
                    case 2: // Barba por fazer
                        for (int y = 25; y < 33; y++)
                        {
                            for (int x = 23; x < 41; x++)
                            {
                                if (((x + y) & 1) == 0 && ((x * 3 + y) % 3 == 0))
                                {
                                    px[y * w + x] = new Color32(0x1C, 0x20, 0x26, 0xA5);
                                }
                            }
                        }
                        break;
                    case 3: // Cicatriz no rosto
                        DrawFilledRect(px, w, h, 36, 33, 1, 5, ColCrimson);
                        DrawFilledRect(px, w, h, 35, 35, 3, 1, ColCrimson);
                        break;
                    case 4: // Colar / broche discreto
                        DrawFilledRect(px, w, h, 27, 20, 10, 2, ColGold);
                        DrawFilledRect(px, w, h, 31, 18, 2, 2, ColWhite);
                        break;
                    case 5: // Olheiras fundas
                        DrawFilledRect(px, w, h, 25, 36, 5, 1, new Color32(0x34, 0x3C, 0x47, 0xC0));
                        DrawFilledRect(px, w, h, 35, 36, 5, 1, new Color32(0x34, 0x3C, 0x47, 0xC0));
                        break;
                }

                arr[style] = SaveModularPng(px, w, h, $"Mod_Detail_{style}.png");
            }
            return arr;
        }

        private static Sprite[] LoadModularArray(string prefix, int count)
        {
            Sprite[] arr = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                arr[i] = AssetDatabase.LoadAssetAtPath<Sprite>($"{ModularPortraitsFolder}/{prefix}{i}.png");
            }
            return arr;
        }

        private static Sprite SaveModularPng(Color32[] pixels, int width, int height, string fileName)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            byte[] pngBytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string assetPath = $"{ModularPortraitsFolder}/{fileName}";
            File.WriteAllBytes(Path.GetFullPath(assetPath), pngBytes);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            ConfigureSpriteImporter(assetPath, pixelsPerUnit: 16f);
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        #endregion

        #region Helpers Gerais e Rasterização

        private static Color32[] CreateBuffer(int width, int height, Color32 fill)
        {
            Color32[] buffer = new Color32[width * height];
            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] = fill;
            }
            return buffer;
        }

        private static void DrawFilledRect(Color32[] px, int w, int h, int rx, int ry, int rw, int rh, Color32 color)
        {
            int xMin = Mathf.Max(0, rx);
            int yMin = Mathf.Max(0, ry);
            int xMax = Mathf.Min(w, rx + rw);
            int yMax = Mathf.Min(h, ry + rh);
            for (int y = yMin; y < yMax; y++)
            {
                for (int x = xMin; x < xMax; x++)
                {
                    px[y * w + x] = color;
                }
            }
        }

        private static void DrawRing(Color32[] px, int w, int h, float cx, float cy, float outerR, float innerR, Color32 color)
        {
            float outSq = outerR * outerR;
            float inSq = innerR * innerR;
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - outerR));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + outerR));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - outerR));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + outerR));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d2 = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (d2 <= outSq && d2 >= inSq)
                    {
                        px[y * w + x] = color;
                    }
                }
            }
        }

        private static void ApplyOutline(Color32[] px, int w, int h, Color32 outlineColor)
        {
            Color32[] copy = new Color32[px.Length];
            Array.Copy(px, copy, px.Length);
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (copy[y * w + x].a != 0) continue;

                    bool touches = false;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = x + dx[d];
                        int ny = y + dy[d];
                        if (nx >= 0 && nx < w && ny >= 0 && ny < h && copy[ny * w + nx].a > 128)
                        {
                            touches = true;
                            break;
                        }
                    }

                    if (touches)
                    {
                        px[y * w + x] = outlineColor;
                    }
                }
            }
        }

        private static int AssignObj(SerializedObject so, string propName, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                Debug.LogWarning($"{LogPrefix} Propriedade '{propName}' não encontrada em '{so.targetObject.GetType().Name}'.");
                return 0;
            }

            prop.objectReferenceValue = value;
            return value != null ? 1 : 0;
        }

        private static void AssignSpriteArray(SerializedObject so, string propName, Sprite[] sprites)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null || !prop.isArray)
            {
                Debug.LogWarning($"{LogPrefix} Array '{propName}' não encontrado em '{so.targetObject.GetType().Name}'.");
                return;
            }

            int count = sprites != null ? sprites.Length : 0;
            prop.arraySize = count;
            for (int i = 0; i < count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }
        }

        private static int CountNonNull(params UnityEngine.Object[] objs)
        {
            int c = 0;
            for (int i = 0; i < objs.Length; i++)
            {
                if (objs[i] != null) c++;
            }
            return c;
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T comp = roots[i].GetComponentInChildren<T>(true);
                if (comp != null) return comp;
            }
            return null;
        }

        private static Transform FindTransform(Scene scene, string hierarchyPath)
        {
            if (string.IsNullOrEmpty(hierarchyPath) || !scene.IsValid()) return null;
            string[] parts = hierarchyPath.Split('/');
            GameObject[] roots = scene.GetRootGameObjects();
            Transform current = null;
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == parts[0])
                {
                    current = roots[i].transform;
                    break;
                }
            }
            for (int i = 1; i < parts.Length && current != null; i++)
            {
                current = current.Find(parts[i]);
            }
            return current;
        }

        private static void EnsureFolderHierarchyExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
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

        #endregion
    }
}
