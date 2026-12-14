using System.IO;
using TMPro;
using TribunalDasAlmas.Mechanics;
using TribunalDasAlmas.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TribunalDasAlmas.Core.Editor
{
    /// <summary>
    /// Ferramenta Editor do Bloco 7C (Menu 12):
    /// Cria e conecta em Demo_Act1.unity os 6 módulos finais da Mostra
    /// (UI_LoreInterlude, AlignmentGameplayController, DeskKeepsakesController,
    /// ShiftMicroEventController, FirstCaseGuideController e ShowcaseDebugOverlay),
    /// gera os 3 sprites pixel art das Lembranças e grava a inscrição "G.L. — NÃO CONFIE NO LIVRO" na mesa,
    /// preservando 100% o layout visual do Bloco 7A e toda a economia do Bloco 7B.
    /// </summary>
    public static class Act1NarrativeAndShowcaseTool
    {
        private const string LogPrefix = "[Act1NarrativeAndShowcaseTool]";
        private const string DemoScenePath = "Assets/_Project/Scenes/Demo_Act1.unity";
        private const string PropsFolder = "Assets/_Project/Art/Props";
        private const string SpecialEliteFontPath = "Assets/_Project/Art/Fonts/Font_SpecialElite_SDF.asset";
        private const string PixelifySansFontPath = "Assets/_Project/Art/Fonts/Font_PixelifySans_SDF.asset";

        private const string ZulmiraSpritePath = PropsFolder + "/keepsake_zulmira_button.png";
        private const string ValdirSpritePath = PropsFolder + "/keepsake_valdir_hand.png";
        private const string ClaraSpritePath = PropsFolder + "/keepsake_clara_keychain.png";

        [MenuItem("Tools/Demo Ato 1/12. Aplicar Bloco 7C (Lore, Lucidez Ativa, Eventos e Modo Mostra)")]
        public static void ApplyBloco7C()
        {
            if (!File.Exists(Path.GetFullPath(DemoScenePath)))
            {
                Debug.LogError($"{LogPrefix} Cena '{DemoScenePath}' não encontrada. Abortando sem chamar NewScene.");
                return;
            }

            EnsureFolderHierarchy(PropsFolder);

            Sprite zulmiraSprite = EnsureKeepsakePixelArtSprite(ZulmiraSpritePath, KeepsakeId.ZulmiraButton);
            Sprite valdirSprite = EnsureKeepsakePixelArtSprite(ValdirSpritePath, KeepsakeId.ValdirHand);
            Sprite claraSprite = EnsureKeepsakePixelArtSprite(ClaraSpritePath, KeepsakeId.ClaraKeychain);

            Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
            TMP_FontAsset specialEliteFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SpecialEliteFontPath);
            TMP_FontAsset pixelifySansFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PixelifySansFontPath);

            Act1ShiftManager shiftManager = UnityEngine.Object.FindFirstObjectByType<Act1ShiftManager>();
            if (shiftManager == null)
            {
                Debug.LogError($"{LogPrefix} Act1ShiftManager não encontrado em '{DemoScenePath}'.");
                return;
            }

            Camera mainCamera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
            Light2D globalLight = UnityEngine.Object.FindFirstObjectByType<Light2D>();
            DialogueSubtitleUI subtitleUI = UnityEngine.Object.FindFirstObjectByType<DialogueSubtitleUI>();
            StampController stampController = UnityEngine.Object.FindFirstObjectByType<StampController>();
            PneumaticLeverController leverController = UnityEngine.Object.FindFirstObjectByType<PneumaticLeverController>();

            // 1. UI_LoreInterlude (Act1NarrativeBeatsController)
            Act1NarrativeBeatsController narrativeBeats = FindOrCreateComponent<Act1NarrativeBeatsController>(scene, "UI_LoreInterlude", null);
            SerializedObject nbSo = new SerializedObject(narrativeBeats);
            nbSo.Update();
            AssignObject(nbSo, "documentFontAsset", specialEliteFont);
            AssignObject(nbSo, "uiFontAsset", pixelifySansFont);
            nbSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(narrativeBeats);

            // 2. Act1_AlignmentSystem (AlignmentGameplayController)
            AlignmentGameplayController alignmentController = FindOrCreateComponent<AlignmentGameplayController>(scene, "Act1_AlignmentSystem", null);
            SerializedObject alSo = new SerializedObject(alignmentController);
            alSo.Update();
            AssignObject(alSo, "uiFontAsset", pixelifySansFont);
            AssignObject(alSo, "globalLight2D", globalLight);
            alSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(alignmentController);

            // 3. ZoneC_DeskSurface/Desk_KeepsakesRow (DeskKeepsakesController) + Inscrição entalhada na mesa
            Transform deskSurfaceGroup = FindRootTransform(scene, "ZoneC_DeskSurface");
            Transform deskFeltTf = deskSurfaceGroup != null ? deskSurfaceGroup.Find("Desk_FeltSurface") : null;
            SpriteRenderer deskSr = deskFeltTf != null ? deskFeltTf.GetComponent<SpriteRenderer>() : null;

            DeskKeepsakesController keepsakesController = FindOrCreateComponent<DeskKeepsakesController>(scene, "Desk_KeepsakesRow", deskSurfaceGroup);
            if (deskSr != null)
            {
                Bounds db = deskSr.bounds;
                keepsakesController.transform.position = new Vector3(
                    Mathf.Lerp(db.min.x, db.max.x, 0.125f),
                    Mathf.Lerp(db.min.y, db.max.y, 0.875f),
                    0f);
            }
            else
            {
                keepsakesController.transform.position = new Vector3(-6.4f, 0.55f, 0f);
            }

            SerializedObject ksSo = new SerializedObject(keepsakesController);
            ksSo.Update();
            AssignObject(ksSo, "zulmiraButtonSprite", zulmiraSprite);
            AssignObject(ksSo, "valdirHandSprite", valdirSprite);
            AssignObject(ksSo, "claraKeychainSprite", claraSprite);
            AssignObject(ksSo, "targetCamera", mainCamera);
            AssignObject(ksSo, "titleFontAsset", specialEliteFont);
            AssignObject(ksSo, "uiFontAsset", pixelifySansFont);
            ksSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(keepsakesController);

            bool inscriptionApplied = EnsureCarvedDeskInscription(deskSurfaceGroup, deskSr, specialEliteFont);

            // 4. Act1_MicroEvents (ShiftMicroEventController)
            ShiftMicroEventController microEventController = FindOrCreateComponent<ShiftMicroEventController>(scene, "Act1_MicroEvents", null);
            SerializedObject meSo = new SerializedObject(microEventController);
            meSo.Update();
            AssignObject(meSo, "shiftManager", shiftManager);
            AssignObject(meSo, "alignmentController", alignmentController);
            AssignObject(meSo, "subtitleUI", subtitleUI);
            AssignObject(meSo, "globalLight2D", globalLight);
            AssignObject(meSo, "uiFontAsset", pixelifySansFont);
            meSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(microEventController);

            // 5. UI_FirstCaseGuide (FirstCaseGuideController)
            FirstCaseGuideController firstCaseGuide = FindOrCreateComponent<FirstCaseGuideController>(scene, "UI_FirstCaseGuide", null);
            SerializedObject fgSo = new SerializedObject(firstCaseGuide);
            fgSo.Update();
            AssignObject(fgSo, "shiftManager", shiftManager);
            AssignObject(fgSo, "targetCamera", mainCamera);
            AssignObject(fgSo, "stampsRackTransform", stampController != null ? stampController.transform : null);
            AssignObject(fgSo, "dispatchLeverTransform", leverController != null ? leverController.transform : null);
            AssignObject(fgSo, "uiFontAsset", pixelifySansFont);
            fgSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(firstCaseGuide);

            // 6. UI_ShowcaseDebugOverlay (ShowcaseDebugOverlay)
            ShowcaseDebugOverlay showcaseOverlay = FindOrCreateComponent<ShowcaseDebugOverlay>(scene, "UI_ShowcaseDebugOverlay", null);
            SerializedObject scSo = new SerializedObject(showcaseOverlay);
            scSo.Update();
            AssignObject(scSo, "shiftManager", shiftManager);
            AssignObject(scSo, "uiFontAsset", pixelifySansFont);
            scSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(showcaseOverlay);

            // Conecta os 6 módulos no _GameManager (Act1ShiftManager)
            SerializedObject mgrSo = new SerializedObject(shiftManager);
            mgrSo.Update();
            AssignObject(mgrSo, "narrativeBeats", narrativeBeats);
            AssignObject(mgrSo, "alignmentController", alignmentController);
            AssignObject(mgrSo, "keepsakesController", keepsakesController);
            AssignObject(mgrSo, "microEventController", microEventController);
            AssignObject(mgrSo, "firstCaseGuide", firstCaseGuide);
            AssignObject(mgrSo, "showcaseOverlay", showcaseOverlay);
            mgrSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(shiftManager);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log(
                $"{LogPrefix} Bloco 7C aplicado com sucesso em '{DemoScenePath}'!\n" +
                $"• 1) UI_LoreInterlude ({narrativeBeats.gameObject.name}) conectado\n" +
                $"• 2) AlignmentGameplayController ({alignmentController.gameObject.name}) conectado\n" +
                $"• 3) DeskKeepsakesController ({keepsakesController.gameObject.name}) + 3 sprites pixel art + Inscrição G.L.: {inscriptionApplied}\n" +
                $"• 4) ShiftMicroEventController ({microEventController.gameObject.name}) conectado\n" +
                $"• 5) FirstCaseGuideController ({firstCaseGuide.gameObject.name}) conectado\n" +
                $"• 6) ShowcaseDebugOverlay ({showcaseOverlay.gameObject.name} — Ctrl+Shift+D) conectado");
        }

        private static bool EnsureCarvedDeskInscription(Transform deskSurfaceGroup, SpriteRenderer deskSr, TMP_FontAsset specialEliteFont)
        {
            if (deskSurfaceGroup == null)
            {
                return false;
            }

            Transform existing = deskSurfaceGroup.Find("Desk_CarvedInscription");
            GameObject obj = existing != null ? existing.gameObject : new GameObject("Desk_CarvedInscription");
            if (existing == null)
            {
                obj.transform.SetParent(deskSurfaceGroup, false);
                Undo.RegisterCreatedObjectUndo(obj, "Create Desk_CarvedInscription");
            }

            if (deskSr != null)
            {
                Bounds b = deskSr.bounds;
                obj.transform.position = new Vector3(
                    Mathf.Lerp(b.min.x, b.max.x, 0.34f),
                    Mathf.Lerp(b.min.y, b.max.y, 0.055f),
                    0f);
            }
            else
            {
                obj.transform.localPosition = new Vector3(-2.6f, -4.35f, 0f);
            }

            TextMeshPro tmp = obj.GetComponent<TextMeshPro>();
            if (tmp == null)
            {
                tmp = obj.AddComponent<TextMeshPro>();
            }

            if (specialEliteFont != null)
            {
                tmp.font = specialEliteFont;
            }

            tmp.text = "G.L. — NÃO CONFIE NO LIVRO";
            tmp.fontSize = 2.0f;
            tmp.fontStyle = FontStyles.Italic;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.86f, 0.78f, 0.62f, 0.42f); // Entalhe discreto na madeira
            tmp.rectTransform.sizeDelta = new Vector2(5.2f, 0.45f);

            MeshRenderer mr = tmp.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (SortingLayer.NameToID("10_DeskSurface") != 0)
                {
                    mr.sortingLayerName = "10_DeskSurface";
                }
                mr.sortingOrder = -8;
            }

            EditorUtility.SetDirty(obj);
            return true;
        }

        private static Sprite EnsureKeepsakePixelArtSprite(string assetPath, KeepsakeId id)
        {
            if (!File.Exists(Path.GetFullPath(assetPath)))
            {
                const int size = 32;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color32[] px = new Color32[size * size];

                Color32 outline = new Color32(0x1C, 0x20, 0x26, 0xFF);
                Color32 gold = new Color32(0xD4, 0xAF, 0x37, 0xFF);
                Color32 goldLight = new Color32(0xF3, 0xDA, 0x7A, 0xFF);
                Color32 goldDark = new Color32(0x8A, 0x6A, 0x1D, 0xFF);
                Color32 steel = new Color32(0x70, 0x7B, 0x8C, 0xFF);
                Color32 steelDark = new Color32(0x34, 0x3C, 0x47, 0xFF);

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x - 15.5f;
                        float dy = y - 15.5f;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        Color32 c = new Color32(0, 0, 0, 0);

                        if (id == KeepsakeId.ZulmiraButton)
                        {
                            if (dist <= 12.2f && dist >= 10.2f) c = outline;
                            else if (dist < 10.2f)
                            {
                                bool hole = (Mathf.Abs(dx) > 1.8f && Mathf.Abs(dx) < 4.4f && Mathf.Abs(dy) > 1.8f && Mathf.Abs(dy) < 4.4f);
                                if (hole) c = outline;
                                else if (dist > 8.0f) c = goldDark;
                                else if (dx + dy < -3.5f) c = goldLight;
                                else c = gold;
                            }
                        }
                        else if (id == KeepsakeId.ValdirHand)
                        {
                            bool hub = dist <= 4.4f;
                            bool pointer = Mathf.Abs(dx) <= (y > 22 ? 0.9f : 1.7f) && y >= 13 && y <= 28;
                            if (hub || pointer)
                            {
                                bool edge = (hub && dist > 3.1f) || (!hub && Mathf.Abs(dx) >= (y > 22 ? 0.5f : 1.1f)) || y == 28;
                                c = edge ? outline : (dx < 0 ? goldLight : gold);
                            }
                        }
                        else
                        {
                            // Chaveiro do Arquivo (argola metálica + plaqueta de latão 07)
                            float ringDist = Mathf.Sqrt(dx * dx + (y - 21.5f) * (y - 21.5f));
                            bool ringOutline = (ringDist >= 5.5f && ringDist <= 7.8f) || (ringDist >= 2.8f && ringDist <= 4.0f);
                            bool ringFill = ringDist > 4.0f && ringDist < 5.5f;
                            bool tagBody = Mathf.Abs(dx) <= 4.6f && y >= 4 && y <= 16;
                            bool tagEdge = tagBody && (Mathf.Abs(dx) >= 3.6f || y == 4 || y == 16);

                            if (tagEdge) c = outline;
                            else if (tagBody) c = (dx < -1f && y > 10) ? goldLight : (y < 7 ? goldDark : gold);
                            else if (ringOutline) c = outline;
                            else if (ringFill) c = (y > 22 ? steel : steelDark);
                        }

                        px[y * size + x] = c;
                    }
                }

                tex.SetPixels32(px);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(tex);
                File.WriteAllBytes(Path.GetFullPath(assetPath), png);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; dirty = true; }
                if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; dirty = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }

                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                if (settings.spriteMeshType != SpriteMeshType.FullRect)
                {
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    importer.SetTextureSettings(settings);
                    dirty = true;
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static T FindOrCreateComponent<T>(Scene scene, string objectName, Transform preferredParent) where T : Component
        {
            T existing = UnityEngine.Object.FindFirstObjectByType<T>();
            if (existing != null)
            {
                return existing;
            }

            Transform existingTf = preferredParent != null
                ? preferredParent.Find(objectName)
                : FindRootTransform(scene, objectName);

            GameObject go = existingTf != null ? existingTf.gameObject : new GameObject(objectName);
            if (existingTf == null)
            {
                if (preferredParent != null)
                {
                    go.transform.SetParent(preferredParent, false);
                }
                Undo.RegisterCreatedObjectUndo(go, $"Create {objectName}");
            }

            T comp = go.GetComponent<T>();
            if (comp == null)
            {
                comp = go.AddComponent<T>();
            }
            return comp;
        }

        private static Transform FindRootTransform(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == rootName)
                {
                    return roots[i].transform;
                }
            }
            return null;
        }

        private static void AssignObject(SerializedObject so, string propName, UnityEngine.Object value)
        {
            if (so == null || value == null)
            {
                return;
            }

            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
            }
        }

        private static void EnsureFolderHierarchy(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
