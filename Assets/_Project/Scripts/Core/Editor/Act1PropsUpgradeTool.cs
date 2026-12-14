using System;
using System.Collections.Generic;
using System.IO;
using TribunalDasAlmas.Mechanics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TribunalDasAlmas.Core.Editor
{
    /// <summary>
    /// Ferramenta Editor do Bloco 6B (Menu 8):
    /// - Importa os 8 sprites de ferramentas fixas (Assets/_Project/Art/Props/) e
    ///   os 6 sprites de relíquias (Assets/_Project/Art/Relics/), com fallback entre pastas irmãs.
    /// - Executa recorte inteligente de transparência em 2 passadas quando necessário:
    ///   1) Flood-Fill BFS a partir das bordas quando os 4 cantos são brancos opacos;
    ///   2) Limpeza de buracos internos de branco puro (>0.97) cercados por contorno escuro em objetos vazados.
    /// - Configura TextureImporter (Sprite, Point, Uncompressed, FullRect, PPU coerente e pivot da Balança).
    /// - Aplica na cena Demo_Act1.unity preservando física, colliders, menus, retratos e _AudioManager/_GameManager.
    /// </summary>
    public static class Act1PropsUpgradeTool
    {
        private const string LogPrefix = "[Act1PropsUpgradeTool]";
        private const string DemoScenePath = "Assets/_Project/Scenes/Demo_Act1.unity";
        private const string PropsFolder = "Assets/_Project/Art/Props";
        private const string RelicsFolder = "Assets/_Project/Art/Relics";
        private const string CleanPropsFolder = "Assets/_Project/Art/Props/Clean";
        private const string CleanRelicsFolder = "Assets/_Project/Art/Relics/Clean";
        private const string Act1AssetsFolder = "Assets/_Project/ScriptableObjects/Act1";

        public struct Bloco6BAssetBundle
        {
            public Sprite PropScaleBase;
            public Sprite PropScaleBeam;
            public Sprite PropInkBottle;
            public Sprite PropDispatchLever;
            public Sprite PropIntercom;
            public Sprite PropStampRepouso;
            public Sprite PropStampReencarnacao;
            public Sprite PropStampExpurgo;

            public Sprite RelicPocketWatch;
            public Sprite RelicInsulin;
            public Sprite RelicGoldRing;
            public Sprite RelicArchiveKey;
            public Sprite RelicBurnedNotebook;
            public Sprite RelicGenericLocket;
        }

        [MenuItem("Tools/Demo Ato 1/8. Aplicar Artes de Ferramentas e Reliquias Bloco 6B")]
        public static void ApplyPropsAndRelicsUpgrade()
        {
            try
            {
                EnsureFolderHierarchyExists(PropsFolder);
                EnsureFolderHierarchyExists(RelicsFolder);

                Bloco6BAssetBundle bundle = PrepareAndLoadAllBloco6BAssets(runCleanupAndImport: true);

                int toolsFound = CountNonNull(
                    bundle.PropScaleBase, bundle.PropScaleBeam, bundle.PropInkBottle,
                    bundle.PropDispatchLever, bundle.PropIntercom,
                    bundle.PropStampRepouso, bundle.PropStampReencarnacao, bundle.PropStampExpurgo);

                int relicsFound = CountNonNull(
                    bundle.RelicPocketWatch, bundle.RelicInsulin, bundle.RelicGoldRing,
                    bundle.RelicArchiveKey, bundle.RelicBurnedNotebook, bundle.RelicGenericLocket);

                int updatedAssets = UpgradeStoryAndCatalogRelics(bundle);

                if (!File.Exists(Path.GetFullPath(DemoScenePath)))
                {
                    Debug.LogWarning(
                        $"{LogPrefix} Artes Bloco 6B importadas ({toolsFound}/8 ferramentas, {relicsFound}/6 relíquias), " +
                        $"mas '{DemoScenePath}' não existe. Execute 'Tools/Demo Ato 1/2. Criar Cena Demo_Act1' primeiro.");
                    return;
                }

                Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                int appliedOnScene = ApplyBloco6BToOpenScene(scene, bundle);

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
                    $"{LogPrefix} Bloco 6B aplicado com sucesso! " +
                    $"Artes encontradas: {toolsFound + relicsFound}/14 ({toolsFound}/8 ferramentas + {relicsFound}/6 relíquias) | " +
                    $"Assets de casos/catálogo atualizados: {updatedAssets} | " +
                    $"Componentes/referências ligados em '{DemoScenePath}': {appliedOnScene}.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} Erro ao aplicar Bloco 6B: {ex}");
            }
        }

        /// <summary>
        /// Chamado automaticamente pelo Act1SetupTools se os sprites de Bloco 6B já existirem.
        /// </summary>
        public static bool TryApplyExistingBloco6BAssetsToOpenScene(Scene scene)
        {
            if (!scene.IsValid())
            {
                return false;
            }

            Bloco6BAssetBundle bundle = PrepareAndLoadAllBloco6BAssets(runCleanupAndImport: false);
            int totalFound = CountNonNull(
                bundle.PropScaleBase, bundle.PropScaleBeam, bundle.PropInkBottle,
                bundle.PropDispatchLever, bundle.PropIntercom,
                bundle.PropStampRepouso, bundle.PropStampReencarnacao, bundle.PropStampExpurgo,
                bundle.RelicPocketWatch, bundle.RelicInsulin, bundle.RelicGoldRing,
                bundle.RelicArchiveKey, bundle.RelicBurnedNotebook, bundle.RelicGenericLocket);

            if (totalFound == 0)
            {
                return false;
            }

            return ApplyBloco6BToOpenScene(scene, bundle) > 0;
        }

        private static Bloco6BAssetBundle PrepareAndLoadAllBloco6BAssets(bool runCleanupAndImport)
        {
            Bloco6BAssetBundle bundle = new Bloco6BAssetBundle
            {
                // 8 Ferramentas (Assets/_Project/Art/Props/, fallback Relics)
                PropScaleBase = LoadOrImportProp("prop_scale_base", PropsFolder, RelicsFolder, CleanPropsFolder, 310f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: false, runCleanupAndImport),
                PropScaleBeam = LoadOrImportProp("prop_scale_beam", PropsFolder, RelicsFolder, CleanPropsFolder, 280f, new Vector2(0.5f, 0.74f), checkEnclosedHoles: true, runCleanupAndImport),
                PropInkBottle = LoadOrImportProp("prop_ink_bottle", PropsFolder, RelicsFolder, CleanPropsFolder, 680f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: false, runCleanupAndImport),
                PropDispatchLever = LoadOrImportProp("prop_dispatch_lever", PropsFolder, RelicsFolder, CleanPropsFolder, 420f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: false, runCleanupAndImport),
                PropIntercom = LoadOrImportProp("prop_intercom", PropsFolder, RelicsFolder, CleanPropsFolder, 520f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: false, runCleanupAndImport),
                PropStampRepouso = LoadOrImportProp("prop_stamp_repouso", PropsFolder, RelicsFolder, CleanPropsFolder, 800f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: false, runCleanupAndImport),
                PropStampReencarnacao = LoadOrImportProp("prop_stamp_reencarnacao", PropsFolder, RelicsFolder, CleanPropsFolder, 800f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: false, runCleanupAndImport),
                PropStampExpurgo = LoadOrImportProp("prop_stamp_expurgo", PropsFolder, RelicsFolder, CleanPropsFolder, 800f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: false, runCleanupAndImport),

                // 6 Relíquias (Assets/_Project/Art/Relics/, fallback Props)
                RelicPocketWatch = LoadOrImportProp("relic_pocket_watch", RelicsFolder, PropsFolder, CleanRelicsFolder, 750f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: true, runCleanupAndImport),
                RelicInsulin = LoadOrImportProp("relic_insulin", RelicsFolder, PropsFolder, CleanRelicsFolder, 750f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: false, runCleanupAndImport),
                RelicGoldRing = LoadOrImportProp("relic_gold_ring", RelicsFolder, PropsFolder, CleanRelicsFolder, 750f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: true, runCleanupAndImport),
                RelicArchiveKey = LoadOrImportProp("relic_archive_key", RelicsFolder, PropsFolder, CleanRelicsFolder, 750f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: true, runCleanupAndImport),
                RelicBurnedNotebook = LoadOrImportProp("relic_burned_notebook", RelicsFolder, PropsFolder, CleanRelicsFolder, 750f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: false, runCleanupAndImport),
                RelicGenericLocket = LoadOrImportProp("relic_generic_locket", RelicsFolder, PropsFolder, CleanRelicsFolder, 750f, new Vector2(0.5f, 0.5f), checkEnclosedHoles: true, runCleanupAndImport)
            };

            if (runCleanupAndImport)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            return bundle;
        }

        #region Descoberta, Limpeza em 2 Passadas e TextureImporter

        private static Sprite LoadOrImportProp(
            string stem,
            string primaryFolder,
            string fallbackFolder,
            string cleanFolder,
            float pixelsPerUnit,
            Vector2 pivot,
            bool checkEnclosedHoles,
            bool runCleanupAndImport)
        {
            string sourcePath = FindImageAssetByStem(primaryFolder, stem);
            if (string.IsNullOrEmpty(sourcePath))
            {
                sourcePath = FindImageAssetByStem(fallbackFolder, stem);
                if (!string.IsNullOrEmpty(sourcePath))
                {
                    Debug.Log($"{LogPrefix} Arte '{stem}' encontrada na pasta irmã '{fallbackFolder}'.");
                }
            }

            if (string.IsNullOrEmpty(sourcePath))
            {
                if (runCleanupAndImport)
                {
                    Debug.LogWarning($"{LogPrefix} Arte esperada '{stem}' (.png/.jpg/.jpeg) não encontrada em '{primaryFolder}' nem em '{fallbackFolder}'.");
                }
                return null;
            }

            string cleanAssetPath = $"{cleanFolder}/{stem}_clean.png";
            if (!runCleanupAndImport)
            {
                Sprite cleanSprite = AssetDatabase.LoadAssetAtPath<Sprite>(cleanAssetPath);
                return cleanSprite != null ? cleanSprite : AssetDatabase.LoadAssetAtPath<Sprite>(sourcePath);
            }

            string fullSourcePath = Path.GetFullPath(sourcePath);
            byte[] rawBytes = File.ReadAllBytes(fullSourcePath);
            Texture2D readableTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);

            if (!readableTex.LoadImage(rawBytes))
            {
                UnityEngine.Object.DestroyImmediate(readableTex);
                ConfigureSpriteImporter(sourcePath, pixelsPerUnit, pivot);
                return AssetDatabase.LoadAssetAtPath<Sprite>(sourcePath);
            }

            int w = readableTex.width;
            int h = readableTex.height;
            Color32[] pixels = readableTex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(readableTex);

            bool modified = false;

            // Passada 1: BFS externo se os 4 cantos forem opacos quase brancos
            if (HasAllFourOpaqueWhiteCorners(pixels, w, h))
            {
                RemoveExternalWhiteBackgroundViaBfs(pixels, w, h);
                modified = true;
            }

            // Passada 2 (objetos vazados): remove bolsões internos fechados de branco puro (>0.97) cercados por contorno escuro
            if (checkEnclosedHoles)
            {
                int clearedHoles = RemoveEnclosedPureWhiteHoles(pixels, w, h);
                if (clearedHoles > 0)
                {
                    modified = true;
                    Debug.Log($"{LogPrefix} '{stem}': {clearedHoles} pixels internos vazados de branco puro limpos.");
                }
            }

            if (modified)
            {
                EnsureFolderHierarchyExists(cleanFolder);
                string cleanFullPath = Path.GetFullPath(cleanAssetPath);

                Texture2D cleanTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                cleanTex.SetPixels32(pixels);
                cleanTex.Apply();
                byte[] cleanPng = cleanTex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(cleanTex);

                File.WriteAllBytes(cleanFullPath, cleanPng);
                AssetDatabase.ImportAsset(cleanAssetPath, ImportAssetOptions.ForceSynchronousImport);
                ConfigureSpriteImporter(cleanAssetPath, pixelsPerUnit, pivot);
                return AssetDatabase.LoadAssetAtPath<Sprite>(cleanAssetPath);
            }

            ConfigureSpriteImporter(sourcePath, pixelsPerUnit, pivot);
            return AssetDatabase.LoadAssetAtPath<Sprite>(sourcePath);
        }

        private static bool HasAllFourOpaqueWhiteCorners(Color32[] pixels, int w, int h)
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

            for (int i = 0; i < corners.Length; i++)
            {
                Color c = pixels[corners[i]];
                if (!(c.a > 0.90f && c.r > 0.94f && c.g > 0.94f && c.b > 0.94f))
                {
                    return false;
                }
            }

            return true;
        }

        private static void RemoveExternalWhiteBackgroundViaBfs(Color32[] pixels, int w, int h)
        {
            bool[] visited = new bool[w * h];
            Queue<int> queue = new Queue<int>(w * 4);

            for (int x = 0; x < w; x++)
            {
                EnqueueIfOuterWhite(pixels, visited, queue, x);
                EnqueueIfOuterWhite(pixels, visited, queue, (h - 1) * w + x);
            }

            for (int y = 1; y < h - 1; y++)
            {
                EnqueueIfOuterWhite(pixels, visited, queue, y * w);
                EnqueueIfOuterWhite(pixels, visited, queue, y * w + (w - 1));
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
                        EnqueueIfOuterWhite(pixels, visited, queue, ny * w + nx);
                    }
                }
            }
        }

        private static void EnqueueIfOuterWhite(Color32[] pixels, bool[] visited, Queue<int> queue, int idx)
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

        private static int RemoveEnclosedPureWhiteHoles(Color32[] pixels, int w, int h)
        {
            if (pixels == null || w < 3 || h < 3)
            {
                return 0;
            }

            int total = w * h;
            bool[] visited = new bool[total];
            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            Queue<int> queue = new Queue<int>(256);
            List<int> component = new List<int>(256);
            int clearedCount = 0;

            for (int start = 0; start < total; start++)
            {
                if (visited[start] || !IsOpaquePureWhite(pixels[start]))
                {
                    continue;
                }

                visited[start] = true;
                queue.Clear();
                component.Clear();
                queue.Enqueue(start);

                int borderNeighborCount = 0;
                int darkOrTransparentNeighbors = 0;
                bool touchesImageEdge = false;

                while (queue.Count > 0)
                {
                    int idx = queue.Dequeue();
                    component.Add(idx);

                    int cx = idx % w;
                    int cy = idx / w;
                    if (cx == 0 || cx == w - 1 || cy == 0 || cy == h - 1)
                    {
                        touchesImageEdge = true;
                    }

                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cx + dx[d];
                        int ny = cy + dy[d];
                        if (nx < 0 || nx >= w || ny < 0 || ny >= h)
                        {
                            continue;
                        }

                        int nIdx = ny * w + nx;
                        Color32 nc = pixels[nIdx];
                        if (IsOpaquePureWhite(nc))
                        {
                            if (!visited[nIdx])
                            {
                                visited[nIdx] = true;
                                queue.Enqueue(nIdx);
                            }
                        }
                        else
                        {
                            borderNeighborCount++;
                            if (nc.a < 15 || GetBrightness(nc) < 0.35f)
                            {
                                darkOrTransparentNeighbors++;
                            }
                        }
                    }
                }

                // Se for uma região interna (não reflexo pequeno creme dentro do vidro/metal) cercada majoritariamente por contorno escuro
                if (!touchesImageEdge &&
                    component.Count >= 16 &&
                    borderNeighborCount > 0 &&
                    ((float)darkOrTransparentNeighbors / borderNeighborCount) >= 0.60f)
                {
                    for (int i = 0; i < component.Count; i++)
                    {
                        int pIdx = component[i];
                        Color32 orig = pixels[pIdx];
                        pixels[pIdx] = new Color32(orig.r, orig.g, orig.b, 0);
                    }
                    clearedCount += component.Count;
                }
            }

            return clearedCount;
        }

        private static bool IsOpaquePureWhite(Color32 c)
        {
            if (c.a <= 240)
            {
                return false;
            }

            float r = c.r / 255f;
            float g = c.g / 255f;
            float b = c.b / 255f;
            return r > 0.97f && g > 0.97f && b > 0.97f;
        }

        private static float GetBrightness(Color32 c)
        {
            return ((0.299f * c.r) + (0.587f * c.g) + (0.114f * c.b)) / 255f;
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

            string[] files = Directory.GetFiles(fullDir, "*.*", SearchOption.TopDirectoryOnly);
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

        private static void ConfigureSpriteImporter(string assetPath, float pixelsPerUnit, Vector2 pivot)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            bool pivotDiffers = Vector2.Distance(importer.spritePivot, pivot) > 0.005f;
            bool needsReimport =
                importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                !Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit) ||
                importer.filterMode != FilterMode.Point ||
                importer.wrapMode != TextureWrapMode.Clamp ||
                importer.mipmapEnabled ||
                !importer.alphaIsTransparency ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                settings.spriteMeshType != SpriteMeshType.FullRect ||
                settings.spriteAlignment != (int)SpriteAlignment.Custom ||
                pivotDiffers;

            if (!needsReimport)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = pixelsPerUnit;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.spritePivot = pivot;

            importer.SaveAndReimport();
        }

        #endregion

        #region Aplicação na Cena Demo_Act1.unity

        private static int ApplyBloco6BToOpenScene(Scene scene, Bloco6BAssetBundle bundle)
        {
            int applied = 0;

            applied += ApplyScaleProps(scene, bundle);
            applied += ApplyInkBottleProps(scene, bundle);
            applied += ApplyStampProps(scene, bundle);
            applied += ApplyDispatchLeverProps(scene, bundle);
            applied += ApplyIntercomProps(scene, bundle);

            // Conecta os 6 novos sprites de relíquia no Act1ShiftManager (_GameManager)
            Act1ShiftManager shiftManager = FindInScene<Act1ShiftManager>(scene);
            if (shiftManager != null)
            {
                SerializedObject gmSo = new SerializedObject(shiftManager);
                gmSo.Update();
                applied += AssignObj(gmSo, "relicPocketWatchSprite", bundle.RelicPocketWatch);
                applied += AssignObj(gmSo, "relicInsulinSprite", bundle.RelicInsulin);
                applied += AssignObj(gmSo, "relicGoldRingSprite", bundle.RelicGoldRing);
                applied += AssignObj(gmSo, "relicArchiveKeySprite", bundle.RelicArchiveKey);
                applied += AssignObj(gmSo, "relicBurnedNotebookSprite", bundle.RelicBurnedNotebook);
                applied += AssignObj(gmSo, "relicGenericSprite", bundle.RelicGenericLocket);
                gmSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(shiftManager);
            }

            return applied;
        }

        private static int ApplyScaleProps(Scene scene, Bloco6BAssetBundle bundle)
        {
            int applied = 0;
            const string scaleBase = "ZoneB_WeighingScaleArea/WeighingScale";
            Transform scaleRoot = FindTransform(scene, scaleBase);
            if (scaleRoot == null)
            {
                return 0;
            }

            if (bundle.PropScaleBase != null)
            {
                SpriteRenderer pillarSr = FindSpriteRenderer(scene, $"{scaleBase}/Scale_Pillar");
                if (pillarSr != null)
                {
                    pillarSr.transform.localPosition = new Vector3(0f, -0.35f, 0f);
                    applied += ApplyFittedSprite(pillarSr, bundle.PropScaleBase, new Vector2(6.8f, 6.8f), sortingOrder: 2);
                }

                DisableRendererIfPresent(scene, $"{scaleBase}/Scale_BaseWood");
                DisableRendererIfPresent(scene, $"{scaleBase}/Scale_BasePlate");
            }

            Transform pivotTf = FindTransform(scene, $"{scaleBase}/Scale_BeamPivot");
            if (pivotTf != null && bundle.PropScaleBeam != null)
            {
                pivotTf.localPosition = new Vector3(0f, 2.0f, -0.02f);
                EditorUtility.SetDirty(pivotTf);

                SpriteRenderer beamSr = FindSpriteRenderer(scene, $"{scaleBase}/Scale_BeamPivot/Scale_Beam");
                if (beamSr != null)
                {
                    beamSr.transform.localPosition = Vector3.zero;
                    applied += ApplyFittedSprite(beamSr, bundle.PropScaleBeam, new Vector2(8.8f, 5.87f), sortingOrder: 3);
                }

                DisableRendererIfPresent(scene, $"{scaleBase}/Scale_BeamPivot/Scale_FulcrumPin");
                DisableRendererIfPresent(scene, $"{scaleBase}/Scale_BeamPivot/Scale_LeftPan_Trigger/LeftPan_Chain");
                DisableRendererIfPresent(scene, $"{scaleBase}/Scale_BeamPivot/Scale_LeftPan_Trigger/LeftPan_Plate");
                DisableRendererIfPresent(scene, $"{scaleBase}/Scale_BeamPivot/Scale_RightPan/RightPan_Chain");
                DisableRendererIfPresent(scene, $"{scaleBase}/Scale_BeamPivot/Scale_RightPan/RightPan_Plate");

                Transform leftPanTf = FindTransform(scene, $"{scaleBase}/Scale_BeamPivot/Scale_LeftPan_Trigger");
                if (leftPanTf != null)
                {
                    leftPanTf.localPosition = new Vector3(-2.72f, -3.35f, 0f);
                    BoxCollider2D panCol = leftPanTf.GetComponent<BoxCollider2D>();
                    if (panCol != null)
                    {
                        panCol.isTrigger = true;
                        panCol.size = new Vector2(3.1f, 2.4f);
                        panCol.offset = new Vector2(0f, 0.65f);
                        EditorUtility.SetDirty(panCol);
                    }
                    EditorUtility.SetDirty(leftPanTf);
                }

                Transform rightPanTf = FindTransform(scene, $"{scaleBase}/Scale_BeamPivot/Scale_RightPan");
                if (rightPanTf != null)
                {
                    rightPanTf.localPosition = new Vector3(2.72f, -3.35f, 0f);
                    EditorUtility.SetDirty(rightPanTf);
                }
            }

            return applied;
        }

        private static int ApplyInkBottleProps(Scene scene, Bloco6BAssetBundle bundle)
        {
            if (bundle.PropInkBottle == null)
            {
                return 0;
            }

            int applied = 0;
            const string inkBase = "ZoneD_ToolsAndControls/Tool_RevealingInk";
            Transform inkRoot = FindTransform(scene, inkBase);
            if (inkRoot == null)
            {
                return 0;
            }

            SpriteRenderer glassSr = FindSpriteRenderer(scene, $"{inkBase}/Inkwell_Glass");
            if (glassSr != null)
            {
                glassSr.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                applied += ApplyFittedSprite(glassSr, bundle.PropInkBottle, new Vector2(2.75f, 2.75f), sortingOrder: 2);
            }

            DisableRendererIfPresent(scene, $"{inkBase}/Inkwell_Cap");
            DisableRendererIfPresent(scene, $"{inkBase}/Inkwell_Liquid");

            BoxCollider2D inkCol = inkRoot.GetComponent<BoxCollider2D>();
            if (inkCol != null)
            {
                inkCol.size = new Vector2(2.4f, 2.75f);
                inkCol.offset = new Vector2(0f, 0.15f);
                EditorUtility.SetDirty(inkCol);
            }

            Transform counterTf = FindTransform(scene, $"{inkBase}/Inkwell_Counter");
            if (counterTf != null)
            {
                counterTf.localPosition = new Vector3(0f, -1.75f, -0.02f);
                EditorUtility.SetDirty(counterTf);
            }

            RevealingInkController inkCtrl = inkRoot.GetComponent<RevealingInkController>();
            if (inkCtrl != null && glassSr != null)
            {
                SerializedObject so = new SerializedObject(inkCtrl);
                so.Update();
                applied += AssignObj(so, "bottleSpriteRenderer", glassSr);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(inkCtrl);
            }

            return applied;
        }

        private static int ApplyStampProps(Scene scene, Bloco6BAssetBundle bundle)
        {
            int applied = 0;
            applied += ApplySingleStamp(scene, "Stamp_Repouso", bundle.PropStampRepouso, 2.35f);
            applied += ApplySingleStamp(scene, "Stamp_Reencarnacao", bundle.PropStampReencarnacao, 0.0f);
            applied += ApplySingleStamp(scene, "Stamp_Expurgo", bundle.PropStampExpurgo, -2.35f);
            return applied;
        }

        private static int ApplySingleStamp(Scene scene, string slotName, Sprite stampSprite, float localY)
        {
            if (stampSprite == null)
            {
                return 0;
            }

            string slotPath = $"ZoneD_ToolsAndControls/Tool_StampsRack/{slotName}";
            Transform slotTf = FindTransform(scene, slotPath);
            if (slotTf == null)
            {
                return 0;
            }

            slotTf.localPosition = new Vector3(0f, localY, 0f);
            EditorUtility.SetDirty(slotTf);

            BoxCollider2D col = slotTf.GetComponent<BoxCollider2D>();
            if (col != null)
            {
                col.size = new Vector2(2.4f, 2.15f);
                col.offset = new Vector2(0f, 0.05f);
                EditorUtility.SetDirty(col);
            }

            int applied = 0;
            SpriteRenderer padSr = FindSpriteRenderer(scene, $"{slotPath}/Stamp_Pad");
            if (padSr != null)
            {
                padSr.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                applied += ApplyFittedSprite(padSr, stampSprite, new Vector2(2.05f, 2.05f), sortingOrder: 2);
            }

            DisableRendererIfPresent(scene, $"{slotPath}/Stamp_Handle");

            Transform labelTf = FindTransform(scene, $"{slotPath}/Stamp_Label");
            if (labelTf != null)
            {
                labelTf.localPosition = new Vector3(0f, -0.82f, -0.02f);
                EditorUtility.SetDirty(labelTf);
            }

            return applied;
        }

        private static int ApplyDispatchLeverProps(Scene scene, Bloco6BAssetBundle bundle)
        {
            if (bundle.PropDispatchLever == null)
            {
                return 0;
            }

            int applied = 0;
            const string leverBase = "ZoneD_ToolsAndControls/Tool_PneumaticLever";
            Transform leverRoot = FindTransform(scene, leverBase);
            if (leverRoot == null)
            {
                return 0;
            }

            DisableRendererIfPresent(scene, $"{leverBase}/Lever_Housing");
            DisableRendererIfPresent(scene, $"{leverBase}/Lever_Slot");

            Transform handleTf = FindTransform(scene, $"{leverBase}/Lever_Handle");
            if (handleTf != null)
            {
                handleTf.localPosition = new Vector3(0f, 0f, -0.02f);
                handleTf.localRotation = Quaternion.identity;
                handleTf.localScale = Vector3.one;
                EditorUtility.SetDirty(handleTf);
            }

            SpriteRenderer knobSr = FindSpriteRenderer(scene, $"{leverBase}/Lever_Handle/Handle_Knob");
            if (knobSr != null)
            {
                knobSr.transform.localPosition = Vector3.zero;
                applied += ApplyFittedSprite(knobSr, bundle.PropDispatchLever, new Vector2(4.0f, 4.0f), sortingOrder: 4);
            }

            BoxCollider2D col = leverRoot.GetComponent<BoxCollider2D>();
            if (col != null)
            {
                col.size = new Vector2(3.8f, 4.0f);
                col.offset = Vector2.zero;
                EditorUtility.SetDirty(col);
            }

            Transform labelTf = FindTransform(scene, $"{leverBase}/Lever_Label");
            if (labelTf != null)
            {
                labelTf.localPosition = new Vector3(0f, -2.5f, -0.02f);
                EditorUtility.SetDirty(labelTf);
            }

            PneumaticLeverController leverCtrl = leverRoot.GetComponent<PneumaticLeverController>();
            if (leverCtrl != null)
            {
                SerializedObject so = new SerializedObject(leverCtrl);
                so.Update();
                SerializedProperty unifiedProp = so.FindProperty("useUnifiedLeverSprite");
                if (unifiedProp != null) unifiedProp.boolValue = true;
                SerializedProperty topYProp = so.FindProperty("topLocalY");
                if (topYProp != null) topYProp.floatValue = 0f;
                SerializedProperty bottomYProp = so.FindProperty("bottomLocalY");
                if (bottomYProp != null) bottomYProp.floatValue = -0.35f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(leverCtrl);
                applied++;
            }

            return applied;
        }

        private static int ApplyIntercomProps(Scene scene, Bloco6BAssetBundle bundle)
        {
            if (bundle.PropIntercom == null)
            {
                return 0;
            }

            int applied = 0;
            const string intercomBase = "ZoneA_BoothBackground/ZoneA_Intercom";
            Transform intercomRoot = FindTransform(scene, intercomBase);
            if (intercomRoot == null)
            {
                return 0;
            }

            DisableRendererIfPresent(scene, $"{intercomBase}/Intercom_Frame");
            DisableRendererIfPresent(scene, $"{intercomBase}/Intercom_SpeakerGrille");

            SpriteRenderer bodySr = FindSpriteRenderer(scene, $"{intercomBase}/Intercom_Body");
            if (bodySr != null)
            {
                bodySr.transform.localPosition = new Vector3(0f, 0.15f, -0.01f);
                applied += ApplyFittedSprite(bodySr, bundle.PropIntercom, new Vector2(4.0f, 4.0f), sortingOrder: 2);
            }

            Transform ledTf = FindTransform(scene, $"{intercomBase}/Intercom_LED");
            if (ledTf != null)
            {
                ledTf.localPosition = new Vector3(0.96f, 1.07f, -0.03f);
                ledTf.localScale = new Vector3(0.36f, 0.36f, 1f);
                EditorUtility.SetDirty(ledTf);
            }

            Transform labelTf = FindTransform(scene, $"{intercomBase}/Intercom_Label");
            if (labelTf != null)
            {
                labelTf.localPosition = new Vector3(0f, -2.15f, -0.03f);
                EditorUtility.SetDirty(labelTf);
            }

            BoxCollider2D col = intercomRoot.GetComponent<BoxCollider2D>();
            if (col != null)
            {
                col.size = new Vector2(3.8f, 3.8f);
                col.offset = new Vector2(0f, 0.15f);
                EditorUtility.SetDirty(col);
            }

            return applied;
        }

        #endregion

        #region Atualização de Assets de História e Catálogo

        private static int UpgradeStoryAndCatalogRelics(Bloco6BAssetBundle bundle)
        {
            int updated = 0;

            updated += AssignRelicToStoryAsset($"{Act1AssetsFolder}/Story02_Day1_Valdir.asset", bundle.RelicPocketWatch);
            updated += AssignRelicToStoryAsset($"{Act1AssetsFolder}/Story03_Day2_Artur.asset", bundle.RelicInsulin);
            updated += AssignRelicToStoryAsset($"{Act1AssetsFolder}/Story04_Day2_Otavio.asset", bundle.RelicGoldRing);
            updated += AssignRelicToStoryAsset($"{Act1AssetsFolder}/Story05_Day3_Clara.asset", bundle.RelicArchiveKey);
            updated += AssignRelicToStoryAsset($"{Act1AssetsFolder}/Story06_Day3_Helena.asset", bundle.RelicBurnedNotebook);

            string catalogPath = $"{Act1AssetsFolder}/NPCCatalog_Act1.asset";
            NPCCatalogSO catalog = AssetDatabase.LoadAssetAtPath<NPCCatalogSO>(catalogPath);
            if (catalog != null)
            {
                if (bundle.RelicPocketWatch != null) catalog.relicPocketWatch = bundle.RelicPocketWatch;
                if (bundle.RelicInsulin != null) catalog.relicInsulin = bundle.RelicInsulin;
                if (bundle.RelicGoldRing != null) catalog.relicGoldRing = bundle.RelicGoldRing;
                if (bundle.RelicArchiveKey != null) catalog.relicArchiveKey = bundle.RelicArchiveKey;
                if (bundle.RelicBurnedNotebook != null) catalog.relicBurnedNotebook = bundle.RelicBurnedNotebook;
                if (bundle.RelicGenericLocket != null) catalog.relicGenericLocket = bundle.RelicGenericLocket;

                EditorUtility.SetDirty(catalog);
                updated++;
            }
            else
            {
                Debug.LogWarning($"{LogPrefix} Catálogo '{catalogPath}' não encontrado para ligar sprites de relíquias.");
            }

            AssetDatabase.SaveAssets();
            return updated;
        }

        private static int AssignRelicToStoryAsset(string assetPath, Sprite relicSprite)
        {
            if (relicSprite == null)
            {
                return 0;
            }

            SoulCaseData data = AssetDatabase.LoadAssetAtPath<SoulCaseData>(assetPath);
            if (data == null)
            {
                Debug.LogWarning($"{LogPrefix} Caso '{assetPath}' não encontrado.");
                return 0;
            }

            data.customRelicSprite = relicSprite;
            EditorUtility.SetDirty(data);
            return 1;
        }

        #endregion

        #region Helpers Gerais

        private static int ApplyFittedSprite(SpriteRenderer sr, Sprite sprite, Vector2 targetWorldSize, int sortingOrder)
        {
            if (sr == null || sprite == null)
            {
                return 0;
            }

            sr.enabled = true;
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Simple;
            sr.color = Color.white;
            sr.sortingOrder = sortingOrder;

            Vector2 rawSize = sprite.bounds.size;
            float sx = rawSize.x > 0.0001f ? targetWorldSize.x / rawSize.x : 1f;
            float sy = rawSize.y > 0.0001f ? targetWorldSize.y / rawSize.y : 1f;
            float fit = Mathf.Min(sx, sy);
            sr.transform.localScale = new Vector3(fit, fit, 1f);

            EditorUtility.SetDirty(sr);
            return 1;
        }

        private static void DisableRendererIfPresent(Scene scene, string path)
        {
            SpriteRenderer sr = FindSpriteRenderer(scene, path);
            if (sr != null)
            {
                sr.enabled = false;
                EditorUtility.SetDirty(sr);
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

        private static SpriteRenderer FindSpriteRenderer(Scene scene, string hierarchyPath)
        {
            Transform tf = FindTransform(scene, hierarchyPath);
            return tf != null ? tf.GetComponent<SpriteRenderer>() : null;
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
