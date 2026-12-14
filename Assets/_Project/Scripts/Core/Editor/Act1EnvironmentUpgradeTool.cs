using System;
using System.IO;
using System.Text;
using TMPro;
using TribunalDasAlmas.Mechanics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TribunalDasAlmas.Core.Editor
{
    /// <summary>
    /// Ferramenta Editor do Bloco 7A (Menu 10 — Revisada):
    /// 1) Reimporta bg_desk_surface e bg_booth_wall (Sprite, Point, Uncompressed, FullRect, maxTextureSize=4096)
    ///    e trava a hierarquia explícita de SortingOrder com z = 0 nos sprites:
    ///    - bg_booth_wall = -20 | Retrato = -15 | Vidro aramado = -14/-13 | Molduras/paredes Zona A = -12
    ///    - bg_desk_surface = -10 | Sombras >= -9 | Ferramentas/Carimbos/Interfone/Balança/Alavanca >= 5.
    /// 2) Restaura e centraliza os 3 carimbos (Repouso, Reencarnação, Expurgo) sobre a faixa de linho claro
    ///    (u=0.772..0.878, centro u=0.825; v=0.58, 0.43, 0.27) com etiquetas escuras (#231A14) sem placa preta,
    ///    e posiciona a Alavanca à direita (u=0.94).
    /// 3) Corrige a janela da Zona A removendo fundos/máscaras bloqueadores, exibindo bg_booth_wall e
    ///    harmonizando as paredes laterais da cabine em cinza-chumbo (#2B3033).
    /// 4) Alinha todas as etiquetas (Interfone, Tinta, Balança, Despacho) abaixo da base inferior de cada sprite
    ///    e imprime um relatório completo de verificação no Console.
    /// </summary>
    public static class Act1EnvironmentUpgradeTool
    {
        private const string LogPrefix = "[Act1EnvironmentUpgradeTool]";
        private const string DemoScenePath = "Assets/_Project/Scenes/Demo_Act1.unity";
        private const string EnvironmentFolder = "Assets/_Project/Art/Environment";
        private const string PropsFolder = "Assets/_Project/Art/Props";
        private const string CleanPropsFolder = "Assets/_Project/Art/Props/Clean";
        private const string PlaqueAssetPath = "Assets/_Project/Art/Environment/Plaque_Solid.png";

        private const string LayerBooth = "00_Background_Booth";
        private const string LayerDeskSurface = "10_DeskSurface";
        private const string LayerDeskProps = "20_DeskProps_Fixed";

        private static readonly Color ColorWarmCreamLabel = new Color32(0xF2, 0xE6, 0xC9, 0xFF); // #F2E6C9
        private static readonly Color ColorDarkInkLinen = new Color32(0x23, 0x1A, 0x14, 0xFF);   // #231A14
        private static readonly Color ColorDarkPlaqueBg = new Color(0.08f, 0.07f, 0.06f, 0.78f);
        private static readonly Color ColorWindowMetal = new Color32(0x1E, 0x23, 0x27, 0xFF);    // #1E2327
        private static readonly Color ColorAgedBrass = new Color32(0x8F, 0x76, 0x3B, 0xFF);      // #8F763B

        private const string ZoneAWallGenAssetPath = "Assets/_Project/Art/Environment/bg_zoneA_wall_gen.png";
        private const string BoothGlassGenAssetPath = "Assets/_Project/Art/Environment/bg_booth_glass_gen.png";

        [MenuItem("Tools/Demo Ato 1/10. Aplicar Bloco 7A (Mesa, Cabine e Game Feel)")]
        public static void ApplyBloco7AEnvironmentAndJuice()
        {
            try
            {
                EnsureFolderHierarchyExists(EnvironmentFolder);

                Sprite deskSurfaceSprite = FindAndImportEnvironmentSprite("bg_desk_surface", forceReimport: false);
                Sprite boothWallSprite = FindAndImportEnvironmentSprite("bg_booth_wall", forceReimport: false);
                Sprite solidPlaqueSprite = EnsureSolidPlaqueSprite();
                Sprite zoneAWallGenSprite = EnsureProceduralZoneAWallSprite();
                Sprite boothGlassGenSprite = EnsureProceduralBoothGlassSprite();

                Sprite stampRepousoSprite = FindPropSprite("prop_stamp_repouso");
                Sprite stampReencSprite = FindPropSprite("prop_stamp_reencarnacao");
                Sprite stampExpurgoSprite = FindPropSprite("prop_stamp_expurgo");

                if (!File.Exists(Path.GetFullPath(DemoScenePath)))
                {
                    Debug.LogWarning($"{LogPrefix} Artes importadas, mas '{DemoScenePath}' não existe.");
                    return;
                }

                Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                int applied = ApplyBloco7AToOpenScene(
                    scene,
                    deskSurfaceSprite,
                    boothWallSprite,
                    solidPlaqueSprite,
                    zoneAWallGenSprite,
                    boothGlassGenSprite,
                    stampRepousoSprite,
                    stampReencSprite,
                    stampExpurgoSprite,
                    out string report);

                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, DemoScenePath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (!saved)
                {
                    Debug.LogError($"{LogPrefix} Falha ao salvar '{DemoScenePath}'.");
                    return;
                }

                Debug.Log($"{LogPrefix} Bloco 7A aplicado e salvo em '{DemoScenePath}' (alterações: {applied}).\n{report}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} Erro ao aplicar Bloco 7A: {ex}");
            }
        }

        /// <summary>
        /// Chamado pelo Act1SetupTools para reaplicar automaticamente o Bloco 7A quando os assets já existirem.
        /// </summary>
        public static bool TryApplyExistingBloco7AAssetsToOpenScene(Scene scene)
        {
            if (!scene.IsValid())
            {
                return false;
            }

            string deskPath = FindImageAssetByStem(EnvironmentFolder, "bg_desk_surface");
            string boothPath = FindImageAssetByStem(EnvironmentFolder, "bg_booth_wall");

            Sprite deskSprite = !string.IsNullOrEmpty(deskPath) ? AssetDatabase.LoadAssetAtPath<Sprite>(deskPath) : null;
            Sprite boothSprite = !string.IsNullOrEmpty(boothPath) ? AssetDatabase.LoadAssetAtPath<Sprite>(boothPath) : null;
            Sprite plaqueSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PlaqueAssetPath);
            Sprite zoneAWallSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ZoneAWallGenAssetPath);
            Sprite boothGlassSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BoothGlassGenAssetPath);

            if (deskSprite == null && boothSprite == null)
            {
                return false;
            }

            return ApplyBloco7AToOpenScene(
                scene,
                deskSprite,
                boothSprite,
                plaqueSprite,
                zoneAWallSprite,
                boothGlassSprite,
                FindPropSprite("prop_stamp_repouso"),
                FindPropSprite("prop_stamp_reencarnacao"),
                FindPropSprite("prop_stamp_expurgo"),
                out _) > 0;
        }

        private static int ApplyBloco7AToOpenScene(
            Scene scene,
            Sprite deskSurfaceSprite,
            Sprite boothWallSprite,
            Sprite solidPlaqueSprite,
            Sprite zoneAWallGenSprite,
            Sprite boothGlassGenSprite,
            Sprite stampRepousoSprite,
            Sprite stampReencSprite,
            Sprite stampExpurgoSprite,
            out string verificationReport)
        {
            int applied = 0;

            SpriteRenderer existingDeskSr = FindSpriteRenderer(scene, "ZoneC_DeskSurface/Desk_FeltSurface");
            SpriteRenderer existingRepousoSr = FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_StampsRack/Stamp_Repouso/Stamp_Pad");
            bool preserveLowerDesk =
                existingDeskSr != null &&
                existingDeskSr.enabled &&
                existingDeskSr.sprite != null &&
                existingDeskSr.sprite.name.IndexOf("bg_desk_surface", StringComparison.OrdinalIgnoreCase) >= 0 &&
                existingRepousoSr != null &&
                existingRepousoSr.gameObject.activeInHierarchy &&
                existingRepousoSr.enabled &&
                existingRepousoSr.sortingOrder == 6;

            SpriteRenderer deskSr;
            Bounds deskBounds;

            if (preserveLowerDesk)
            {
                // Preserva 100% a metade inferior já aprovada (mesa, carimbos, balança, tinta, alavanca, etiquetas)
                deskSr = existingDeskSr;
                deskBounds = deskSr.bounds;
                if (deskBounds.size.x < 10f || deskBounds.size.y < 4f)
                {
                    deskBounds = new Bounds(new Vector3(0f, -4.55f, 0f), new Vector3(40.4f, 13.6f, 1f));
                }
            }
            else
            {
                // 1. Mesa (bg_desk_surface, sortingOrder = -10, z = 0)
                deskSr = ApplyDeskSurface(scene, deskSurfaceSprite, out deskBounds);
                if (deskSr != null) applied++;

                // 2. 3 Carimbos centralizados sobre o paninho estreito (u=0.825; v=0.59, 0.435, 0.28)
                applied += PositionAndRestoreStampsOnLinen(
                    scene,
                    deskBounds,
                    stampRepousoSprite,
                    stampReencSprite,
                    stampExpurgoSprite);

                // 3. Alavanca (u=0.94), Balança, Tinta, Interfone & Zona E com SortingOrder >= 5 e z = 0
                applied += PositionToolsAndAlignBelowBaseLabels(scene, deskBounds, solidPlaqueSprite);
            }

            // 4. Atualização cirúrgica da Zona A: parede texturizada (-22), janela encostada em deskBounds.max.y (-20),
            //    retrato apoiado no parapeito (-15), vidro translúcido limpo (-14) e moldura metálica+latão (-12)
            SpriteRenderer boothWallSr = ApplyBoothWindowAndTexturedWalls(
                scene,
                deskBounds,
                boothWallSprite,
                zoneAWallGenSprite,
                boothGlassGenSprite,
                solidPlaqueSprite);
            if (boothWallSr != null) applied++;

            // 5. Garante DeskJuiceController conectado à Main Camera
            if (EnsureDeskJuiceController(scene)) applied++;

            verificationReport = BuildVerificationReport(scene, deskSr, boothWallSr, deskBounds);
            return applied;
        }

        #region Importação de Artes

        private static Sprite FindAndImportEnvironmentSprite(string expectedStem, bool forceReimport)
        {
            string assetPath = FindImageAssetByStem(EnvironmentFolder, expectedStem);
            if (string.IsNullOrEmpty(assetPath))
            {
                Debug.LogWarning($"{LogPrefix} Arte esperada '{expectedStem}' (.png/.jpg/.jpeg) não encontrada em '{EnvironmentFolder}'.");
                return null;
            }

            ConfigureSpriteImporter(assetPath, pixelsPerUnit: 100f, maxTextureSize: 4096, forceReimport: forceReimport);
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite FindPropSprite(string stem)
        {
            string cleanPath = FindImageAssetByStem(CleanPropsFolder, $"{stem}_clean");
            if (!string.IsNullOrEmpty(cleanPath))
            {
                return AssetDatabase.LoadAssetAtPath<Sprite>(cleanPath);
            }

            string rawPath = FindImageAssetByStem(PropsFolder, stem);
            return !string.IsNullOrEmpty(rawPath) ? AssetDatabase.LoadAssetAtPath<Sprite>(rawPath) : null;
        }

        private static Sprite EnsureSolidPlaqueSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(PlaqueAssetPath);
            if (existing != null)
            {
                ConfigureSpriteImporter(PlaqueAssetPath, pixelsPerUnit: 4f, maxTextureSize: 64, forceReimport: false);
                return AssetDatabase.LoadAssetAtPath<Sprite>(PlaqueAssetPath);
            }

            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(Path.GetFullPath(PlaqueAssetPath), png);
            AssetDatabase.ImportAsset(PlaqueAssetPath, ImportAssetOptions.ForceSynchronousImport);
            ConfigureSpriteImporter(PlaqueAssetPath, pixelsPerUnit: 4f, maxTextureSize: 64, forceReimport: false);
            return AssetDatabase.LoadAssetAtPath<Sprite>(PlaqueAssetPath);
        }

        private static Sprite EnsureProceduralZoneAWallSprite()
        {
            const int w = 512;
            const int h = 128;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[w * h];

            // Chapa brutalista de aço/concreto (#272C2F .. #32383B) com dithering Bayer 4x4, costuras verticais e rebites
            int[,] bayer =
            {
                {  0,  8,  2, 10 },
                { 12,  4, 14,  6 },
                {  3, 11,  1,  9 },
                { 15,  7, 13,  5 }
            };

            Color32 colDark = new Color32(0x27, 0x2C, 0x2F, 0xFF);
            Color32 colMid = new Color32(0x2C, 0x32, 0x35, 0xFF);
            Color32 colLight = new Color32(0x32, 0x38, 0x3B, 0xFF);
            Color32 colSeamDark = new Color32(0x1D, 0x21, 0x24, 0xFF);
            Color32 colSeamEdge = new Color32(0x3A, 0x41, 0x45, 0xFF);
            Color32 colRivet = new Color32(0x46, 0x4D, 0x52, 0xFF);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                float edgeVignette = Mathf.Min(ny * 4.5f, (1f - ny) * 4.5f, 1f);

                for (int x = 0; x < w; x++)
                {
                    int localPanelX = x % 64;
                    Color32 baseCol;

                    if (localPanelX == 0)
                    {
                        baseCol = colSeamDark;
                    }
                    else if (localPanelX == 1)
                    {
                        baseCol = colSeamEdge;
                    }
                    else
                    {
                        float grad = Mathf.Lerp(0.15f, 0.78f, edgeVignette);
                        float dither = (bayer[y & 3, x & 3] + 0.5f) / 16f;
                        if (grad > dither + 0.28f)
                        {
                            baseCol = colLight;
                        }
                        else if (grad > dither - 0.15f)
                        {
                            baseCol = colMid;
                        }
                        else
                        {
                            baseCol = colDark;
                        }
                    }

                    // Pequenos rebites nas emendas superiores e inferiores dos painéis
                    bool isRivetY = (y >= 6 && y <= 8) || (y >= h - 9 && y <= h - 7);
                    bool isRivetX = (localPanelX >= 4 && localPanelX <= 5) || (localPanelX >= 59 && localPanelX <= 60);
                    if (isRivetY && isRivetX)
                    {
                        baseCol = (y == 6 || y == h - 9) ? colSeamDark : colRivet;
                    }

                    px[y * w + x] = baseCol;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(Path.GetFullPath(ZoneAWallGenAssetPath), png);
            AssetDatabase.ImportAsset(ZoneAWallGenAssetPath, ImportAssetOptions.ForceSynchronousImport);
            ConfigureSpriteImporter(ZoneAWallGenAssetPath, pixelsPerUnit: 16f, maxTextureSize: 1024, forceReimport: true);
            return AssetDatabase.LoadAssetAtPath<Sprite>(ZoneAWallGenAssetPath);
        }

        private static Sprite EnsureProceduralBoothGlassSprite()
        {
            const int w = 256;
            const int h = 128;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int edgeDist = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));

                    // Vidro quase transparente azul-esverdeado frio (alpha ~ 0.05) + inner bevel sutil
                    float r = 0.49f;
                    float g = 0.66f;
                    float b = 0.69f;
                    float a = 0.05f;

                    if (edgeDist < 4)
                    {
                        float bevelT = 1f - (edgeDist / 4f);
                        r = Mathf.Lerp(r, 0.12f, bevelT * 0.7f);
                        g = Mathf.Lerp(g, 0.16f, bevelT * 0.7f);
                        b = Mathf.Lerp(b, 0.18f, bevelT * 0.7f);
                        a = Mathf.Lerp(a, 0.22f, bevelT);
                    }
                    else
                    {
                        // Apenas 2 reflexos diagonais sutis (alpha 0.08 - 0.11) mantendo 100% de nitidez no rosto
                        float diag = (x * 0.62f) + y;
                        bool streak1 = diag >= 92f && diag <= 104f;
                        bool streak2 = diag >= 166f && diag <= 173f;
                        if (streak1 || streak2)
                        {
                            r = 0.84f;
                            g = 0.94f;
                            b = 0.96f;
                            a = streak1 ? 0.105f : 0.082f;
                        }
                    }

                    px[y * w + x] = new Color(r, g, b, a);
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            File.WriteAllBytes(Path.GetFullPath(BoothGlassGenAssetPath), png);
            AssetDatabase.ImportAsset(BoothGlassGenAssetPath, ImportAssetOptions.ForceSynchronousImport);
            ConfigureSpriteImporter(BoothGlassGenAssetPath, pixelsPerUnit: 16f, maxTextureSize: 512, forceReimport: true);
            return AssetDatabase.LoadAssetAtPath<Sprite>(BoothGlassGenAssetPath);
        }

        private static string FindImageAssetByStem(string folderAssetPath, string stem)
        {
            if (!AssetDatabase.IsValidFolder(folderAssetPath)) return null;
            string fullDir = Path.GetFullPath(folderAssetPath);
            if (!Directory.Exists(fullDir)) return null;

            string[] files = Directory.GetFiles(fullDir, "*.*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                string ext = Path.GetExtension(files[i]).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") continue;

                string fileStem = Path.GetFileNameWithoutExtension(files[i]);
                if (string.Equals(fileStem, stem, StringComparison.OrdinalIgnoreCase))
                {
                    return $"{folderAssetPath}/{Path.GetFileName(files[i])}";
                }
            }
            return null;
        }

        private static void ConfigureSpriteImporter(string assetPath, float pixelsPerUnit, int maxTextureSize, bool forceReimport)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            bool needsReimport = forceReimport ||
                importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                !Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit) ||
                importer.filterMode != FilterMode.Point ||
                importer.wrapMode != TextureWrapMode.Clamp ||
                importer.mipmapEnabled ||
                importer.maxTextureSize != maxTextureSize ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                settings.spriteMeshType != SpriteMeshType.FullRect;

            if (!needsReimport) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = maxTextureSize;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spritePixelsPerUnit = pixelsPerUnit;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
        }

        #endregion

        #region 1. Superfície da Bancada (bg_desk_surface, sortingOrder = -10)

        private static SpriteRenderer ApplyDeskSurface(Scene scene, Sprite deskSurfaceSprite, out Bounds deskBounds)
        {
            const float targetWidth = 40.4f;
            const float targetHeight = 13.6f;
            Vector3 deskCenter = new Vector3(0f, -4.55f, 0f);
            deskBounds = new Bounds(deskCenter, new Vector3(targetWidth, targetHeight, 1f));

            SpriteRenderer deskSr = FindSpriteRenderer(scene, "ZoneC_DeskSurface/Desk_FeltSurface");
            if (deskSr == null)
            {
                Debug.LogWarning($"{LogPrefix} 'ZoneC_DeskSurface/Desk_FeltSurface' não encontrado.");
                return null;
            }

            string deskLayer = ResolveSortingLayerOrDefault(LayerDeskSurface);

            if (deskSurfaceSprite != null)
            {
                deskSr.sprite = deskSurfaceSprite;
            }

            deskSr.gameObject.SetActive(true);
            deskSr.enabled = true;
            deskSr.drawMode = SpriteDrawMode.Simple;
            deskSr.color = Color.white;
            deskSr.sortingLayerName = deskLayer;
            deskSr.sortingOrder = -10;

            Vector2 rawSize = deskSr.sprite != null ? deskSr.sprite.bounds.size : new Vector2(27.2f, 15.3f);
            deskSr.transform.position = deskCenter;
            deskSr.transform.localRotation = Quaternion.identity;
            deskSr.transform.localScale = new Vector3(
                rawSize.x > 0.0001f ? targetWidth / rawSize.x : 1f,
                rawSize.y > 0.0001f ? targetHeight / rawSize.y : 1f,
                1f);
            EditorUtility.SetDirty(deskSr.gameObject);

            if (deskSr.bounds.size.x > 10f && deskSr.bounds.size.y > 4f)
            {
                deskBounds = deskSr.bounds;
            }

            // Desativa retângulos procedurais antigos para não cobrirem bg_desk_surface
            DisableRendererIfPresent(scene, "ZoneB_WeighingScaleArea/Desk_LeftBorder");
            DisableRendererIfPresent(scene, "ZoneC_DeskSurface/Desk_CenterFrame");
            DisableRendererIfPresent(scene, "ZoneC_DeskSurface/Desk_TopBlotterTrim");
            DisableRendererIfPresent(scene, "ZoneD_ToolsAndControls/Desk_RightToolsBase");

            // Divisória superior entre Zona A e a mesa
            SpriteRenderer upperTrimSr = FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_UpperTrim");
            if (upperTrimSr != null)
            {
                upperTrimSr.enabled = true;
                upperTrimSr.sortingLayerName = deskLayer;
                upperTrimSr.sortingOrder = -9;
                upperTrimSr.transform.position = new Vector3(0f, 2.2f, 0f);
                EditorUtility.SetDirty(upperTrimSr.gameObject);
            }

            return deskSr;
        }

        #endregion

        #region 2. Zona A Cirúrgica (Parede -22, bg_booth_wall -20, Retrato -15, Vidro -14, Moldura -12)

        private static SpriteRenderer ApplyBoothWindowAndTexturedWalls(
            Scene scene,
            Bounds deskBounds,
            Sprite boothWallSprite,
            Sprite zoneAWallGenSprite,
            Sprite boothGlassGenSprite,
            Sprite solidPlaqueSprite)
        {
            Transform zoneATf = FindTransform(scene, "ZoneA_BoothBackground");
            Transform windowRootTf = FindTransform(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow");
            if (zoneATf == null || windowRootTf == null)
            {
                Debug.LogWarning($"{LogPrefix} Hierarquia de 'ZoneA_BoothBackground/Booth_WiredGlassWindow' não encontrada.");
                return null;
            }

            string boothLayer = ResolveSortingLayerOrDefault(LayerBooth);

            // Alinha a borda inferior da janela exatamente em deskBounds.max.y (zero vão flutuando)
            float deskMaxY = deskBounds.max.y;
            float winBottom = deskMaxY;
            const float winTop = 9.35f; // Alinhada com o topo do Placar/Relógio/Interfone deixando moldura superior
            const float apertureW = 14.8f;
            float apertureH = Mathf.Max(4.5f, winTop - winBottom);
            float winCenterY = (winBottom + winTop) * 0.5f;

            windowRootTf.position = new Vector3(-4.2f, winCenterY, 0f);
            windowRootTf.localRotation = Quaternion.identity;
            windowRootTf.localScale = Vector3.one;
            EditorUtility.SetDirty(windowRootTf);

            // 1. Desativa painéis chapados antigos / moldura antiga / grade quadriculada pesada
            Transform oldLeadWalls = zoneATf.Find("Booth_LeadGrayOuterWalls");
            if (oldLeadWalls != null)
            {
                oldLeadWalls.gameObject.SetActive(false);
                EditorUtility.SetDirty(oldLeadWalls.gameObject);
            }

            DisableRendererIfPresent(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Window_Frame");
            DisableRendererIfPresent(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Window_Interior");

            Transform wiredOverlayTf = windowRootTf.Find("Window_WiredGlassOverlay");
            if (wiredOverlayTf != null)
            {
                SpriteRenderer wireSr = wiredOverlayTf.GetComponent<SpriteRenderer>();
                if (wireSr != null) wireSr.enabled = false;
                wiredOverlayTf.gameObject.SetActive(false);
                EditorUtility.SetDirty(wiredOverlayTf.gameObject);
            }

            // 2. Parede externa da Zona A com textura procedural pixel art (-22) encostando em deskMaxY
            Transform outerWallTf = FindOrCreateChild(zoneATf, "Booth_Wall");
            outerWallTf.gameObject.SetActive(true);
            SpriteRenderer outerWallSr = GetOrAddSpriteRenderer(outerWallTf.gameObject);
            if (zoneAWallGenSprite != null) outerWallSr.sprite = zoneAWallGenSprite;
            outerWallSr.enabled = outerWallSr.sprite != null;
            outerWallSr.drawMode = SpriteDrawMode.Simple;
            outerWallSr.color = Color.white;
            outerWallSr.sortingLayerName = boothLayer;
            outerWallSr.sortingOrder = -22;

            const float outerWallTop = 11.75f;
            float outerWallH = outerWallTop - deskMaxY;
            outerWallTf.position = new Vector3(0f, (deskMaxY + outerWallTop) * 0.5f, 0f);
            outerWallTf.localRotation = Quaternion.identity;
            if (outerWallSr.sprite != null)
            {
                Vector2 rawOuter = outerWallSr.sprite.bounds.size;
                outerWallTf.localScale = new Vector3(
                    rawOuter.x > 0.0001f ? 42.0f / rawOuter.x : 1f,
                    rawOuter.y > 0.0001f ? outerWallH / rawOuter.y : 1f,
                    1f);
            }
            EditorUtility.SetDirty(outerWallTf.gameObject);

            // Posiciona Booth_UpperTrim atrás da moldura/parapeito para não competir com o parapeito da janela
            SpriteRenderer upperTrimSr = FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_UpperTrim");
            if (upperTrimSr != null)
            {
                upperTrimSr.enabled = true;
                upperTrimSr.sortingLayerName = boothLayer;
                upperTrimSr.sortingOrder = -13;
                upperTrimSr.transform.position = new Vector3(0f, deskMaxY, 0f);
                EditorUtility.SetDirty(upperTrimSr.gameObject);
            }

            // 3. Fundo interno da janela (bg_booth_wall) encostado exatamente em deskMaxY (-20, Color.white, z=0)
            Transform windowInteriorTf = FindOrCreateChild(windowRootTf, "Window_Interior");
            windowInteriorTf.localPosition = Vector3.zero;
            windowInteriorTf.localRotation = Quaternion.identity;
            windowInteriorTf.localScale = Vector3.one;

            Transform backdropTf = FindOrCreateChild(windowInteriorTf, "Booth_WallBackdrop");
            backdropTf.localPosition = Vector3.zero;
            backdropTf.localRotation = Quaternion.identity;

            SpriteRenderer wallSr = GetOrAddSpriteRenderer(backdropTf.gameObject);
            if (boothWallSprite != null) wallSr.sprite = boothWallSprite;
            wallSr.gameObject.SetActive(true);
            wallSr.enabled = wallSr.sprite != null;
            wallSr.drawMode = SpriteDrawMode.Simple;
            wallSr.color = Color.white;
            wallSr.maskInteraction = SpriteMaskInteraction.None;
            wallSr.sortingLayerName = boothLayer;
            wallSr.sortingOrder = -20;

            if (wallSr.sprite != null)
            {
                Vector2 rawWall = wallSr.sprite.bounds.size;
                backdropTf.localScale = new Vector3(
                    rawWall.x > 0.0001f ? apertureW / rawWall.x : 1f,
                    rawWall.y > 0.0001f ? apertureH / rawWall.y : 1f,
                    1f);
            }
            EditorUtility.SetDirty(backdropTf.gameObject);

            // 4. Máscara exata do vão para impedir retrato de vazar e apoio no parapeito inferior (-15)
            Transform maskTf = FindOrCreateChild(windowInteriorTf, "Booth_WindowApertureMask");
            maskTf.gameObject.SetActive(solidPlaqueSprite != null);
            maskTf.localPosition = Vector3.zero;
            maskTf.localRotation = Quaternion.identity;

            SpriteMask mask = maskTf.GetComponent<SpriteMask>();
            if (mask == null) mask = maskTf.gameObject.AddComponent<SpriteMask>();
            mask.enabled = solidPlaqueSprite != null;
            if (solidPlaqueSprite != null)
            {
                mask.sprite = solidPlaqueSprite;
                Vector2 rawMask = solidPlaqueSprite.bounds.size;
                maskTf.localScale = new Vector3(
                    rawMask.x > 0.0001f ? apertureW / rawMask.x : apertureW,
                    rawMask.y > 0.0001f ? apertureH / rawMask.y : apertureH,
                    1f);
            }
            mask.isCustomRangeActive = true;
            mask.backSortingLayerID = SortingLayer.NameToID(boothLayer);
            mask.backSortingOrder = -21;
            mask.frontSortingLayerID = SortingLayer.NameToID(boothLayer);
            mask.frontSortingOrder = -15;
            EditorUtility.SetDirty(maskTf.gameObject);

            Transform silhouetteTf = windowRootTf.Find("Soul_Silhouette");
            if (silhouetteTf != null)
            {
                silhouetteTf.localPosition = Vector3.zero;
                silhouetteTf.localRotation = Quaternion.identity;
                silhouetteTf.localScale = Vector3.one;

                ModularPortraitView portraitView = silhouetteTf.GetComponent<ModularPortraitView>();
                if (portraitView != null)
                {
                    SerializedObject pvSo = new SerializedObject(portraitView);
                    pvSo.Update();
                    SerializedProperty alignProp = pvSo.FindProperty("alignBottomToSill");
                    if (alignProp != null) alignProp.boolValue = true;
                    SerializedProperty sillProp = pvSo.FindProperty("sillLocalY");
                    if (sillProp != null) sillProp.floatValue = -apertureH * 0.5f;
                    SerializedProperty clipProp = pvSo.FindProperty("clipInsideWindowMask");
                    if (clipProp != null) clipProp.boolValue = true;
                    SerializedProperty maxWProp = pvSo.FindProperty("customPortraitMaxWidth");
                    if (maxWProp != null) maxWProp.floatValue = 7.8f;
                    SerializedProperty maxHProp = pvSo.FindProperty("customPortraitMaxHeight");
                    if (maxHProp != null) maxHProp.floatValue = Mathf.Clamp(apertureH - 0.35f, 5.5f, 6.9f);
                    pvSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(portraitView);
                }

                SpriteRenderer customSr = silhouetteTf.Find("Portrait_SlideRoot/CustomPortraitSprite")?.GetComponent<SpriteRenderer>();
                if (customSr != null)
                {
                    customSr.sortingLayerName = boothLayer;
                    customSr.sortingOrder = -15;
                    customSr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                    EditorUtility.SetDirty(customSr);
                }
                EditorUtility.SetDirty(silhouetteTf.gameObject);
            }

            // 5. Vidro translúcido limpo anos 1960 (sortingOrder = -14, exatamente nos bounds da janela)
            Transform glassTintTf = FindOrCreateChild(windowRootTf, "Window_GlassTint");
            glassTintTf.gameObject.SetActive(true);
            glassTintTf.localPosition = Vector3.zero;
            glassTintTf.localRotation = Quaternion.identity;

            SpriteRenderer glassSr = GetOrAddSpriteRenderer(glassTintTf.gameObject);
            if (boothGlassGenSprite != null) glassSr.sprite = boothGlassGenSprite;
            glassSr.enabled = glassSr.sprite != null;
            glassSr.drawMode = SpriteDrawMode.Simple;
            glassSr.color = Color.white;
            glassSr.sortingLayerName = boothLayer;
            glassSr.sortingOrder = -14;
            if (glassSr.sprite != null)
            {
                Vector2 rawGlass = glassSr.sprite.bounds.size;
                glassTintTf.localScale = new Vector3(
                    rawGlass.x > 0.0001f ? apertureW / rawGlass.x : 1f,
                    rawGlass.y > 0.0001f ? apertureH / rawGlass.y : 1f,
                    1f);
            }
            EditorUtility.SetDirty(glassTintTf.gameObject);

            // 6. Moldura metálica escura com detalhe em latão + parapeito inferior mais espesso (sortingOrder = -12)
            if (solidPlaqueSprite != null)
            {
                const float sideT = 0.32f;
                const float topT = 0.32f;
                const float sillT = 0.44f; // Parapeito inferior mais espesso separando o vidro da mesa
                const float brassT = 0.07f;

                ConfigureSolidPanel(windowRootTf, "WindowFrame_Top", solidPlaqueSprite, ColorWindowMetal, boothLayer, -12,
                    new Vector3(0f, apertureH * 0.5f + brassT + topT * 0.5f, 0f), new Vector2(apertureW + (sideT + brassT) * 2f, topT));
                ConfigureSolidPanel(windowRootTf, "WindowFrame_Bottom", solidPlaqueSprite, ColorWindowMetal, boothLayer, -12,
                    new Vector3(0f, -apertureH * 0.5f - 0.03f - sillT * 0.5f, 0f), new Vector2(apertureW + (sideT + brassT) * 2f, sillT));
                ConfigureSolidPanel(windowRootTf, "WindowFrame_Left", solidPlaqueSprite, ColorWindowMetal, boothLayer, -12,
                    new Vector3(-apertureW * 0.5f - brassT - sideT * 0.5f, 0f, 0f), new Vector2(sideT, apertureH + (brassT * 2f)));
                ConfigureSolidPanel(windowRootTf, "WindowFrame_Right", solidPlaqueSprite, ColorWindowMetal, boothLayer, -12,
                    new Vector3(apertureW * 0.5f + brassT + sideT * 0.5f, 0f, 0f), new Vector2(sideT, apertureH + (brassT * 2f)));

                // Frisos finos de latão envelhecido contornando as 4 bordas internas sem sobreposição
                ConfigureSolidPanel(windowRootTf, "WindowBrass_Top", solidPlaqueSprite, ColorAgedBrass, boothLayer, -12,
                    new Vector3(0f, apertureH * 0.5f + brassT * 0.5f, 0f), new Vector2(apertureW + brassT * 2f, brassT));
                ConfigureSolidPanel(windowRootTf, "WindowBrass_Bottom", solidPlaqueSprite, ColorAgedBrass, boothLayer, -12,
                    new Vector3(0f, -apertureH * 0.5f + brassT * 0.5f - 0.03f, 0f), new Vector2(apertureW + brassT * 2f, brassT));
                ConfigureSolidPanel(windowRootTf, "WindowBrass_Left", solidPlaqueSprite, ColorAgedBrass, boothLayer, -12,
                    new Vector3(-apertureW * 0.5f - brassT * 0.5f, 0f, 0f), new Vector2(brassT, apertureH));
                ConfigureSolidPanel(windowRootTf, "WindowBrass_Right", solidPlaqueSprite, ColorAgedBrass, boothLayer, -12,
                    new Vector3(apertureW * 0.5f + brassT * 0.5f, 0f, 0f), new Vector2(brassT, apertureH));
            }

            // Mantém Quadro de Cotas e Relógio acima da parede texturizada (-22)
            ApplySortingToBoardAndClock(zoneATf, boothLayer);

            return wallSr;
        }

        private static void ApplySortingToBoardAndClock(Transform zoneATf, string boothLayer)
        {
            Transform quotaTf = zoneATf.Find("Booth_QuotaBoard");
            if (quotaTf != null)
            {
                Vector3 qp = quotaTf.position; qp.z = 0f; quotaTf.position = qp;
                SpriteRenderer qFrame = quotaTf.Find("QuotaBoard_Frame")?.GetComponent<SpriteRenderer>();
                if (qFrame != null) { qFrame.sortingLayerName = boothLayer; qFrame.sortingOrder = -11; EditorUtility.SetDirty(qFrame); }
                SpriteRenderer qSlate = quotaTf.Find("QuotaBoard_Slate")?.GetComponent<SpriteRenderer>();
                if (qSlate != null) { qSlate.sortingLayerName = boothLayer; qSlate.sortingOrder = -10; EditorUtility.SetDirty(qSlate); }
                MeshRenderer qText = quotaTf.Find("QuotaBoard_Text")?.GetComponent<MeshRenderer>();
                if (qText != null) { qText.sortingLayerName = boothLayer; qText.sortingOrder = -8; EditorUtility.SetDirty(qText); }
            }

            Transform clockTf = zoneATf.Find("ZoneA_ShiftClock");
            if (clockTf != null)
            {
                Vector3 cp = clockTf.position; cp.z = 0f; clockTf.position = cp;
                SpriteRenderer face = clockTf.Find("Clock_Face")?.GetComponent<SpriteRenderer>();
                if (face != null) { face.sortingLayerName = boothLayer; face.sortingOrder = -11; EditorUtility.SetDirty(face); }
                SpriteRenderer hour = clockTf.Find("Clock_HourHandPivot/HourHand")?.GetComponent<SpriteRenderer>();
                if (hour != null) { hour.sortingLayerName = boothLayer; hour.sortingOrder = -9; EditorUtility.SetDirty(hour); }
                SpriteRenderer min = clockTf.Find("Clock_MinuteHandPivot/MinuteHand")?.GetComponent<SpriteRenderer>();
                if (min != null) { min.sortingLayerName = boothLayer; min.sortingOrder = -8; EditorUtility.SetDirty(min); }
                SpriteRenderer pin = clockTf.Find("Clock_CenterPin")?.GetComponent<SpriteRenderer>();
                if (pin != null) { pin.sortingLayerName = boothLayer; pin.sortingOrder = -7; EditorUtility.SetDirty(pin); }
                MeshRenderer readout = clockTf.Find("Clock_Readout")?.GetComponent<MeshRenderer>();
                if (readout != null) { readout.sortingLayerName = boothLayer; readout.sortingOrder = -8; EditorUtility.SetDirty(readout); }
            }
        }

        #endregion

        #region 3. 3 Carimbos Centralizados no Paninho de Linho Claro (u=0.825; v=0.58, 0.43, 0.27)

        private static int PositionAndRestoreStampsOnLinen(
            Scene scene,
            Bounds deskBounds,
            Sprite stampRepousoSprite,
            Sprite stampReencSprite,
            Sprite stampExpurgoSprite)
        {
            Transform rackTf = FindTransform(scene, "ZoneD_ToolsAndControls/Tool_StampsRack");
            if (rackTf == null)
            {
                Debug.LogWarning($"{LogPrefix} 'ZoneD_ToolsAndControls/Tool_StampsRack' não encontrado.");
                return 0;
            }

            string propsLayer = ResolveSortingLayerOrDefault(LayerDeskProps);

            float clothCenterX = Mathf.Lerp(deskBounds.min.x, deskBounds.max.x, 0.825f);
            float clothWidth = (0.878f - 0.772f) * deskBounds.size.x;
            float repousoY = Mathf.Lerp(deskBounds.min.y, deskBounds.max.y, 0.59f);
            float reencY = Mathf.Lerp(deskBounds.min.y, deskBounds.max.y, 0.435f);
            float expurgoY = Mathf.Lerp(deskBounds.min.y, deskBounds.max.y, 0.28f);

            rackTf.gameObject.SetActive(true);
            rackTf.position = new Vector3(clothCenterX, reencY, 0f);
            rackTf.localRotation = Quaternion.identity;
            rackTf.localScale = Vector3.one;
            EditorUtility.SetDirty(rackTf);

            Transform staticLabelsRoot = FindOrCreateChild(rackTf, "Stamps_StaticLabels");
            staticLabelsRoot.localPosition = Vector3.zero;
            staticLabelsRoot.localRotation = Quaternion.identity;
            staticLabelsRoot.localScale = Vector3.one;

            (string slotName, string staticLabelName, string legacyLabelName, float worldY, Sprite sprite)[] stampDefs =
            {
                ("Stamp_Repouso", "StampLabel_Repouso", "Stamp_Label", repousoY, stampRepousoSprite),
                ("Stamp_Reencarnacao", "StampLabel_Reencarnacao", "Stamp_Label", reencY, stampReencSprite),
                ("Stamp_Expurgo", "StampLabel_Expurgo", "Stamp_Label", expurgoY, stampExpurgoSprite)
            };

            int applied = 0;
            float maxStampW = clothWidth * 0.85f;
            const float maxStampH = 2.00f;

            StampController stampController = rackTf.GetComponent<StampController>();
            SerializedObject stampSo = stampController != null ? new SerializedObject(stampController) : null;
            if (stampSo != null) stampSo.Update();

            for (int i = 0; i < stampDefs.Length; i++)
            {
                var def = stampDefs[i];
                Transform slotTf = rackTf.Find(def.slotName);
                if (slotTf == null) continue;

                slotTf.gameObject.SetActive(true);
                slotTf.position = new Vector3(clothCenterX, def.worldY, 0f);
                slotTf.localRotation = Quaternion.identity;
                slotTf.localScale = Vector3.one;
                EditorUtility.SetDirty(slotTf.gameObject);

                // Desativa cabo antigo procedural caso ainda exista
                DisableRendererIfPresent(scene, $"ZoneD_ToolsAndControls/Tool_StampsRack/{def.slotName}/Stamp_Handle");

                SpriteRenderer padSr = slotTf.Find("Stamp_Pad")?.GetComponent<SpriteRenderer>();
                Vector2 stampWorldSize = new Vector2(1.45f, 1.30f);

                if (padSr != null)
                {
                    padSr.gameObject.SetActive(true);
                    padSr.enabled = true;
                    if (def.sprite != null) padSr.sprite = def.sprite;
                    padSr.drawMode = SpriteDrawMode.Simple;
                    padSr.color = Color.white;
                    padSr.sortingLayerName = propsLayer;
                    padSr.sortingOrder = 6;

                    padSr.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                    padSr.transform.localRotation = Quaternion.identity;

                    if (padSr.sprite != null)
                    {
                        Vector2 raw = padSr.sprite.bounds.size;
                        float fit = Mathf.Min(
                            raw.x > 0.0001f ? maxStampW / raw.x : 1f,
                            raw.y > 0.0001f ? maxStampH / raw.y : 1f);
                        padSr.transform.localScale = new Vector3(fit, fit, 1f);
                        stampWorldSize = new Vector2(raw.x * fit, raw.y * fit);
                    }

                    EditorUtility.SetDirty(padSr.gameObject);
                    applied++;
                }

                BoxCollider2D col = slotTf.GetComponent<BoxCollider2D>();
                if (col != null)
                {
                    col.size = new Vector2(Mathf.Max(1.35f, stampWorldSize.x + 0.15f), Mathf.Max(1.30f, stampWorldSize.y + 0.10f));
                    col.offset = new Vector2(0f, 0.06f);
                    EditorUtility.SetDirty(col);
                }

                // Move etiqueta para Stamps_StaticLabels (fixa, sem placa preta, tinta escura #231A14)
                Transform labelTf = slotTf.Find(def.legacyLabelName);
                if (labelTf != null)
                {
                    Transform dup = staticLabelsRoot.Find(def.staticLabelName);
                    if (dup != null && dup != labelTf) UnityEngine.Object.DestroyImmediate(dup.gameObject);
                    labelTf.name = def.staticLabelName;
                    labelTf.SetParent(staticLabelsRoot, false);
                }
                else
                {
                    labelTf = staticLabelsRoot.Find(def.staticLabelName);
                }

                if (labelTf != null)
                {
                    // Desativa placa escura atrás da etiqueta sobre o linho creme claro
                    SpriteRenderer oldPlaque = labelTf.Find("Label_PlaqueBg")?.GetComponent<SpriteRenderer>();
                    if (oldPlaque != null)
                    {
                        oldPlaque.enabled = false;
                        oldPlaque.gameObject.SetActive(false);
                        EditorUtility.SetDirty(oldPlaque.gameObject);
                    }

                    float targetWorldY = def.worldY - 0.96f;
                    float localY = targetWorldY - rackTf.position.y;
                    SetTransformOrRectLocalPosition(labelTf, new Vector3(0f, localY, 0f));

                    TMP_Text tmp = labelTf.GetComponent<TMP_Text>();
                    if (tmp != null)
                    {
                        tmp.color = ColorDarkInkLinen;
                        tmp.rectTransform.sizeDelta = new Vector2(clothWidth * 0.94f, 0.46f);
                        tmp.enableAutoSizing = true;
                        tmp.fontSizeMin = 2.0f;
                        tmp.fontSizeMax = 2.8f;
                        tmp.fontSize = 2.7f;
                        tmp.alignment = TextAlignmentOptions.Center;

                        MeshRenderer mr = tmp.GetComponent<MeshRenderer>();
                        if (mr != null)
                        {
                            mr.sortingLayerName = propsLayer;
                            mr.sortingOrder = 7;
                            EditorUtility.SetDirty(mr);
                        }
                        EditorUtility.SetDirty(tmp);
                    }

                    EditorUtility.SetDirty(labelTf.gameObject);
                }

                // Atualiza restingWorldPosition serializada no StampController
                if (stampSo != null)
                {
                    SerializedProperty slotsProp = stampSo.FindProperty("stampSlots");
                    if (slotsProp != null && slotsProp.isArray && i < slotsProp.arraySize)
                    {
                        SerializedProperty elem = slotsProp.GetArrayElementAtIndex(i);
                        SerializedProperty restProp = elem.FindPropertyRelative("restingWorldPosition");
                        if (restProp != null) restProp.vector3Value = slotTf.position;
                    }
                }
            }

            if (stampSo != null)
            {
                SerializedProperty restOrderProp = stampSo.FindProperty("restingStampSortingOrder");
                if (restOrderProp != null) restOrderProp.intValue = 6;
                SerializedProperty labelOffsetProp = stampSo.FindProperty("staticLabelOffsetY");
                if (labelOffsetProp != null) labelOffsetProp.floatValue = -0.96f;
                SerializedProperty baseOffsetProp = stampSo.FindProperty("stampBaseOffsetFromCenter");
                if (baseOffsetProp != null) baseOffsetProp.vector2Value = new Vector2(0f, -0.76f);
                SerializedProperty markSizeProp = stampSo.FindProperty("calibratedStampMarkSize");
                if (markSizeProp != null) markSizeProp.vector2Value = new Vector2(1.55f, 0.54f);
                stampSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(stampController);
            }

            return applied;
        }

        #endregion

        #region 4. Alavanca, Balança, Tinta, Interfone & Etiquetas Abaixo das Bases

        private static int PositionToolsAndAlignBelowBaseLabels(
            Scene scene,
            Bounds deskBounds,
            Sprite solidPlaqueSprite)
        {
            int count = 0;
            string propsLayer = ResolveSortingLayerOrDefault(LayerDeskProps);

            float clothCenterX = Mathf.Lerp(deskBounds.min.x, deskBounds.max.x, 0.825f);
            float inkTopY = Mathf.Lerp(deskBounds.min.y, deskBounds.max.y, 0.855f);
            float leverX = Mathf.Lerp(deskBounds.min.x, deskBounds.max.x, 0.940f);

            // 1. Tinteiro de Tinta Reveladora (acima do paninho, sortingOrder = 5)
            Transform inkTf = FindTransform(scene, "ZoneD_ToolsAndControls/Tool_RevealingInk");
            if (inkTf != null)
            {
                inkTf.position = new Vector3(clothCenterX, inkTopY, 0f);
                SpriteRenderer glassSr = inkTf.Find("Inkwell_Glass")?.GetComponent<SpriteRenderer>();
                float glassMinY = inkTopY - 1.15f;
                if (glassSr != null)
                {
                    glassSr.sortingLayerName = propsLayer;
                    glassSr.sortingOrder = 5;
                    glassSr.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                    if (glassSr.sprite != null)
                    {
                        Vector2 raw = glassSr.sprite.bounds.size;
                        float fit = Mathf.Min(2.35f / Mathf.Max(0.01f, raw.x), 2.35f / Mathf.Max(0.01f, raw.y));
                        glassSr.transform.localScale = new Vector3(fit, fit, 1f);
                    }
                    glassMinY = glassSr.bounds.size.y > 0.1f ? glassSr.bounds.min.y : (inkTopY - 1.1f);
                    EditorUtility.SetDirty(glassSr.gameObject);
                }

                Transform counterTf = inkTf.Find("Inkwell_Counter");
                if (counterTf != null)
                {
                    float counterLocalY = (glassMinY - 0.42f) - inkTf.position.y;
                    AlignCompactDarkLabel(counterTf, counterLocalY, new Vector2(2.05f, 0.88f), propsLayer, solidPlaqueSprite);
                    count++;
                }
                EditorUtility.SetDirty(inkTf.gameObject);
            }

            // 2. Alavanca Pneumática (faixa direita em u=0.94, base=5, manopla=6, z=0)
            Transform leverTf = FindTransform(scene, "ZoneD_ToolsAndControls/Tool_PneumaticLever");
            if (leverTf != null)
            {
                leverTf.position = new Vector3(leverX, deskBounds.center.y, 0f);
                SpriteRenderer housingSr = leverTf.Find("Lever_Housing")?.GetComponent<SpriteRenderer>();
                float leverMinY = deskBounds.center.y - 1.6f;
                if (housingSr != null)
                {
                    housingSr.transform.localPosition = Vector3.zero;
                    housingSr.sortingLayerName = propsLayer;
                    housingSr.sortingOrder = 5;
                    leverMinY = housingSr.bounds.size.y > 0.1f ? housingSr.bounds.min.y : (deskBounds.center.y - 1.6f);
                    EditorUtility.SetDirty(housingSr.gameObject);
                }

                Transform handleTf = leverTf.Find("Lever_Handle");
                if (handleTf != null)
                {
                    Vector3 hp = handleTf.localPosition; hp.z = 0f; handleTf.localPosition = hp;
                    SpriteRenderer knobSr = handleTf.Find("Handle_Knob")?.GetComponent<SpriteRenderer>();
                    if (knobSr != null)
                    {
                        knobSr.transform.localPosition = Vector3.zero;
                        knobSr.sortingLayerName = propsLayer;
                        knobSr.sortingOrder = 6;
                        EditorUtility.SetDirty(knobSr.gameObject);
                    }
                }

                Transform leverLabelTf = leverTf.Find("Lever_Label");
                if (leverLabelTf != null)
                {
                    float labelLocalY = (leverMinY - 0.36f) - leverTf.position.y;
                    AlignCompactDarkLabel(leverLabelTf, labelLocalY, new Vector2(2.35f, 0.52f), propsLayer, solidPlaqueSprite);
                    count++;
                }
                EditorUtility.SetDirty(leverTf.gameObject);
            }

            // 3. Balança do Pesar (pedestal=5, travessão=6, z=0)
            Transform scaleTf = FindTransform(scene, "ZoneB_WeighingScaleArea/WeighingScale");
            if (scaleTf != null)
            {
                Vector3 sp = scaleTf.position; sp.z = 0f; scaleTf.position = sp;
                SpriteRenderer pillarSr = scaleTf.Find("Scale_Pillar")?.GetComponent<SpriteRenderer>();
                float scaleMinY = scaleTf.position.y - 3.6f;
                if (pillarSr != null)
                {
                    Vector3 pp = pillarSr.transform.localPosition; pp.z = 0f; pillarSr.transform.localPosition = pp;
                    pillarSr.sortingLayerName = propsLayer;
                    pillarSr.sortingOrder = 5;
                    scaleMinY = pillarSr.bounds.size.y > 0.1f ? pillarSr.bounds.min.y : scaleMinY;
                    EditorUtility.SetDirty(pillarSr.gameObject);
                }

                Transform pivotTf = scaleTf.Find("Scale_BeamPivot");
                if (pivotTf != null)
                {
                    Vector3 pvp = pivotTf.localPosition; pvp.z = 0f; pivotTf.localPosition = pvp;
                    SpriteRenderer beamSr = pivotTf.Find("Scale_Beam")?.GetComponent<SpriteRenderer>();
                    if (beamSr != null)
                    {
                        beamSr.transform.localPosition = Vector3.zero;
                        beamSr.sortingLayerName = propsLayer;
                        beamSr.sortingOrder = 6;
                        EditorUtility.SetDirty(beamSr.gameObject);
                    }
                }

                Transform scaleLabelTf = scaleTf.Find("Scale_Label");
                float labelLocalY = (scaleMinY - 0.40f) - scaleTf.position.y;
                if (scaleLabelTf != null)
                {
                    AlignCompactDarkLabel(scaleLabelTf, labelLocalY, new Vector2(3.85f, 0.54f), propsLayer, solidPlaqueSprite);
                    count++;
                }

                Transform resultLabelTf = scaleTf.Find("Scale_ResultLabel");
                if (resultLabelTf != null)
                {
                    SetTransformOrRectLocalPosition(resultLabelTf, new Vector3(0f, labelLocalY - 0.72f, 0f));
                    TMP_Text resTmp = resultLabelTf.GetComponent<TMP_Text>();
                    if (resTmp != null)
                    {
                        resTmp.color = ColorWarmCreamLabel;
                        MeshRenderer resMr = resTmp.GetComponent<MeshRenderer>();
                        if (resMr != null) { resMr.sortingLayerName = propsLayer; resMr.sortingOrder = 7; EditorUtility.SetDirty(resMr); }
                        EditorUtility.SetDirty(resTmp);
                    }
                    EditorUtility.SetDirty(resultLabelTf.gameObject);
                }

                EditorUtility.SetDirty(scaleTf.gameObject);
            }

            // 4. Interfone (Zona A — sprite=5, LED=6, z=0; etiqueta limpa abaixo da base!)
            Transform intercomTf = FindTransform(scene, "ZoneA_BoothBackground/ZoneA_Intercom");
            if (intercomTf != null)
            {
                Vector3 ip = intercomTf.position; ip.z = 0f; intercomTf.position = ip;
                SpriteRenderer bodySr = intercomTf.Find("Intercom_Body")?.GetComponent<SpriteRenderer>();
                float intercomMinY = intercomTf.position.y - 1.75f;
                if (bodySr != null)
                {
                    bodySr.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                    bodySr.sortingLayerName = propsLayer;
                    bodySr.sortingOrder = 5;
                    intercomMinY = bodySr.bounds.size.y > 0.1f ? bodySr.bounds.min.y : (intercomTf.position.y - 1.75f);
                    EditorUtility.SetDirty(bodySr.gameObject);
                }

                Transform ledTf = intercomTf.Find("Intercom_LED");
                if (ledTf != null)
                {
                    Vector3 lp = ledTf.localPosition; lp.z = 0f; ledTf.localPosition = lp;
                    SpriteRenderer ledSr = ledTf.GetComponent<SpriteRenderer>();
                    if (ledSr != null) { ledSr.sortingLayerName = propsLayer; ledSr.sortingOrder = 6; EditorUtility.SetDirty(ledSr); }
                    EditorUtility.SetDirty(ledTf.gameObject);
                }

                Transform intercomLabelTf = intercomTf.Find("Intercom_Label");
                if (intercomLabelTf != null)
                {
                    float labelLocalY = (intercomMinY - 0.44f) - intercomTf.position.y;
                    TMP_Text itmp = intercomLabelTf.GetComponent<TMP_Text>();
                    if (itmp != null)
                    {
                        itmp.rectTransform.sizeDelta = new Vector2(3.3f, 0.90f);
                        itmp.enableAutoSizing = true;
                        itmp.fontSizeMin = 2.0f;
                        itmp.fontSizeMax = 2.8f;
                    }
                    AlignCompactDarkLabel(intercomLabelTf, labelLocalY, new Vector2(2.75f, 0.72f), propsLayer, solidPlaqueSprite);
                    count++;
                }

                EditorUtility.SetDirty(intercomTf.gameObject);
            }

            // 5. Zona E Dispatch Slot (z=0, sortingOrder=5)
            SpriteRenderer slotTrimSr = FindSpriteRenderer(scene, "ZoneE_DispatchSlot/DispatchSlot_Trim");
            if (slotTrimSr != null)
            {
                Vector3 stp = slotTrimSr.transform.position; stp.z = 0f; slotTrimSr.transform.position = stp;
                slotTrimSr.sortingLayerName = propsLayer;
                slotTrimSr.sortingOrder = 5;
                EditorUtility.SetDirty(slotTrimSr.gameObject);
            }

            return count;
        }

        private static void AlignCompactDarkLabel(
            Transform labelTf,
            float localY,
            Vector2 fallbackPlaqueSize,
            string sortingLayer,
            Sprite solidPlaqueSprite)
        {
            SetTransformOrRectLocalPosition(labelTf, new Vector3(0f, localY, 0f));

            TMP_Text tmp = labelTf.GetComponent<TMP_Text>();
            if (tmp == null) return;

            tmp.color = ColorWarmCreamLabel;
            MeshRenderer mr = tmp.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sortingLayerName = sortingLayer;
                mr.sortingOrder = 7;
                EditorUtility.SetDirty(mr);
            }

            if (solidPlaqueSprite != null)
            {
                tmp.ForceMeshUpdate();
                Vector2 rendered = tmp.GetRenderedValues(false);
                Vector2 plaqueSize = rendered.x > 0.1f && rendered.y > 0.1f
                    ? new Vector2(
                        Mathf.Clamp(rendered.x + 0.34f, fallbackPlaqueSize.x * 0.75f, 4.4f),
                        Mathf.Clamp(rendered.y + 0.16f, fallbackPlaqueSize.y * 0.75f, 1.3f))
                    : fallbackPlaqueSize;

                Transform plaqueTf = FindOrCreateChild(labelTf, "Label_PlaqueBg");
                plaqueTf.localPosition = Vector3.zero;
                plaqueTf.localRotation = Quaternion.identity;

                Vector2 raw = solidPlaqueSprite.bounds.size;
                plaqueTf.localScale = new Vector3(
                    raw.x > 0.0001f ? plaqueSize.x / raw.x : plaqueSize.x,
                    raw.y > 0.0001f ? plaqueSize.y / raw.y : plaqueSize.y,
                    1f);

                SpriteRenderer plaqueSr = GetOrAddSpriteRenderer(plaqueTf.gameObject);
                plaqueSr.gameObject.SetActive(true);
                plaqueSr.enabled = true;
                plaqueSr.sprite = solidPlaqueSprite;
                plaqueSr.drawMode = SpriteDrawMode.Simple;
                plaqueSr.color = ColorDarkPlaqueBg;
                plaqueSr.sortingLayerName = sortingLayer;
                plaqueSr.sortingOrder = 6;
                EditorUtility.SetDirty(plaqueTf.gameObject);
            }

            EditorUtility.SetDirty(tmp);
            EditorUtility.SetDirty(labelTf.gameObject);
        }

        private static bool EnsureDeskJuiceController(Scene scene)
        {
            Act1ShiftManager shiftManager = FindInScene<Act1ShiftManager>(scene);
            Camera mainCam = Camera.main != null ? Camera.main : FindInScene<Camera>(scene);
            GameObject hostObj = shiftManager != null ? shiftManager.gameObject : (mainCam != null ? mainCam.gameObject : null);
            if (hostObj == null) return false;

            DeskJuiceController juice = FindInScene<DeskJuiceController>(scene);
            if (juice == null) juice = hostObj.AddComponent<DeskJuiceController>();

            SerializedObject so = new SerializedObject(juice);
            so.Update();
            SerializedProperty camProp = so.FindProperty("targetCamera");
            if (camProp != null) camProp.objectReferenceValue = mainCam;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(juice);
            return mainCam != null;
        }

        #endregion

        #region Relatório de Verificação

        private static string BuildVerificationReport(Scene scene, SpriteRenderer deskSr, SpriteRenderer boothWallSr, Bounds deskBounds)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== RELATÓRIO DE VERIFICAÇÃO ZONA A + BLOCO 7A ===");
            float winMinY = boothWallSr != null ? boothWallSr.bounds.min.y : 0f;
            float deskMaxY = deskBounds.max.y;
            sb.AppendLine($"- Alinhamento Janela x Mesa: windowMinY={winMinY:F3} vs deskMaxY={deskMaxY:F3} (delta={Mathf.Abs(winMinY - deskMaxY):F4})");
            AppendSrReport(sb, "ZoneA_OuterWall (-22)", FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_Wall"));
            AppendSrReport(sb, "bg_booth_wall (-20)", boothWallSr);
            AppendSrReport(sb, "Window_Glass (-14)", FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Window_GlassTint"));
            AppendSrReport(sb, "Window_Frame (-12)", FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/WindowFrame_Bottom"));
            AppendSrReport(sb, "bg_desk_surface (-10)", deskSr);
            AppendSrReport(sb, "Stamp_Repouso", FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_StampsRack/Stamp_Repouso/Stamp_Pad"));
            AppendSrReport(sb, "Stamp_Reencarnacao", FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_StampsRack/Stamp_Reencarnacao/Stamp_Pad"));
            AppendSrReport(sb, "Stamp_Expurgo", FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_StampsRack/Stamp_Expurgo/Stamp_Pad"));
            AppendSrReport(sb, "Lever_Base", FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_PneumaticLever/Lever_Housing"));
            AppendSrReport(sb, "Lever_Handle", FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_PneumaticLever/Lever_Handle/Handle_Knob"));
            AppendSrReport(sb, "Intercom_Body", FindSpriteRenderer(scene, "ZoneA_BoothBackground/ZoneA_Intercom/Intercom_Body"));

            Transform intercomLabel = FindTransform(scene, "ZoneA_BoothBackground/ZoneA_Intercom/Intercom_Label");
            if (intercomLabel != null)
            {
                MeshRenderer mr = intercomLabel.GetComponent<MeshRenderer>();
                sb.AppendLine($"- Intercom_Label | active={intercomLabel.gameObject.activeInHierarchy} | pos={intercomLabel.position} | sortingOrder={(mr != null ? mr.sortingOrder : 0)}");
            }

            return sb.ToString();
        }

        private static void AppendSrReport(StringBuilder sb, string tag, SpriteRenderer sr)
        {
            if (sr == null)
            {
                sb.AppendLine($"- {tag}: AUSENTE");
                return;
            }

            string spName = sr.sprite != null ? sr.sprite.name : "NULL";
            sb.AppendLine($"- {tag} | name={sr.gameObject.name} | sprite={spName} | active={sr.gameObject.activeInHierarchy} | enabled={sr.enabled} | pos={sr.transform.position} | sortingOrder={sr.sortingOrder}");
        }

        #endregion

        #region Helpers Gerais

        private static void ConfigureSolidPanel(
            Transform parent,
            string childName,
            Sprite solidSprite,
            Color color,
            string sortingLayer,
            int sortingOrder,
            Vector3 localPos,
            Vector2 worldSize)
        {
            Transform tf = FindOrCreateChild(parent, childName);
            tf.localPosition = new Vector3(localPos.x, localPos.y, 0f);
            tf.localRotation = Quaternion.identity;

            SpriteRenderer sr = GetOrAddSpriteRenderer(tf.gameObject);
            sr.gameObject.SetActive(true);
            sr.enabled = true;
            sr.sprite = solidSprite;
            sr.drawMode = SpriteDrawMode.Simple;
            sr.color = color;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;

            Vector2 raw = solidSprite.bounds.size;
            tf.localScale = new Vector3(
                raw.x > 0.0001f ? worldSize.x / raw.x : worldSize.x,
                raw.y > 0.0001f ? worldSize.y / raw.y : worldSize.y,
                1f);
            EditorUtility.SetDirty(tf.gameObject);
        }

        private static void SetTransformOrRectLocalPosition(Transform tf, Vector3 localPos)
        {
            tf.localRotation = Quaternion.identity;
            tf.localScale = Vector3.one;
            tf.localPosition = localPos;
            if (tf is RectTransform rt)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(localPos.x, localPos.y);
            }
        }

        private static Transform FindOrCreateChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return existing;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static SpriteRenderer GetOrAddSpriteRenderer(GameObject go)
        {
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) sr = go.AddComponent<SpriteRenderer>();
            return sr;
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

        private static string ResolveSortingLayerOrDefault(string layerName)
        {
            return SortingLayer.NameToID(layerName) != 0 ? layerName : "Default";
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
