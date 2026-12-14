using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using TribunalDasAlmas.Mechanics;
using TribunalDasAlmas.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace TribunalDasAlmas.Core.Editor
{
    /// <summary>
    /// Ferramenta Editor unificada do Bloco 6C (Menu 9):
    /// 1) Importa/recorta/faz auto-trim em prop_lever_base e prop_lever_handle e reestrutura
    ///    a Alavanca em 2 peças (Base estática + Manopla com descida vertical);
    /// 2) Desvincula etiquetas dos 3 carimbos para objetos estáticos na bancada e calibra
    ///    tamanho/ponto de contato da marca pela largura real da base de borracha;
    /// 3) Gera Font_SpecialElite_SDF e Font_PixelifySans_SDF (1024x1024 Dynamic SDFAA + PT-BR + fallback LiberationSans SDF)
    ///    e aplica em toda a cena Demo_Act1.unity, prefabs e Act1TypographyRuntime;
    /// 4) Salva assets, prefabs e cena com resumo detalhado no Console.
    /// </summary>
    public static class Act1PolishAndTypographyTool
    {
        private const string LogPrefix = "[Act1PolishAndTypographyTool]";
        private const string DemoScenePath = "Assets/_Project/Scenes/Demo_Act1.unity";
        private const string PropsFolder = "Assets/_Project/Art/Props";
        private const string CleanPropsFolder = "Assets/_Project/Art/Props/Clean";
        private const string FontsFolder = "Assets/_Project/Art/Fonts";
        private const string PrefabsFolder = "Assets/_Project/Prefabs";

        private const string SpecialEliteAssetPath = "Assets/_Project/Art/Fonts/Font_SpecialElite_SDF.asset";
        private const string PixelifySansAssetPath = "Assets/_Project/Art/Fonts/Font_PixelifySans_SDF.asset";
        private const string PixelifySansBoldAssetPath = "Assets/_Project/Art/Fonts/Font_PixelifySans_Bold_SDF.asset";

        private const string PtBrCharset =
            " !\"#$%&'()*+,-./0123456789:;<=>?@" +
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`" +
            "abcdefghijklmnopqrstuvwxyz{|}~" +
            "áàâãéêíóôõúüçÁÀÂÃÉÊÍÓÔÕÚÜÇ°ºª—–“”‘’•…§€£";

        [MenuItem("Tools/Demo Ato 1/9. Aplicar Bloco 6C (Tipografia + Fix Alavanca e Carimbos)")]
        public static void ApplyBloco6C()
        {
            try
            {
                EnsureFolderHierarchyExists(PropsFolder);
                EnsureFolderHierarchyExists(CleanPropsFolder);
                EnsureFolderHierarchyExists(FontsFolder);

                // Etapa 1: Processa prop_lever_base + prop_lever_handle (BFS + Auto-Trim)
                Sprite leverBaseSprite = LoadProcessAndTrimProp("prop_lever_base", pixelsPerUnit: 332f);
                Sprite leverHandleSprite = LoadProcessAndTrimProp("prop_lever_handle", pixelsPerUnit: 480f);

                // Etapa 3 (parte A): Gera/atualiza Font_SpecialElite_SDF e Font_PixelifySans_SDF com PT-BR + LiberationSans fallback
                TMP_FontAsset specialEliteFont = EnsureFontAsset("SpecialElite-Regular", SpecialEliteAssetPath, out int seGlyphCount);
                TMP_FontAsset pixelifySansFont = EnsureFontAsset("PixelifySans-Regular", PixelifySansAssetPath, out int pxGlyphCount);
                TMP_FontAsset pixelifyBoldFont = FindSourceFontFile("PixelifySans-Bold") != null
                    ? EnsureFontAsset("PixelifySans-Bold", PixelifySansBoldAssetPath, out _)
                    : null;

                if (pixelifySansFont != null && pixelifyBoldFont != null)
                {
                    AssignBoldWeightFont(pixelifySansFont, pixelifyBoldFont);
                }

                if (!File.Exists(Path.GetFullPath(DemoScenePath)))
                {
                    Debug.LogWarning($"{LogPrefix} Fontes/sprites preparados, mas '{DemoScenePath}' não foi encontrada.");
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh();
                    return;
                }

                Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);

                bool leverFixed = ApplyTwoPieceLeverToScene(scene, leverBaseSprite, leverHandleSprite);
                int stampsDetached = DetachAndCalibrateStampsInScene(scene, specialEliteFont, pixelifySansFont);
                int sceneTextsUpdated = ApplyTypographyToScene(scene, specialEliteFont, pixelifySansFont);
                int prefabTextsUpdated = ApplyTypographyToPrefabs(specialEliteFont, pixelifySansFont);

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
                    $"{LogPrefix} Bloco 6C aplicado com sucesso!\n" +
                    $"1) Alavanca em 2 peças: {(leverFixed ? "OK (Base estática + Manopla móvel vertical)" : "Pendente (verifique sprites/hierarquia)")}\n" +
                    $"2) Carimbos: {stampsDetached}/3 etiquetas desvinculadas na bancada + marca calibrada pela base de borracha.\n" +
                    $"3) Tipografia PT-BR: SpecialElite ({seGlyphCount} chars) + PixelifySans ({pxGlyphCount} chars) aplicados em {sceneTextsUpdated} TMPs da cena e {prefabTextsUpdated} TMPs de prefabs.\n" +
                    $"4) Cena '{DemoScenePath}', fontes e prefabs salvos.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} Erro ao aplicar Bloco 6C: {ex}");
            }
        }

        /// <summary>
        /// Chamado automaticamente pelo Act1SetupTools quando os assets do Bloco 6C já existem.
        /// </summary>
        public static bool TryApplyExistingBloco6CAssetsToOpenScene(Scene scene)
        {
            if (!scene.IsValid())
            {
                return false;
            }

            Sprite leverBaseSprite = LoadExistingTrimmedOrRaw("prop_lever_base");
            Sprite leverHandleSprite = LoadExistingTrimmedOrRaw("prop_lever_handle");
            TMP_FontAsset specialEliteFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SpecialEliteAssetPath);
            TMP_FontAsset pixelifySansFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PixelifySansAssetPath);

            bool didWork = false;
            if (leverBaseSprite != null && leverHandleSprite != null)
            {
                didWork |= ApplyTwoPieceLeverToScene(scene, leverBaseSprite, leverHandleSprite);
            }

            didWork |= DetachAndCalibrateStampsInScene(scene, specialEliteFont, pixelifySansFont) > 0;

            if (specialEliteFont != null || pixelifySansFont != null)
            {
                didWork |= ApplyTypographyToScene(scene, specialEliteFont, pixelifySansFont) > 0;
            }

            return didWork;
        }

        #region 1. Alavanca em 2 Peças (BFS + Auto-Trim + Hierarquia)

        private static Sprite LoadExistingTrimmedOrRaw(string stem)
        {
            Sprite trimmed = AssetDatabase.LoadAssetAtPath<Sprite>($"{CleanPropsFolder}/{stem}_trimmed.png");
            if (trimmed != null) return trimmed;

            string rawPath = FindImageAssetByStem(PropsFolder, stem);
            return !string.IsNullOrEmpty(rawPath) ? AssetDatabase.LoadAssetAtPath<Sprite>(rawPath) : null;
        }

        private static Sprite LoadProcessAndTrimProp(string stem, float pixelsPerUnit)
        {
            string sourcePath = FindImageAssetByStem(PropsFolder, stem);
            if (string.IsNullOrEmpty(sourcePath))
            {
                Debug.LogWarning($"{LogPrefix} Arte '{stem}' não encontrada em '{PropsFolder}'.");
                return null;
            }

            byte[] rawBytes = File.ReadAllBytes(Path.GetFullPath(sourcePath));
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(rawBytes))
            {
                UnityEngine.Object.DestroyImmediate(tex);
                ConfigureSpriteImporter(sourcePath, pixelsPerUnit);
                return AssetDatabase.LoadAssetAtPath<Sprite>(sourcePath);
            }

            int w = tex.width;
            int h = tex.height;
            Color32[] pixels = tex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(tex);

            if (HasAllFourOpaqueWhiteCorners(pixels, w, h))
            {
                RemoveExternalWhiteBackgroundViaBfs(pixels, w, h);
            }

            // Auto-crop / trim das margens transparentes vazias (com 1px de respiro)
            Color32[] croppedPixels = TrimTransparentMargins(pixels, w, h, padding: 1, out int cropW, out int cropH);

            string cleanAssetPath = $"{CleanPropsFolder}/{stem}_trimmed.png";
            Texture2D outTex = new Texture2D(cropW, cropH, TextureFormat.RGBA32, false);
            outTex.SetPixels32(croppedPixels);
            outTex.Apply();
            byte[] pngBytes = outTex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(outTex);

            File.WriteAllBytes(Path.GetFullPath(cleanAssetPath), pngBytes);
            AssetDatabase.ImportAsset(cleanAssetPath, ImportAssetOptions.ForceSynchronousImport);
            ConfigureSpriteImporter(cleanAssetPath, pixelsPerUnit);

            Debug.Log($"{LogPrefix} '{stem}' processado (BFS + Auto-Trim): {w}x{h} -> {cropW}x{cropH} em '{cleanAssetPath}'.");
            return AssetDatabase.LoadAssetAtPath<Sprite>(cleanAssetPath);
        }

        private static Color32[] TrimTransparentMargins(Color32[] pixels, int w, int h, int padding, out int outW, out int outH)
        {
            int minX = w;
            int maxX = -1;
            int minY = h;
            int maxY = -1;

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (pixels[row + x].a > 15)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX < minX || maxY < minY)
            {
                outW = w;
                outH = h;
                return pixels;
            }

            minX = Mathf.Max(0, minX - padding);
            minY = Mathf.Max(0, minY - padding);
            maxX = Mathf.Min(w - 1, maxX + padding);
            maxY = Mathf.Min(h - 1, maxY + padding);

            outW = (maxX - minX) + 1;
            outH = (maxY - minY) + 1;

            Color32[] cropped = new Color32[outW * outH];
            for (int y = 0; y < outH; y++)
            {
                int srcRow = (minY + y) * w;
                int dstRow = y * outW;
                for (int x = 0; x < outW; x++)
                {
                    cropped[dstRow + x] = pixels[srcRow + (minX + x)];
                }
            }

            return cropped;
        }

        private static bool ApplyTwoPieceLeverToScene(Scene scene, Sprite leverBaseSprite, Sprite leverHandleSprite)
        {
            const string leverRootPath = "ZoneD_ToolsAndControls/Tool_PneumaticLever";
            Transform leverRoot = FindTransform(scene, leverRootPath);
            if (leverRoot == null)
            {
                Debug.LogWarning($"{LogPrefix} '{leverRootPath}' não encontrado na cena.");
                return false;
            }

            if (leverBaseSprite == null || leverHandleSprite == null)
            {
                return false;
            }

            // 1. Base estática (Lever_Housing)
            Transform baseTf = FindTransform(scene, $"{leverRootPath}/Lever_Housing");
            if (baseTf == null)
            {
                GameObject baseObj = new GameObject("Lever_Housing");
                baseObj.transform.SetParent(leverRoot, false);
                baseTf = baseObj.transform;
            }

            baseTf.localPosition = Vector3.zero;
            baseTf.localRotation = Quaternion.identity;
            SpriteRenderer baseSr = GetOrAddSpriteRenderer(baseTf.gameObject);
            baseSr.sortingLayerName = ResolveSortingLayerOrDefault("20_DeskProps_Fixed");
            ApplyFittedSprite(baseSr, leverBaseSprite, new Vector2(4.0f, 3.25f), sortingOrder: 2);

            // Desativa eventual sprite antigo da fenda se existir
            SpriteRenderer slotSr = FindSpriteRenderer(scene, $"{leverRootPath}/Lever_Slot");
            if (slotSr != null)
            {
                slotSr.enabled = false;
                EditorUtility.SetDirty(slotSr);
            }

            // 2. Manopla móvel (Lever_Handle) centralizada na fenda e acima da base
            Transform handleTf = FindTransform(scene, $"{leverRootPath}/Lever_Handle");
            if (handleTf == null)
            {
                GameObject hObj = new GameObject("Lever_Handle");
                hObj.transform.SetParent(leverRoot, false);
                handleTf = hObj.transform;
            }

            const float topY = 0.85f;
            const float bottomY = -0.65f;
            handleTf.localPosition = new Vector3(0f, topY, -0.02f);
            handleTf.localRotation = Quaternion.identity;
            handleTf.localScale = Vector3.one;
            EditorUtility.SetDirty(handleTf);

            Transform knobTf = FindTransform(scene, $"{leverRootPath}/Lever_Handle/Handle_Knob");
            if (knobTf == null)
            {
                GameObject kObj = new GameObject("Handle_Knob");
                kObj.transform.SetParent(handleTf, false);
                knobTf = kObj.transform;
            }

            knobTf.localPosition = Vector3.zero;
            knobTf.localRotation = Quaternion.identity;
            SpriteRenderer knobSr = GetOrAddSpriteRenderer(knobTf.gameObject);
            knobSr.sortingLayerName = ResolveSortingLayerOrDefault("20_DeskProps_Fixed");
            // ~90% da largura visual da base (base = 4.0 -> manopla = 3.60)
            ApplyFittedSprite(knobSr, leverHandleSprite, new Vector2(3.60f, 1.75f), sortingOrder: 4);

            // 3. Collider responsivo cobrindo base e curso da manopla + rótulo abaixo da base
            BoxCollider2D col = leverRoot.GetComponent<BoxCollider2D>();
            if (col != null)
            {
                col.size = new Vector2(4.2f, 4.1f);
                col.offset = new Vector2(0f, 0.1f);
                EditorUtility.SetDirty(col);
            }

            Transform labelTf = FindTransform(scene, $"{leverRootPath}/Lever_Label");
            if (labelTf != null)
            {
                labelTf.localPosition = new Vector3(0f, -2.25f, -0.02f);
                EditorUtility.SetDirty(labelTf);
            }

            // 4. Configura PneumaticLeverController em modo 2 peças verticais
            PneumaticLeverController leverCtrl = leverRoot.GetComponent<PneumaticLeverController>();
            if (leverCtrl != null)
            {
                SerializedObject so = new SerializedObject(leverCtrl);
                so.Update();
                AssignObj(so, "leverBaseTransform", baseTf);
                AssignObj(so, "leverHandleTransform", handleTf);

                SerializedProperty unifiedProp = so.FindProperty("useUnifiedLeverSprite");
                if (unifiedProp != null) unifiedProp.boolValue = false;

                SerializedProperty topProp = so.FindProperty("topLocalY");
                if (topProp != null) topProp.floatValue = topY;

                SerializedProperty bottomProp = so.FindProperty("bottomLocalY");
                if (bottomProp != null) bottomProp.floatValue = bottomY;

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(leverCtrl);
            }

            return true;
        }

        #endregion

        #region 2. Carimbos: Etiquetas Fixas na Bancada + Calibração da Base de Borracha

        private static int DetachAndCalibrateStampsInScene(
            Scene scene,
            TMP_FontAsset specialEliteFont,
            TMP_FontAsset pixelifySansFont)
        {
            const string rackPath = "ZoneD_ToolsAndControls/Tool_StampsRack";
            Transform rackTf = FindTransform(scene, rackPath);
            if (rackTf == null)
            {
                return 0;
            }

            StampController stampController = rackTf.GetComponent<StampController>();
            Transform staticLabelsRoot = rackTf.Find("Stamps_StaticLabels");
            if (staticLabelsRoot == null)
            {
                GameObject staticObj = new GameObject("Stamps_StaticLabels");
                staticObj.transform.SetParent(rackTf, false);
                staticLabelsRoot = staticObj.transform;
            }
            staticLabelsRoot.localPosition = Vector3.zero;
            staticLabelsRoot.localRotation = Quaternion.identity;
            staticLabelsRoot.localScale = Vector3.one;
            EditorUtility.SetDirty(staticLabelsRoot);

            string propsLayer = ResolveSortingLayerOrDefault("20_DeskProps_Fixed");

            (string slotName, string staticLabelName)[] stampEntries =
            {
                ("Stamp_Repouso", "StampLabel_Repouso"),
                ("Stamp_Reencarnacao", "StampLabel_Reencarnacao"),
                ("Stamp_Expurgo", "StampLabel_Expurgo")
            };

            int detachedCount = 0;
            Vector2 measuredMarkSize = new Vector2(1.45f, 0.50f);
            Vector2 measuredBaseOffset = new Vector2(0f, -0.74f);
            bool hasMeasuredSample = false;

            for (int i = 0; i < stampEntries.Length; i++)
            {
                Transform slotTf = rackTf.Find(stampEntries[i].slotName);
                if (slotTf == null)
                {
                    continue;
                }

                // Move etiqueta para Stamps_StaticLabels para nunca seguir o cursor ao arrastar o carimbo
                Transform labelTf = slotTf.Find("Stamp_Label");
                if (labelTf != null)
                {
                    Transform duplicateStatic = staticLabelsRoot.Find(stampEntries[i].staticLabelName);
                    if (duplicateStatic != null && duplicateStatic != labelTf)
                    {
                        UnityEngine.Object.DestroyImmediate(duplicateStatic.gameObject);
                    }

                    labelTf.name = stampEntries[i].staticLabelName;
                    labelTf.SetParent(staticLabelsRoot, false);
                }
                else
                {
                    labelTf = staticLabelsRoot.Find(stampEntries[i].staticLabelName);
                }

                if (labelTf != null)
                {
                    float targetY = slotTf.localPosition.y - 0.92f;
                    labelTf.localRotation = Quaternion.identity;
                    labelTf.localScale = Vector3.one;
                    labelTf.localPosition = new Vector3(0f, targetY, -0.02f);
                    if (labelTf is RectTransform labelRt)
                    {
                        labelRt.anchorMin = new Vector2(0.5f, 0.5f);
                        labelRt.anchorMax = new Vector2(0.5f, 0.5f);
                        labelRt.anchoredPosition = new Vector2(0f, targetY);
                    }

                    TMP_Text labelTmp = labelTf.GetComponent<TMP_Text>();
                    if (labelTmp != null)
                    {
                        if (pixelifySansFont != null) labelTmp.font = pixelifySansFont;
                        MeshRenderer mr = labelTmp.GetComponent<MeshRenderer>();
                        if (mr != null)
                        {
                            mr.sortingLayerName = propsLayer;
                            mr.sortingOrder = 5;
                        }
                        EditorUtility.SetDirty(labelTmp);
                    }

                    EditorUtility.SetDirty(labelTf);
                    detachedCount++;
                }

                // Mede a largura e o topo/fundo reais da base de borracha do sprite do carimbo
                SpriteRenderer padSr = slotTf.Find("Stamp_Pad")?.GetComponent<SpriteRenderer>();
                if (padSr != null && padSr.sprite != null)
                {
                    MeasureStampRubberGeometry(slotTf, padSr, out Vector2 visualSize, out Vector2 visualOffset, out float rubberWidth, out float rubberBottomY);

                    BoxCollider2D col = slotTf.GetComponent<BoxCollider2D>();
                    if (col != null)
                    {
                        col.size = new Vector2(Mathf.Max(1.35f, visualSize.x + 0.15f), Mathf.Max(1.45f, visualSize.y + 0.10f));
                        col.offset = visualOffset;
                        EditorUtility.SetDirty(col);
                    }

                    if (!hasMeasuredSample)
                    {
                        float clampedWidth = Mathf.Clamp(rubberWidth, 1.15f, 1.68f);
                        float clampedHeight = Mathf.Clamp(clampedWidth * 0.34f, 0.42f, 0.56f);
                        measuredMarkSize = new Vector2(clampedWidth, clampedHeight);
                        measuredBaseOffset = new Vector2(0f, rubberBottomY);
                        hasMeasuredSample = true;
                    }
                }
            }

            if (stampController != null)
            {
                SerializedObject so = new SerializedObject(stampController);
                so.Update();
                SerializedProperty sizeProp = so.FindProperty("calibratedStampMarkSize");
                if (sizeProp != null) sizeProp.vector2Value = measuredMarkSize;

                SerializedProperty offsetProp = so.FindProperty("stampBaseOffsetFromCenter");
                if (offsetProp != null) offsetProp.vector2Value = measuredBaseOffset;

                SerializedProperty useContactProp = so.FindProperty("useRubberBaseContactPoint");
                if (useContactProp != null) useContactProp.boolValue = true;

                if (specialEliteFont != null)
                {
                    AssignObj(so, "customFontAsset", specialEliteFont);
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(stampController);
            }

            return detachedCount;
        }

        private static void MeasureStampRubberGeometry(
            Transform slotRoot,
            SpriteRenderer padSr,
            out Vector2 visibleWorldSize,
            out Vector2 visibleLocalOffset,
            out float rubberBaseWorldWidth,
            out float rubberBottomLocalY)
        {
            Sprite sprite = padSr.sprite;
            Vector2 boundsSize = sprite.bounds.size;
            Vector3 worldScale = padSr.transform.localScale;
            visibleWorldSize = new Vector2(boundsSize.x * worldScale.x, boundsSize.y * worldScale.y);
            visibleLocalOffset = new Vector2(padSr.transform.localPosition.x, padSr.transform.localPosition.y);
            rubberBaseWorldWidth = Mathf.Clamp(visibleWorldSize.x * 0.72f, 1.20f, 1.65f);
            rubberBottomLocalY = padSr.transform.localPosition.y - (visibleWorldSize.y * 0.38f);

            string texPath = AssetDatabase.GetAssetPath(sprite.texture);
            if (string.IsNullOrEmpty(texPath) || !File.Exists(Path.GetFullPath(texPath)))
            {
                return;
            }

            byte[] raw = File.ReadAllBytes(Path.GetFullPath(texPath));
            Texture2D readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!readable.LoadImage(raw))
            {
                UnityEngine.Object.DestroyImmediate(readable);
                return;
            }

            int w = readable.width;
            int h = readable.height;
            Color32[] px = readable.GetPixels32();
            UnityEngine.Object.DestroyImmediate(readable);

            int minX = w, maxX = -1, minY = h, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (px[row + x].a > 20)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX <= minX || maxY <= minY)
            {
                return;
            }

            int visibleH = maxY - minY;
            int rubberBandMaxY = minY + Mathf.Max(4, Mathf.RoundToInt(visibleH * 0.25f));
            int rubMinX = w, rubMaxX = -1;

            for (int y = minY; y <= rubberBandMaxY && y < h; y++)
            {
                int row = y * w;
                for (int x = minX; x <= maxX; x++)
                {
                    if (px[row + x].a > 40)
                    {
                        if (x < rubMinX) rubMinX = x;
                        if (x > rubMaxX) rubMaxX = x;
                    }
                }
            }

            float ppu = sprite.pixelsPerUnit > 0.01f ? sprite.pixelsPerUnit : 100f;
            float unitPerPxX = worldScale.x / ppu;
            float unitPerPxY = worldScale.y / ppu;

            visibleWorldSize = new Vector2((maxX - minX + 1) * unitPerPxX, (maxY - minY + 1) * unitPerPxY);
            float centerPxX = ((minX + maxX) * 0.5f) - (w * 0.5f);
            float centerPxY = ((minY + maxY) * 0.5f) - (h * 0.5f);
            visibleLocalOffset = new Vector2(
                padSr.transform.localPosition.x + centerPxX * unitPerPxX,
                padSr.transform.localPosition.y + centerPxY * unitPerPxY);

            if (rubMaxX > rubMinX)
            {
                rubberBaseWorldWidth = (rubMaxX - rubMinX + 1) * unitPerPxX;
            }

            float bottomOffsetFromCenterPx = minY - (h * 0.5f);
            rubberBottomLocalY = padSr.transform.localPosition.y + (bottomOffsetFromCenterPx * unitPerPxY) + 0.08f;
        }

        #endregion

        #region 3. Tipografia PT-BR (Special Elite + Pixelify Sans)

        private static TMP_FontAsset EnsureFontAsset(string sourceStem, string outputAssetPath, out int addedCount)
        {
            addedCount = 0;
            Font sourceFont = FindSourceFontFile(sourceStem);
            if (sourceFont == null)
            {
                Debug.LogWarning($"{LogPrefix} Fonte fonte '{sourceStem}' não encontrada em '{FontsFolder}' nem em 'Assets/_Project/'.");
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outputAssetPath);
            }

            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(outputAssetPath);
            if (fontAsset == null)
            {
                fontAsset = TMP_FontAsset.CreateFontAsset(
                    sourceFont,
                    samplingPointSize: 90,
                    atlasPadding: 9,
                    renderMode: GlyphRenderMode.SDFAA,
                    atlasWidth: 1024,
                    atlasHeight: 1024,
                    atlasPopulationMode: AtlasPopulationMode.Dynamic,
                    enableMultiAtlasSupport: true);

                if (fontAsset == null)
                {
                    Debug.LogError($"{LogPrefix} Falha ao criar TMP_FontAsset para '{sourceStem}'.");
                    return null;
                }

                fontAsset.name = Path.GetFileNameWithoutExtension(outputAssetPath);
                AssetDatabase.CreateAsset(fontAsset, outputAssetPath);

                if (fontAsset.atlasTexture != null)
                {
                    fontAsset.atlasTexture.name = $"{fontAsset.name} Atlas";
                    AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, outputAssetPath);
                }

                if (fontAsset.material != null)
                {
                    fontAsset.material.name = $"{fontAsset.name} Material";
                    AssetDatabase.AddObjectToAsset(fontAsset.material, outputAssetPath);
                }
            }
            else
            {
                fontAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                if (fontAsset.sourceFontFile == null)
                {
                    SerializedObject fontSo = new SerializedObject(fontAsset);
                    SerializedProperty srcProp = fontSo.FindProperty("m_SourceFontFile");
                    if (srcProp != null)
                    {
                        srcProp.objectReferenceValue = sourceFont;
                        fontSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            // Pré-popula ASCII + acentuação e símbolos PT-BR
            if (fontAsset.TryAddCharacters(PtBrCharset, out string missingChars))
            {
                addedCount = PtBrCharset.Length;
            }
            else
            {
                int missingLen = string.IsNullOrEmpty(missingChars) ? 0 : missingChars.Length;
                addedCount = Mathf.Max(0, PtBrCharset.Length - missingLen);
            }

            // Fallback LiberationSans SDF
            TMP_FontAsset liberationFallback = FindLiberationSansFallback();
            if (liberationFallback != null && liberationFallback != fontAsset)
            {
                if (fontAsset.fallbackFontAssetTable == null)
                {
                    fontAsset.fallbackFontAssetTable = new List<TMP_FontAsset>();
                }

                if (!fontAsset.fallbackFontAssetTable.Contains(liberationFallback))
                {
                    fontAsset.fallbackFontAssetTable.Add(liberationFallback);
                }
            }

            if (fontAsset.atlasTexture != null) EditorUtility.SetDirty(fontAsset.atlasTexture);
            if (fontAsset.material != null) EditorUtility.SetDirty(fontAsset.material);
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static void AssignBoldWeightFont(TMP_FontAsset regularFont, TMP_FontAsset boldFont)
        {
            if (regularFont == null || boldFont == null || regularFont.fontWeightTable == null)
            {
                return;
            }

            if (regularFont.fontWeightTable.Length > 7)
            {
                regularFont.fontWeightTable[7].regularTypeface = boldFont;
                EditorUtility.SetDirty(regularFont);
            }
        }

        private static Font FindSourceFontFile(string stem)
        {
            string directTtf = $"{FontsFolder}/{stem}.ttf";
            Font font = AssetDatabase.LoadAssetAtPath<Font>(directTtf);
            if (font != null) return font;

            string directOtf = $"{FontsFolder}/{stem}.otf";
            font = AssetDatabase.LoadAssetAtPath<Font>(directOtf);
            if (font != null) return font;

            string[] guids = AssetDatabase.FindAssets($"{stem} t:Font", new[] { "Assets/_Project" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.Equals(Path.GetFileNameWithoutExtension(path), stem, StringComparison.OrdinalIgnoreCase))
                {
                    return AssetDatabase.LoadAssetAtPath<Font>(path);
                }
            }

            return null;
        }

        private static TMP_FontAsset FindLiberationSansFallback()
        {
            const string defaultPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
            TMP_FontAsset direct = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(defaultPath);
            if (direct != null) return direct;

            string[] guids = AssetDatabase.FindAssets("LiberationSans SDF t:TMP_FontAsset");
            for (int i = 0; i < guids.Length; i++)
            {
                TMP_FontAsset candidate = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (candidate != null) return candidate;
            }

            return null;
        }

        private static int ApplyTypographyToScene(Scene scene, TMP_FontAsset specialEliteFont, TMP_FontAsset pixelifySansFont)
        {
            Act1ShiftManager shiftManager = FindInScene<Act1ShiftManager>(scene);
            if (shiftManager != null)
            {
                if (specialEliteFont != null)
                {
                    SerializedObject gmSo = new SerializedObject(shiftManager);
                    gmSo.Update();
                    AssignObj(gmSo, "customFontAsset", specialEliteFont);
                    gmSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(shiftManager);
                }

                Act1TypographyRuntime runtimeComp = shiftManager.GetComponent<Act1TypographyRuntime>();
                if (runtimeComp == null)
                {
                    runtimeComp = shiftManager.gameObject.AddComponent<Act1TypographyRuntime>();
                }

                SerializedObject rtSo = new SerializedObject(runtimeComp);
                rtSo.Update();
                AssignObj(rtSo, "specialEliteFont", specialEliteFont);
                AssignObj(rtSo, "pixelifySansFont", pixelifySansFont);
                rtSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(runtimeComp);
            }

            int updated = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                TMP_Text[] texts = roots[i].GetComponentsInChildren<TMP_Text>(true);
                for (int t = 0; t < texts.Length; t++)
                {
                    Act1TypographyRuntime.ApplyFontToText(texts[t], specialEliteFont, pixelifySansFont);
                    EditorUtility.SetDirty(texts[t]);
                    updated++;
                }
            }

            return updated;
        }

        private static int ApplyTypographyToPrefabs(TMP_FontAsset specialEliteFont, TMP_FontAsset pixelifySansFont)
        {
            if (!AssetDatabase.IsValidFolder(PrefabsFolder))
            {
                return 0;
            }

            int updated = 0;
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsFolder });
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
                if (root == null)
                {
                    continue;
                }

                try
                {
                    TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
                    if (texts.Length > 0)
                    {
                        for (int t = 0; t < texts.Length; t++)
                        {
                            Act1TypographyRuntime.ApplyFontToText(texts[t], specialEliteFont, pixelifySansFont);
                            updated++;
                        }
                        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return updated;
        }

        #endregion

        #region Helpers Gerais e Processamento de Imagem

        private static bool HasAllFourOpaqueWhiteCorners(Color32[] pixels, int w, int h)
        {
            if (pixels == null || w < 2 || h < 2) return false;

            int[] corners = { 0, w - 1, (h - 1) * w, (h - 1) * w + (w - 1) };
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
            if (visited[idx]) return;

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

        private static void ConfigureSpriteImporter(string assetPath, float pixelsPerUnit)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            bool needsReimport =
                importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                !Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit) ||
                importer.filterMode != FilterMode.Point ||
                importer.wrapMode != TextureWrapMode.Clamp ||
                importer.mipmapEnabled ||
                !importer.alphaIsTransparency ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                settings.spriteMeshType != SpriteMeshType.FullRect;

            if (!needsReimport) return;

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
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
        }

        private static SpriteRenderer GetOrAddSpriteRenderer(GameObject go)
        {
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = go.AddComponent<SpriteRenderer>();
            }
            return sr;
        }

        private static void ApplyFittedSprite(SpriteRenderer sr, Sprite sprite, Vector2 targetWorldSize, int sortingOrder)
        {
            if (sr == null || sprite == null) return;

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
        }

        private static void AssignObj(SerializedObject so, string propName, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                Debug.LogWarning($"{LogPrefix} Propriedade '{propName}' não encontrada em '{so.targetObject.GetType().Name}'.");
                return;
            }

            prop.objectReferenceValue = value;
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
