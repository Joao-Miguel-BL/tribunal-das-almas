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
    /// Gerador procedural de Pixel Art brutalista anos 1960 (Ordered Bayer Dithering 2x2/4x4,
    /// paleta oficial 70-20-10 e contornos seletivos de 1px em #1C2026) e aplicador seguro
    /// para a cena Demo_Act1.unity (Bloco 4A).
    /// </summary>
    public static class Act1PixelArtGenerator
    {
        private const string LogPrefix = "[Act1PixelArtGenerator]";
        private const string ArtSpritesFolder = "Assets/_Project/Art/Sprites";
        private const string DemoScenePath = "Assets/_Project/Scenes/Demo_Act1.unity";

        // Paleta Oficial 70-20-10
        private static readonly Color32 ColInkDark = new Color32(0x1C, 0x20, 0x26, 0xFF);        // #1C2026 Chumbo
        private static readonly Color32 ColInkDeep = new Color32(0x12, 0x15, 0x1A, 0xFF);        // Sombra profunda
        private static readonly Color32 ColSlate = new Color32(0x34, 0x3C, 0x47, 0xFF);          // #343C47 Ardósia
        private static readonly Color32 ColSlateLight = new Color32(0x46, 0x50, 0x5E, 0xFF);     // Ardósia iluminado
        private static readonly Color32 ColSlateDark = new Color32(0x25, 0x2B, 0x33, 0xFF);      // Ardósia sombra
        private static readonly Color32 ColOlive = new Color32(0x4A, 0x54, 0x48, 0xFF);          // #4A5448 Feltro Oliva
        private static readonly Color32 ColOliveLight = new Color32(0x5B, 0x67, 0x58, 0xFF);
        private static readonly Color32 ColOliveDark = new Color32(0x38, 0x40, 0x36, 0xFF);
        private static readonly Color32 ColMahogany = new Color32(0x2E, 0x23, 0x1E, 0xFF);       // #2E231E Mogno
        private static readonly Color32 ColMahoganyLight = new Color32(0x45, 0x34, 0x2C, 0xFF);
        private static readonly Color32 ColMahoganyDark = new Color32(0x20, 0x17, 0x13, 0xFF);
        private static readonly Color32 ColCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);          // #DFD5C0 Creme
        private static readonly Color32 ColCreamLight = new Color32(0xEE, 0xE6, 0xD6, 0xFF);
        private static readonly Color32 ColMimeograph = new Color32(0xC8, 0xB9, 0x9E, 0xFF);     // #C8B99E Mimeógrafo
        private static readonly Color32 ColMimeographDark = new Color32(0xAD, 0x9D, 0x81, 0xFF);
        private static readonly Color32 ColGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);           // #D4AF37 Dourado
        private static readonly Color32 ColGoldLight = new Color32(0xEC, 0xCC, 0x5A, 0xFF);
        private static readonly Color32 ColGoldDark = new Color32(0x9A, 0x7B, 0x1F, 0xFF);
        private static readonly Color32 ColBlue = new Color32(0x2B, 0x5B, 0x84, 0xFF);           // #2B5B84 Azul
        private static readonly Color32 ColBlueLight = new Color32(0x40, 0x77, 0xA8, 0xFF);
        private static readonly Color32 ColBlueDark = new Color32(0x1B, 0x3C, 0x59, 0xFF);
        private static readonly Color32 ColCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);        // #9E2A2B Carmim
        private static readonly Color32 ColCrimsonLight = new Color32(0xC2, 0x3D, 0x3E, 0xFF);
        private static readonly Color32 ColCrimsonDark = new Color32(0x6E, 0x1A, 0x1B, 0xFF);
        private static readonly Color32 ColViolet = new Color32(0x6C, 0x34, 0x83, 0xFF);         // #6C3483 Púrpura
        private static readonly Color32 ColVioletLight = new Color32(0xBB, 0x8F, 0xCE, 0xFF);    // #BB8FCE Halo Violeta
        private static readonly Color32 ColWhite = new Color32(0xF5, 0xF3, 0xEC, 0xFF);

        // Matrizes Bayer Ordenadas 2x2 e 4x4 (normalizadas entre 0..1)
        private static readonly float[,] Bayer2x2 =
        {
            { 0f / 4f, 2f / 4f },
            { 3f / 4f, 1f / 4f }
        };

        private static readonly float[,] Bayer4x4 =
        {
            {  0f / 16f,  8f / 16f,  2f / 16f, 10f / 16f },
            { 12f / 16f,  4f / 16f, 14f / 16f,  6f / 16f },
            {  3f / 16f, 11f / 16f,  1f / 16f,  9f / 16f },
            { 15f / 16f,  7f / 16f, 13f / 16f,  5f / 16f }
        };

        public struct PixelArtSpriteBundle
        {
            // Cenário
            public Sprite WallConcrete;
            public Sprite WoodMahogany;
            public Sprite DeskFelt;
            public Sprite WindowFogBackdrop;
            public Sprite WindowWiredGlass;
            public Sprite ZoneEDispatchSlot;
            public Sprite QuotaSlate;
            public Sprite ClockFace;
            public Sprite IntercomUnit;

            // Silhuetas e Kael
            public Sprite SoulCommon;
            public Sprite SoulExecutive;
            public Sprite SoulHelena;
            public Sprite KaelPortrait;

            // Balança (Zona B)
            public Sprite ScaleBase;
            public Sprite ScalePillar;
            public Sprite ScaleBeam;
            public Sprite ScaleChains;
            public Sprite ScalePan;

            // Tinta Reveladora (Zona D)
            public Sprite InkBottle;
            public Sprite InkLiquid;
            public Sprite InkDropper;

            // 3 Carimbos Acessíveis + Marca (Zona D)
            public Sprite StampRepouso;
            public Sprite StampReencarnacao;
            public Sprite StampExpurgo;
            public Sprite StampSealMark;

            // Alavanca Pneumática (Zona D)
            public Sprite LeverHousing;
            public Sprite LeverHandle;

            // Documentos, Tarja, Suborno e 6 Relíquias (Zona C & E)
            public Sprite DocCertificate;
            public Sprite DocMimeograph;
            public Sprite DocRedactedBar;
            public Sprite BribeNote;
            public Sprite RelicPocketWatch;
            public Sprite RelicInsulin;
            public Sprite RelicGoldRing;
            public Sprite RelicArchiveKey;
            public Sprite RelicBurnedNotebook;
            public Sprite RelicGeneric;
        }

        [MenuItem("Tools/Demo Ato 1/3. Gerar e Aplicar Pixel Art 1960")]
        public static void GenerateAndApplyPixelArt1960()
        {
            try
            {
                PixelArtSpriteBundle bundle = GenerateAllSprites();

                if (!File.Exists(Path.GetFullPath(DemoScenePath)))
                {
                    Debug.LogWarning(
                        $"{LogPrefix} 37 sprites gerados em '{ArtSpritesFolder}', mas '{DemoScenePath}' ainda não existe. " +
                        "Execute 'Tools/Demo Ato 1/2. Criar Cena Demo_Act1' para montá-la com Pixel Art.");
                    return;
                }

                Scene scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
                int appliedCount = ApplyPixelArtToOpenScene(scene, bundle);

                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, DemoScenePath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (!saved)
                {
                    Debug.LogError($"{LogPrefix} Falha ao salvar a cena '{DemoScenePath}' após aplicar Pixel Art.");
                    return;
                }

                Debug.Log(
                    $"{LogPrefix} Sucesso! 37 sprites Pixel Art 1960 (Bayer 2x2/4x4, FullRect, Point) gerados em '{ArtSpritesFolder}' " +
                    $"e {appliedCount} componentes aplicados com segurança em '{DemoScenePath}'.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogPrefix} Erro durante geração/aplicação de Pixel Art 1960: {ex}");
            }
        }

        /// <summary>
        /// Gera e importa todos os 37 arquivos PNG de Pixel Art 1960 em Assets/_Project/Art/Sprites/.
        /// </summary>
        public static PixelArtSpriteBundle GenerateAllSprites()
        {
            EnsureFolderHierarchyExists(ArtSpritesFolder);

            PixelArtSpriteBundle bundle = new PixelArtSpriteBundle
            {
                WallConcrete = CreateWallConcreteSprite(),
                WoodMahogany = CreateWoodMahoganySprite(),
                DeskFelt = CreateDeskFeltSprite(),
                WindowFogBackdrop = CreateWindowFogBackdropSprite(),
                WindowWiredGlass = CreateWindowWiredGlassSprite(),
                ZoneEDispatchSlot = CreateZoneEDispatchSlotSprite(),
                QuotaSlate = CreateQuotaSlateSprite(),
                ClockFace = CreateClockFaceSprite(),
                IntercomUnit = CreateIntercomUnitSprite(),

                SoulCommon = CreateSoulSilhouetteSprite(SoulSilhouetteStyle.Common),
                SoulExecutive = CreateSoulSilhouetteSprite(SoulSilhouetteStyle.Executive),
                SoulHelena = CreateSoulSilhouetteSprite(SoulSilhouetteStyle.Helena),
                KaelPortrait = CreateKaelPortraitSprite(),

                ScaleBase = CreateScaleBaseSprite(),
                ScalePillar = CreateScalePillarSprite(),
                ScaleBeam = CreateScaleBeamSprite(),
                ScaleChains = CreateScaleChainsSprite(),
                ScalePan = CreateScalePanSprite(),

                InkBottle = CreateInkBottleSprite(),
                InkLiquid = CreateInkLiquidSprite(),
                InkDropper = CreateInkDropperSprite(),

                StampRepouso = CreateAccessibleStampSprite(VerdictType.Repouso),
                StampReencarnacao = CreateAccessibleStampSprite(VerdictType.Reencarnacao),
                StampExpurgo = CreateAccessibleStampSprite(VerdictType.Expurgo),
                StampSealMark = CreateStampSealMarkSprite(),

                LeverHousing = CreateLeverHousingSprite(),
                LeverHandle = CreateLeverHandleSprite(),

                DocCertificate = CreatePaperDocumentSprite(isMimeograph: false),
                DocMimeograph = CreatePaperDocumentSprite(isMimeograph: true),
                DocRedactedBar = CreateRedactedBarSprite(),
                BribeNote = CreateBribeNoteSprite(),

                RelicPocketWatch = CreateRelicPocketWatchSprite(),
                RelicInsulin = CreateRelicInsulinSprite(),
                RelicGoldRing = CreateRelicGoldRingSprite(),
                RelicArchiveKey = CreateRelicArchiveKeySprite(),
                RelicBurnedNotebook = CreateRelicBurnedNotebookSprite(),
                RelicGeneric = CreateRelicGenericSprite()
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return bundle;
        }

        /// <summary>
        /// Carrega o conjunto completo de sprites já importados em Assets/_Project/Art/Sprites/.
        /// </summary>
        public static bool TryLoadExistingSprites(out PixelArtSpriteBundle bundle)
        {
            bundle = new PixelArtSpriteBundle
            {
                WallConcrete = LoadSprite("PA_WallConcrete.png"),
                WoodMahogany = LoadSprite("PA_WoodMahogany.png"),
                DeskFelt = LoadSprite("PA_DeskFelt.png"),
                WindowFogBackdrop = LoadSprite("PA_WindowFogBackdrop.png"),
                WindowWiredGlass = LoadSprite("PA_WindowWiredGlass.png"),
                ZoneEDispatchSlot = LoadSprite("PA_ZoneEDispatchSlot.png"),
                QuotaSlate = LoadSprite("PA_QuotaSlate.png"),
                ClockFace = LoadSprite("PA_ClockFace.png"),
                IntercomUnit = LoadSprite("PA_IntercomUnit.png"),

                SoulCommon = LoadSprite("PA_Soul_Common.png"),
                SoulExecutive = LoadSprite("PA_Soul_Executive.png"),
                SoulHelena = LoadSprite("PA_Soul_Helena.png"),
                KaelPortrait = LoadSprite("PA_Kael_Portrait.png"),

                ScaleBase = LoadSprite("PA_Scale_Base.png"),
                ScalePillar = LoadSprite("PA_Scale_Pillar.png"),
                ScaleBeam = LoadSprite("PA_Scale_Beam.png"),
                ScaleChains = LoadSprite("PA_Scale_Chains.png"),
                ScalePan = LoadSprite("PA_Scale_Pan.png"),

                InkBottle = LoadSprite("PA_Ink_Bottle.png"),
                InkLiquid = LoadSprite("PA_Ink_Liquid.png"),
                InkDropper = LoadSprite("PA_Ink_Dropper.png"),

                StampRepouso = LoadSprite("PA_Stamp_Repouso.png"),
                StampReencarnacao = LoadSprite("PA_Stamp_Reencarnacao.png"),
                StampExpurgo = LoadSprite("PA_Stamp_Expurgo.png"),
                StampSealMark = LoadSprite("PA_Stamp_SealMark.png"),

                LeverHousing = LoadSprite("PA_Lever_Housing.png"),
                LeverHandle = LoadSprite("PA_Lever_Handle.png"),

                DocCertificate = LoadSprite("PA_Doc_Certificate.png"),
                DocMimeograph = LoadSprite("PA_Doc_Mimeograph.png"),
                DocRedactedBar = LoadSprite("PA_Doc_RedactedBar.png"),
                BribeNote = LoadSprite("PA_Bribe_Note.png"),

                RelicPocketWatch = LoadSprite("PA_Relic_PocketWatch.png"),
                RelicInsulin = LoadSprite("PA_Relic_Insulin.png"),
                RelicGoldRing = LoadSprite("PA_Relic_GoldRing.png"),
                RelicArchiveKey = LoadSprite("PA_Relic_ArchiveKey.png"),
                RelicBurnedNotebook = LoadSprite("PA_Relic_BurnedNotebook.png"),
                RelicGeneric = LoadSprite("PA_Relic_Generic.png")
            };

            return bundle.WallConcrete != null &&
                   bundle.DeskFelt != null &&
                   bundle.StampRepouso != null &&
                   bundle.DocCertificate != null &&
                   bundle.KaelPortrait != null;
        }

        /// <summary>
        /// Aplica com segurança todos os sprites Pixel Art na cena aberta (preservando posições,
        /// BoxCollider2D, TextMeshPro e todas as referências do _GameManager / UI).
        /// </summary>
        public static int ApplyPixelArtToOpenScene(Scene scene, PixelArtSpriteBundle bundle)
        {
            if (!scene.IsValid())
            {
                return 0;
            }

            int count = 0;

            // 1. Cenário Zona A & C & D & E (Tiled e Estruturais)
            count += ApplyTiledSprite(FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_Wall"), bundle.WallConcrete, new Vector2(42f, 9.5f));
            count += ApplyTiledSprite(FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_UpperTrim"), bundle.WoodMahogany, new Vector2(42f, 0.55f));
            count += ApplyTiledSprite(FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Window_Frame"), bundle.WoodMahogany, new Vector2(15.6f, 7.2f));
            count += ApplyFittedSprite(FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Window_Interior"), bundle.WindowFogBackdrop, new Vector2(14.8f, 6.4f));
            count += ApplyTiledSprite(FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Window_WiredGlassOverlay"), bundle.WindowWiredGlass, new Vector2(14.8f, 6.4f));

            // Quadro de Cotas
            count += ApplyTiledSprite(FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_QuotaBoard/QuotaBoard_Frame"), bundle.WoodMahogany, new Vector2(9.6f, 5.2f));
            count += ApplyFittedSprite(FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_QuotaBoard/QuotaBoard_Slate"), bundle.QuotaSlate, new Vector2(9.0f, 4.6f));

            // Relógio Analógico
            SpriteRenderer clockFaceSr = FindSpriteRenderer(scene, "ZoneA_BoothBackground/ZoneA_ShiftClock/Clock_Face");
            if (clockFaceSr != null && bundle.ClockFace != null)
            {
                count += ApplyFittedSprite(clockFaceSr, bundle.ClockFace, new Vector2(3.8f, 3.8f));
                SpriteRenderer clockRimSr = FindSpriteRenderer(scene, "ZoneA_BoothBackground/ZoneA_ShiftClock/Clock_Rim");
                if (clockRimSr != null)
                {
                    clockRimSr.enabled = false;
                    EditorUtility.SetDirty(clockRimSr);
                }
            }

            // Silhueta no Guichê + ShiftClockController
            SpriteRenderer soulHeadSr = FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Soul_Silhouette/Silhouette_Head");
            if (soulHeadSr != null && bundle.SoulCommon != null)
            {
                soulHeadSr.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                count += ApplyFittedSprite(soulHeadSr, bundle.SoulCommon, new Vector2(4.8f, 6.0f));
                SpriteRenderer shouldersSr = FindSpriteRenderer(scene, "ZoneA_BoothBackground/Booth_WiredGlassWindow/Soul_Silhouette/Silhouette_Shoulders");
                if (shouldersSr != null)
                {
                    shouldersSr.enabled = false;
                    EditorUtility.SetDirty(shouldersSr);
                }
            }

            ShiftClockController clockController = UnityEngine.Object.FindFirstObjectByType<ShiftClockController>();
            if (clockController != null)
            {
                SerializedObject clockSo = new SerializedObject(clockController);
                clockSo.Update();
                AssignIfPropertyExists(clockSo, "soulSilhouetteRenderer", soulHeadSr);
                AssignIfPropertyExists(clockSo, "soulSilhouetteCommon", bundle.SoulCommon);
                AssignIfPropertyExists(clockSo, "soulSilhouetteExecutive", bundle.SoulExecutive);
                AssignIfPropertyExists(clockSo, "soulSilhouetteHelena", bundle.SoulHelena);
                clockSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(clockController);
                count += 3;
            }

            // Interfone (Zona A)
            count += ApplyTiledSprite(FindSpriteRenderer(scene, "ZoneA_BoothBackground/ZoneA_Intercom/Intercom_Frame"), bundle.WoodMahogany, new Vector2(4.3f, 2.9f));
            SpriteRenderer intercomBodySr = FindSpriteRenderer(scene, "ZoneA_BoothBackground/ZoneA_Intercom/Intercom_Body");
            if (intercomBodySr != null && bundle.IntercomUnit != null)
            {
                count += ApplyFittedSprite(intercomBodySr, bundle.IntercomUnit, new Vector2(3.9f, 2.5f));
                SpriteRenderer grilleSr = FindSpriteRenderer(scene, "ZoneA_BoothBackground/ZoneA_Intercom/Intercom_SpeakerGrille");
                if (grilleSr != null)
                {
                    grilleSr.enabled = false;
                    EditorUtility.SetDirty(grilleSr);
                }
            }

            // Bancada (Zona B, C, D)
            count += ApplyTiledSprite(FindSpriteRenderer(scene, "ZoneB_WeighingScaleArea/Desk_LeftBorder"), bundle.WoodMahogany, new Vector2(10.2f, 13.8f));
            count += ApplyTiledSprite(FindSpriteRenderer(scene, "ZoneC_DeskSurface/Desk_CenterFrame"), bundle.WoodMahogany, new Vector2(20.8f, 13.8f));
            count += ApplyTiledSprite(FindSpriteRenderer(scene, "ZoneC_DeskSurface/Desk_FeltSurface"), bundle.DeskFelt, new Vector2(19.6f, 12.6f));
            count += ApplyTiledSprite(FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Desk_RightToolsBase"), bundle.WoodMahogany, new Vector2(10.2f, 13.8f));

            // 2. Balança do Pesar (Zona B)
            SpriteRenderer scaleBaseSr = FindSpriteRenderer(scene, "ZoneB_WeighingScaleArea/WeighingScale/Scale_BaseWood");
            if (scaleBaseSr != null && bundle.ScaleBase != null)
            {
                scaleBaseSr.transform.localPosition = new Vector3(0f, -3.15f, 0f);
                count += ApplyFittedSprite(scaleBaseSr, bundle.ScaleBase, new Vector2(4.8f, 1.35f));
                SpriteRenderer basePlateSr = FindSpriteRenderer(scene, "ZoneB_WeighingScaleArea/WeighingScale/Scale_BasePlate");
                if (basePlateSr != null)
                {
                    basePlateSr.enabled = false;
                    EditorUtility.SetDirty(basePlateSr);
                }
            }

            count += ApplyFittedSprite(FindSpriteRenderer(scene, "ZoneB_WeighingScaleArea/WeighingScale/Scale_Pillar"), bundle.ScalePillar, new Vector2(0.9f, 5.2f));
            count += ApplyFittedSprite(FindSpriteRenderer(scene, "ZoneB_WeighingScaleArea/WeighingScale/Scale_BeamPivot/Scale_Beam"), bundle.ScaleBeam, new Vector2(7.5f, 0.72f));
            count += ApplyFittedSprite(FindSpriteRenderer(scene, "ZoneB_WeighingScaleArea/WeighingScale/Scale_BeamPivot/Scale_LeftPan_Trigger/LeftPan_Chain"), bundle.ScaleChains, new Vector2(1.1f, 1.85f));
            count += ApplyFittedSprite(FindSpriteRenderer(scene, "ZoneB_WeighingScaleArea/WeighingScale/Scale_BeamPivot/Scale_LeftPan_Trigger/LeftPan_Plate"), bundle.ScalePan, new Vector2(3.1f, 0.75f));
            count += ApplyFittedSprite(FindSpriteRenderer(scene, "ZoneB_WeighingScaleArea/WeighingScale/Scale_BeamPivot/Scale_RightPan/RightPan_Chain"), bundle.ScaleChains, new Vector2(1.1f, 1.85f));
            count += ApplyFittedSprite(FindSpriteRenderer(scene, "ZoneB_WeighingScaleArea/WeighingScale/Scale_BeamPivot/Scale_RightPan/RightPan_Plate"), bundle.ScalePan, new Vector2(3.1f, 0.75f));

            // 3. Tinta Reveladora (Zona D)
            SpriteRenderer inkGlassSr = FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_RevealingInk/Inkwell_Glass");
            if (inkGlassSr != null && bundle.InkBottle != null)
            {
                inkGlassSr.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                count += ApplyFittedSprite(inkGlassSr, bundle.InkBottle, new Vector2(2.4f, 2.7f));
                SpriteRenderer inkCapSr = FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_RevealingInk/Inkwell_Cap");
                if (inkCapSr != null)
                {
                    inkCapSr.enabled = false;
                    EditorUtility.SetDirty(inkCapSr);
                }
            }

            SpriteRenderer inkLiquidSr = FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_RevealingInk/Inkwell_Liquid");
            if (inkLiquidSr != null && bundle.InkLiquid != null)
            {
                inkLiquidSr.transform.localPosition = new Vector3(0f, -0.25f, -0.01f);
                count += ApplyFittedSprite(inkLiquidSr, bundle.InkLiquid, new Vector2(1.45f, 1.15f), preserveOriginalColor: true);
            }

            RevealingInkController inkController = UnityEngine.Object.FindFirstObjectByType<RevealingInkController>();
            if (inkController != null)
            {
                SerializedObject inkSo = new SerializedObject(inkController);
                inkSo.Update();
                AssignIfPropertyExists(inkSo, "dropperCursorSprite", bundle.InkDropper);
                inkSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(inkController);
                count++;
            }

            // 4. Os 3 Carimbos Acessíveis (Zona D) + Marca de Selo
            count += ApplyAccessibleStampToSlot(scene, "Stamp_Repouso", bundle.StampRepouso);
            count += ApplyAccessibleStampToSlot(scene, "Stamp_Reencarnacao", bundle.StampReencarnacao);
            count += ApplyAccessibleStampToSlot(scene, "Stamp_Expurgo", bundle.StampExpurgo);

            StampController stampController = UnityEngine.Object.FindFirstObjectByType<StampController>();
            if (stampController != null)
            {
                SerializedObject stampSo = new SerializedObject(stampController);
                stampSo.Update();
                AssignIfPropertyExists(stampSo, "stampSealSprite", bundle.StampSealMark);
                stampSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(stampController);
                count++;
            }

            // 5. Alavanca Pneumática (Zona D)
            SpriteRenderer leverHousingSr = FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_PneumaticLever/Lever_Housing");
            if (leverHousingSr != null && bundle.LeverHousing != null)
            {
                count += ApplyFittedSprite(leverHousingSr, bundle.LeverHousing, new Vector2(2.2f, 6.2f));
                SpriteRenderer leverSlotSr = FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_PneumaticLever/Lever_Slot");
                if (leverSlotSr != null)
                {
                    leverSlotSr.enabled = false;
                    EditorUtility.SetDirty(leverSlotSr);
                }
            }

            count += ApplyFittedSprite(FindSpriteRenderer(scene, "ZoneD_ToolsAndControls/Tool_PneumaticLever/Lever_Handle/Handle_Knob"), bundle.LeverHandle, new Vector2(2.6f, 1.05f));

            // 6. Zona E (Fresta Inferior e Bilhete de Valter Sombra)
            SpriteRenderer slotTrimSr = FindSpriteRenderer(scene, "ZoneE_DispatchSlot/DispatchSlot_Trim");
            if (slotTrimSr != null && bundle.ZoneEDispatchSlot != null)
            {
                count += ApplyFittedSprite(slotTrimSr, bundle.ZoneEDispatchSlot, new Vector2(12.8f, 1.0f));
                SpriteRenderer slotOpenSr = FindSpriteRenderer(scene, "ZoneE_DispatchSlot/DispatchSlot_Opening");
                if (slotOpenSr != null)
                {
                    slotOpenSr.enabled = false;
                    EditorUtility.SetDirty(slotOpenSr);
                }
            }

            SpriteRenderer bribePaperSr = FindSpriteRenderer(scene, "ZoneE_DispatchSlot/ZoneE_BribeNote/Bribe_Paper");
            if (bribePaperSr != null && bundle.BribeNote != null)
            {
                bribePaperSr.sprite = bundle.BribeNote;
                bribePaperSr.drawMode = SpriteDrawMode.Sliced;
                bribePaperSr.transform.localScale = Vector3.one;
                bribePaperSr.size = new Vector2(5.4f, 3.2f);
                bribePaperSr.color = Color.white;
                EditorUtility.SetDirty(bribePaperSr);
                count++;

                SpriteRenderer bribeBorderSr = FindSpriteRenderer(scene, "ZoneE_DispatchSlot/ZoneE_BribeNote/Bribe_Border");
                if (bribeBorderSr != null)
                {
                    bribeBorderSr.enabled = false;
                    EditorUtility.SetDirty(bribeBorderSr);
                }
            }

            // 7. Retrato do Inspetor Kael (KaelBriefingController)
            KaelBriefingController kaelController = UnityEngine.Object.FindFirstObjectByType<KaelBriefingController>();
            if (kaelController != null && bundle.KaelPortrait != null)
            {
                SerializedObject kaelSo = new SerializedObject(kaelController);
                kaelSo.Update();
                AssignIfPropertyExists(kaelSo, "kaelPortraitSprite", bundle.KaelPortrait);
                kaelSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(kaelController);
                count++;
            }

            // 8. Sprites dinâmicos de Documentos, Tarja e Relíquias no _GameManager (sem alterar referências de casos/UI)
            Act1ShiftManager shiftManager = UnityEngine.Object.FindFirstObjectByType<Act1ShiftManager>();
            if (shiftManager != null)
            {
                SerializedObject gmSo = new SerializedObject(shiftManager);
                gmSo.Update();
                AssignIfPropertyExists(gmSo, "certificatePaperSprite", bundle.DocCertificate);
                AssignIfPropertyExists(gmSo, "mimeographPaperSprite", bundle.DocMimeograph);
                AssignIfPropertyExists(gmSo, "redactedBarSprite", bundle.DocRedactedBar);
                AssignIfPropertyExists(gmSo, "relicPocketWatchSprite", bundle.RelicPocketWatch);
                AssignIfPropertyExists(gmSo, "relicInsulinSprite", bundle.RelicInsulin);
                AssignIfPropertyExists(gmSo, "relicGoldRingSprite", bundle.RelicGoldRing);
                AssignIfPropertyExists(gmSo, "relicArchiveKeySprite", bundle.RelicArchiveKey);
                AssignIfPropertyExists(gmSo, "relicBurnedNotebookSprite", bundle.RelicBurnedNotebook);
                AssignIfPropertyExists(gmSo, "relicGenericSprite", bundle.RelicGeneric);
                gmSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(shiftManager);
                count += 9;
            }

            return count;
        }

        private static int ApplyAccessibleStampToSlot(Scene scene, string stampSlotName, Sprite stampSprite)
        {
            if (stampSprite == null)
            {
                return 0;
            }

            string basePath = $"ZoneD_ToolsAndControls/Tool_StampsRack/{stampSlotName}";
            SpriteRenderer padSr = FindSpriteRenderer(scene, $"{basePath}/Stamp_Pad");
            if (padSr == null)
            {
                return 0;
            }

            padSr.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            int applied = ApplyFittedSprite(padSr, stampSprite, new Vector2(4.2f, 2.0f));

            SpriteRenderer handleSr = FindSpriteRenderer(scene, $"{basePath}/Stamp_Handle");
            if (handleSr != null)
            {
                handleSr.enabled = false;
                EditorUtility.SetDirty(handleSr);
            }

            Transform labelTf = FindTransform(scene, $"{basePath}/Stamp_Label");
            if (labelTf != null)
            {
                labelTf.localPosition = new Vector3(0f, -0.34f, -0.02f);
                EditorUtility.SetDirty(labelTf);
            }

            return applied;
        }

        private static int ApplyTiledSprite(SpriteRenderer sr, Sprite sprite, Vector2 targetWorldSize)
        {
            if (sr == null || sprite == null)
            {
                return 0;
            }

            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.transform.localScale = Vector3.one;
            sr.size = targetWorldSize;
            sr.color = Color.white;
            EditorUtility.SetDirty(sr);
            return 1;
        }

        private static int ApplyFittedSprite(
            SpriteRenderer sr,
            Sprite sprite,
            Vector2 targetWorldSize,
            bool preserveOriginalColor = false)
        {
            if (sr == null || sprite == null)
            {
                return 0;
            }

            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Simple;
            Vector2 boundsSize = sprite.bounds.size;
            float sx = boundsSize.x > 0.001f ? targetWorldSize.x / boundsSize.x : targetWorldSize.x;
            float sy = boundsSize.y > 0.001f ? targetWorldSize.y / boundsSize.y : targetWorldSize.y;
            sr.transform.localScale = new Vector3(sx, sy, 1f);
            if (!preserveOriginalColor)
            {
                sr.color = Color.white;
            }
            EditorUtility.SetDirty(sr);
            return 1;
        }

        private static void AssignIfPropertyExists(SerializedObject so, string propName, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
            }
            else
            {
                Debug.LogWarning($"{LogPrefix} Propriedade '{propName}' não encontrada em '{so.targetObject.GetType().Name}'.");
            }
        }

        private static SpriteRenderer FindSpriteRenderer(Scene scene, string hierarchyPath)
        {
            Transform tf = FindTransform(scene, hierarchyPath);
            return tf != null ? tf.GetComponent<SpriteRenderer>() : null;
        }

        private static Transform FindTransform(Scene scene, string hierarchyPath)
        {
            if (string.IsNullOrEmpty(hierarchyPath) || !scene.IsValid())
            {
                return null;
            }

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

        private static Sprite LoadSprite(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtSpritesFolder}/{fileName}");
        }

        #region Geradores de Pixel Art Procedural (Bayer Dithering 2x2 / 4x4)

        private enum SoulSilhouetteStyle
        {
            Common,
            Executive,
            Helena
        }

        private static Sprite CreateWallConcreteSprite()
        {
            const int w = 64;
            const int h = 64;
            Color32[] px = CreateBuffer(w, h, ColSlate);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Painéis verticais de concreto brutalista 1960 com Bayer 4x4
                    float gradient = (float)y / (h - 1);
                    float hash = DeterministicHash(x, y, 11);
                    Color32 col = PickDitheredColor(ColSlateDark, ColSlate, Mathf.Clamp01(0.32f + gradient * 0.45f + (hash - 0.5f) * 0.16f), x, y, use4x4: true);

                    if (x % 32 == 0 || y % 32 == 0)
                    {
                        col = ColInkDark;
                    }
                    else if (x % 32 == 1 || y % 32 == 31)
                    {
                        col = ColSlateLight;
                    }

                    // Rebites nos cantos das placas
                    if ((x % 32 == 3 || x % 32 == 29) && (y % 32 == 3 || y % 32 == 29))
                    {
                        col = ColInkDeep;
                    }

                    px[y * w + x] = col;
                }
            }

            return SaveAndImportPixelArtSprite(px, w, h, "PA_WallConcrete.png", 16f, TextureWrapMode.Repeat);
        }

        private static Sprite CreateWoodMahoganySprite()
        {
            const int w = 48;
            const int h = 48;
            Color32[] px = CreateBuffer(w, h, ColMahogany);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float wave = Mathf.Sin((x * 0.22f) + Mathf.Sin(y * 0.16f) * 1.4f) * 0.5f + 0.5f;
                    float knot = Mathf.Exp(-(((x - 24) * (x - 24)) / 42f + ((y - 24) * (y - 24)) / 18f));
                    float t = Mathf.Clamp01(wave * 0.65f + DeterministicHash(x, y, 29) * 0.25f - knot * 0.45f);
                    Color32 col = t < 0.36f
                        ? PickDitheredColor(ColMahoganyDark, ColMahogany, t / 0.36f, x, y, use4x4: true)
                        : PickDitheredColor(ColMahogany, ColMahoganyLight, (t - 0.36f) / 0.64f, x, y, use4x4: true);

                    if (y == 0 || y == h - 1)
                    {
                        col = ColInkDark;
                    }

                    px[y * w + x] = col;
                }
            }

            return SaveAndImportPixelArtSprite(px, w, h, "PA_WoodMahogany.png", 16f, TextureWrapMode.Repeat);
        }

        private static Sprite CreateDeskFeltSprite()
        {
            const int w = 64;
            const int h = 64;
            Color32[] px = CreateBuffer(w, h, ColOlive);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float distCenter = Vector2.Distance(new Vector2(x, y), new Vector2(32f, 32f)) / 45f;
                    float noise = DeterministicHash(x, y, 47);
                    float t = Mathf.Clamp01(0.55f - distCenter * 0.25f + (noise - 0.5f) * 0.32f);
                    Color32 col = t < 0.45f
                        ? PickDitheredColor(ColOliveDark, ColOlive, t / 0.45f, x, y, use4x4: true)
                        : PickDitheredColor(ColOlive, ColOliveLight, (t - 0.45f) / 0.55f, x, y, use4x4: true);

                    // Marcas sutis de desgaste de arquivo
                    if (((x + y * 2) % 29 == 0) && noise > 0.72f)
                    {
                        col = ColOliveDark;
                    }

                    px[y * w + x] = col;
                }
            }

            return SaveAndImportPixelArtSprite(px, w, h, "PA_DeskFelt.png", 16f, TextureWrapMode.Repeat);
        }

        private static Sprite CreateWindowFogBackdropSprite()
        {
            const int w = 96;
            const int h = 48;
            Color32[] px = CreateBuffer(w, h, ColInkDeep);
            Color32 fogMid = new Color32(0x27, 0x2F, 0x39, 0xFF);
            Color32 fogGlow = new Color32(0x3B, 0x45, 0x52, 0xFF);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float v = (float)y / (h - 1);
                    float hBand = Mathf.Sin(x * 0.08f) * 0.12f + Mathf.Cos(y * 0.25f) * 0.08f;
                    float t = Mathf.Clamp01(0.22f + (1f - Mathf.Abs(v - 0.42f)) * 0.55f + hBand);
                    Color32 col = t < 0.5f
                        ? PickDitheredColor(ColInkDeep, fogMid, t * 2f, x, y, use4x4: true)
                        : PickDitheredColor(fogMid, fogGlow, (t - 0.5f) * 2f, x, y, use4x4: true);

                    // Colunas verticais distantes de arquivamento ao fundo
                    if ((x >= 10 && x <= 14 || x >= 78 && x <= 84) && y < 38)
                    {
                        col = PickDitheredColor(ColInkDeep, ColSlateDark, 0.35f, x, y, use4x4: false);
                    }

                    px[y * w + x] = col;
                }
            }

            return SaveAndImportPixelArtSprite(px, w, h, "PA_WindowFogBackdrop.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateWindowWiredGlassSprite()
        {
            const int w = 32;
            const int h = 32;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));
            Color32 wireDark = new Color32(0x1C, 0x20, 0x26, 0xAA);
            Color32 wireSheen = new Color32(0x8C, 0x99, 0xA8, 0x55);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isDiag = (x == y) || (x == w - 1 - y);
                    bool isGrid = (x % 16 == 0) || (y % 16 == 0);
                    if (isDiag || isGrid)
                    {
                        px[y * w + x] = ((x + y) % 4 == 0) ? wireSheen : wireDark;
                    }
                    else if ((x + y) % 13 == 0 && (x % 2 == 0))
                    {
                        px[y * w + x] = new Color32(0x4A, 0x54, 0x48, 0x18);
                    }
                }
            }

            return SaveAndImportPixelArtSprite(px, w, h, "PA_WindowWiredGlass.png", 16f, TextureWrapMode.Repeat);
        }

        private static Sprite CreateZoneEDispatchSlotSprite()
        {
            const int w = 96;
            const int h = 16;
            Color32[] px = CreateBuffer(w, h, ColSlateDark);

            DrawFilledRect(px, w, h, 0, 0, w, h, ColSlate);
            DrawDitheredRect(px, w, h, 2, 2, w - 4, h - 4, ColSlateDark, ColSlate, use4x4: false, horizontalGrad: false);
            DrawFilledRect(px, w, h, 5, 5, w - 10, 6, ColInkDeep);
            DrawFilledRect(px, w, h, 6, 4, w - 12, 1, ColGoldDark);
            // Parafusos nas extremidades
            DrawFilledRect(px, w, h, 3, 7, 2, 2, ColGold);
            DrawFilledRect(px, w, h, w - 5, 7, 2, 2, ColGold);
            DrawBorder1px(px, w, h, ColInkDark);

            return SaveAndImportPixelArtSprite(px, w, h, "PA_ZoneEDispatchSlot.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateQuotaSlateSprite()
        {
            const int w = 80;
            const int h = 44;
            Color32[] px = CreateBuffer(w, h, ColInkDark);

            DrawDitheredRect(px, w, h, 2, 2, w - 4, h - 4, ColInkDeep, ColInkDark, use4x4: true, horizontalGrad: false);
            // Canto em giz suave e pregos dourados
            DrawFilledRect(px, w, h, 3, 3, 2, 2, ColGoldDark);
            DrawFilledRect(px, w, h, w - 5, 3, 2, 2, ColGoldDark);
            DrawFilledRect(px, w, h, 3, h - 5, 2, 2, ColGoldDark);
            DrawFilledRect(px, w, h, w - 5, h - 5, 2, 2, ColGoldDark);
            DrawBorder1px(px, w, h, ColSlateLight);

            return SaveAndImportPixelArtSprite(px, w, h, "PA_QuotaSlate.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateClockFaceSprite()
        {
            const int size = 64;
            Color32[] px = CreateBuffer(size, size, new Color32(0, 0, 0, 0));
            float cx = 31.5f;
            float cy = 31.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    if (dist <= 30.5f)
                    {
                        if (dist >= 29.2f)
                        {
                            px[y * size + x] = ColInkDark;
                        }
                        else if (dist >= 25.2f)
                        {
                            float rimShade = (y > cy) ? 0.72f : 0.28f;
                            px[y * size + x] = PickDitheredColor(ColMahoganyDark, ColMahoganyLight, rimShade, x, y, use4x4: false);
                        }
                        else if (dist >= 24.0f)
                        {
                            px[y * size + x] = ColGoldDark;
                        }
                        else
                        {
                            float faceShade = Mathf.Clamp01(0.78f - (dist / 36f));
                            px[y * size + x] = PickDitheredColor(ColMimeograph, ColCream, faceShade, x, y, use4x4: true);
                        }
                    }
                }
            }

            return SaveAndImportPixelArtSprite(px, size, size, "PA_ClockFace.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateIntercomUnitSprite()
        {
            const int w = 48;
            const int h = 32;
            Color32[] px = CreateBuffer(w, h, ColSlateDark);

            DrawDitheredRect(px, w, h, 1, 1, w - 2, h - 2, ColSlateDark, ColSlate, use4x4: false, horizontalGrad: false);
            // Grade metálica do alto-falante na metade superior
            DrawFilledRect(px, w, h, 6, 15, w - 12, 12, ColInkDark);
            for (int sy = 17; sy <= 25; sy += 2)
            {
                DrawFilledRect(px, w, h, 8, sy, w - 16, 1, ColSlateLight);
            }

            // Rebites
            DrawFilledRect(px, w, h, 3, 3, 2, 2, ColGoldDark);
            DrawFilledRect(px, w, h, w - 5, 3, 2, 2, ColGoldDark);
            DrawBorder1px(px, w, h, ColInkDark);

            return SaveAndImportPixelArtSprite(px, w, h, "PA_IntercomUnit.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateSoulSilhouetteSprite(SoulSilhouetteStyle style)
        {
            const int w = 48;
            const int h = 64;
            float[] mask = new float[w * h];

            // Torso / Ombros etéreos
            PaintSoftEllipse(mask, w, h, 24f, 13f, style == SoulSilhouetteStyle.Executive ? 18f : 15.5f, 17f, 1.0f);
            // Pescoço
            PaintSoftEllipse(mask, w, h, 24f, 31f, 4.5f, 6f, 0.95f);
            // Cabeça
            PaintSoftEllipse(mask, w, h, 24f, 41.5f, 7.6f, 9.2f, 1.0f);

            if (style == SoulSilhouetteStyle.Executive)
            {
                // Chapéu fedora de aba larga
                PaintSoftEllipse(mask, w, h, 24f, 49.5f, 13.5f, 2.5f, 0.95f);
                PaintSoftEllipse(mask, w, h, 24f, 54.0f, 8.2f, 4.8f, 1.0f);
            }
            else if (style == SoulSilhouetteStyle.Helena)
            {
                // Capa de chuva com gola alta e cabelo ondulado
                PaintSoftEllipse(mask, w, h, 17.5f, 36.5f, 5.2f, 8.8f, 0.92f);
                PaintSoftEllipse(mask, w, h, 30.5f, 36.5f, 5.2f, 8.8f, 0.92f);
                PaintSoftEllipse(mask, w, h, 15.5f, 27.0f, 4.8f, 6.2f, 0.88f);
                PaintSoftEllipse(mask, w, h, 32.5f, 27.0f, 4.8f, 6.2f, 0.88f);
            }

            // Bordas suaves com Bayer dithering SEM contorno preto (#1C2026)
            Color32 bodyDark = new Color32(0x16, 0x1A, 0x20, 0xFF);
            Color32 bodyMid = new Color32(0x27, 0x2F, 0x3A, 0xFF);
            Color32 edgeGlow = new Color32(0x46, 0x52, 0x62, 0xC8);
            Color32[] px = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float m = mask[y * w + x];
                    if (m <= 0.12f)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Dither nas bordas etéreas (sem contorno sólido)
                    float threshold = Bayer4x4[y & 3, x & 3];
                    if (m < 0.55f)
                    {
                        float norm = (m - 0.12f) / 0.43f;
                        px[y * w + x] = norm > threshold ? edgeGlow : new Color32(0, 0, 0, 0);
                    }
                    else
                    {
                        float innerT = Mathf.Clamp01((m - 0.55f) / 0.45f);
                        Color32 baseCol = PickDitheredColor(bodyMid, bodyDark, innerT, x, y, use4x4: true);
                        baseCol.a = 230;
                        px[y * w + x] = baseCol;
                    }
                }
            }

            // Sutil brilho nos olhos para leitura no vidro aramado (não caricato)
            if (style == SoulSilhouetteStyle.Helena)
            {
                px[42 * w + 21] = new Color32(0xBB, 0x8F, 0xCE, 0x90);
                px[42 * w + 27] = new Color32(0xBB, 0x8F, 0xCE, 0x90);
            }

            string fileName = style switch
            {
                SoulSilhouetteStyle.Executive => "PA_Soul_Executive.png",
                SoulSilhouetteStyle.Helena => "PA_Soul_Helena.png",
                _ => "PA_Soul_Common.png"
            };

            return SaveAndImportPixelArtSprite(px, w, h, fileName, 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateKaelPortraitSprite()
        {
            const int w = 48;
            const int h = 56;
            Color32[] px = CreateBuffer(w, h, ColInkDeep);

            // Fundo sombrio dithered
            DrawDitheredRect(px, w, h, 0, 0, w, h, ColInkDeep, new Color32(0x1E, 0x24, 0x2C, 0xFF), use4x4: true, horizontalGrad: false);

            // Ombros e sobretudo monolítico
            DrawDitheredRect(px, w, h, 6, 0, 36, 18, ColInkDark, ColSlateDark, use4x4: true, horizontalGrad: false);
            // Gola levantada
            DrawFilledRect(px, w, h, 14, 15, 20, 6, ColSlate);
            // Crachá 07-K dourado na lapela
            DrawFilledRect(px, w, h, 30, 8, 6, 4, ColGold);
            DrawFilledRect(px, w, h, 31, 9, 4, 2, ColGoldLight);

            // Rosto oculto na sombra
            DrawFilledRect(px, w, h, 15, 19, 18, 17, ColInkDark);

            // Óculos redondos brancos brilhantes característicos de Kael
            DrawFilledCircle(px, w, h, 19, 28, 3.2f, ColWhite);
            DrawFilledCircle(px, w, h, 29, 28, 3.2f, ColWhite);
            DrawFilledRect(px, w, h, 22, 28, 4, 1, ColWhite);
            // Reflexo interno sutil
            px[29 * w + 18] = ColCreamLight;
            px[29 * w + 28] = ColCreamLight;

            // Chapéu fedora em mogno escuro e sombra
            DrawFilledRect(px, w, h, 7, 35, 34, 3, ColMahogany);
            DrawFilledRect(px, w, h, 13, 38, 22, 10, ColInkDeep);
            DrawFilledRect(px, w, h, 13, 38, 22, 2, ColMahoganyLight);

            return SaveAndImportPixelArtSprite(px, w, h, "PA_Kael_Portrait.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateScaleBaseSprite()
        {
            const int w = 64;
            const int h = 24;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            // Base de madeira mogno em degraus + placa metálica oxidada
            DrawDitheredRect(px, w, h, 2, 2, w - 4, 10, ColMahoganyDark, ColMahoganyLight, use4x4: false, horizontalGrad: false);
            DrawDitheredRect(px, w, h, 8, 12, w - 16, 6, ColSlateDark, ColSlateLight, use4x4: false, horizontalGrad: false);
            DrawFilledRect(px, w, h, 20, 18, w - 40, 4, ColGoldDark);
            DrawFilledRect(px, w, h, 24, 5, 16, 4, ColGold);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Scale_Base.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateScalePillarSprite()
        {
            const int w = 16;
            const int h = 64;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            DrawDitheredRect(px, w, h, 4, 2, 8, h - 4, ColSlateDark, ColSlateLight, use4x4: true, horizontalGrad: true);
            DrawFilledRect(px, w, h, 3, 18, 10, 3, ColGoldDark);
            DrawFilledRect(px, w, h, 3, 44, 10, 3, ColGoldDark);
            DrawFilledRect(px, w, h, 5, h - 7, 6, 4, ColGold);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Scale_Pillar.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateScaleBeamSprite()
        {
            const int w = 96;
            const int h = 16;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            DrawDitheredRect(px, w, h, 3, 5, w - 6, 6, ColSlateDark, ColSlateLight, use4x4: false, horizontalGrad: false);
            // Ornamento central e ganchos laterais em latão
            DrawFilledCircle(px, w, h, w / 2, h / 2, 5.2f, ColGoldDark);
            DrawFilledCircle(px, w, h, w / 2, h / 2, 3.0f, ColGoldLight);
            DrawFilledRect(px, w, h, 5, 3, 5, 9, ColGold);
            DrawFilledRect(px, w, h, w - 10, 3, 5, 9, ColGold);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Scale_Beam.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateScaleChainsSprite()
        {
            const int w = 16;
            const int h = 32;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            // Correntes finas em "V"
            DrawPixelLine(px, w, h, 8, h - 1, 2, 1, ColGoldDark);
            DrawPixelLine(px, w, h, 8, h - 1, 13, 1, ColGoldDark);
            DrawPixelLine(px, w, h, 8, h - 2, 2, 0, ColSlateLight);
            DrawPixelLine(px, w, h, 8, h - 2, 13, 0, ColSlateLight);
            DrawFilledRect(px, w, h, 7, h - 3, 2, 2, ColGold);

            return SaveAndImportPixelArtSprite(px, w, h, "PA_Scale_Chains.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateScalePanSprite()
        {
            const int w = 40;
            const int h = 16;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            DrawDitheredRect(px, w, h, 2, 6, w - 4, 4, ColSlate, ColSlateLight, use4x4: false, horizontalGrad: false);
            DrawDitheredRect(px, w, h, 5, 3, w - 10, 4, ColGoldDark, ColGold, use4x4: false, horizontalGrad: false);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Scale_Pan.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateInkBottleSprite()
        {
            const int w = 32;
            const int h = 36;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            // Corpo de vidro escuro + gargalo + tampa metálica
            DrawDitheredRect(px, w, h, 4, 3, w - 8, 22, ColSlateDark, ColSlateLight, use4x4: true, horizontalGrad: true);
            DrawFilledRect(px, w, h, 10, 25, 12, 4, ColSlate);
            DrawDitheredRect(px, w, h, 9, 29, 14, 5, ColMahoganyDark, ColGoldDark, use4x4: false, horizontalGrad: false);

            // Rótulo antigo em creme na frente do frasco
            DrawFilledRect(px, w, h, 7, 8, w - 14, 11, ColCream);
            DrawFilledRect(px, w, h, 9, 14, w - 18, 2, ColViolet);
            DrawFilledRect(px, w, h, 9, 10, w - 20, 1, ColInkDark);

            // Brilho vertical no vidro
            DrawFilledRect(px, w, h, 6, 6, 1, 16, ColWhite);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Ink_Bottle.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateInkLiquidSprite()
        {
            const int w = 24;
            const int h = 24;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            DrawDitheredRect(px, w, h, 2, 2, w - 4, h - 4, ColViolet, ColVioletLight, use4x4: true, horizontalGrad: false);
            DrawFilledRect(px, w, h, 3, h - 5, w - 6, 2, ColVioletLight);
            px[8 * w + 7] = ColWhite;
            px[9 * w + 8] = ColWhite;

            return SaveAndImportPixelArtSprite(px, w, h, "PA_Ink_Liquid.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateInkDropperSprite()
        {
            const int w = 24;
            const int h = 24;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            // Bulbo de borracha violeta no topo + tubo de vidro + gota luminosa na ponta
            DrawFilledCircle(px, w, h, 12, 18, 4.2f, ColViolet);
            DrawFilledRect(px, w, h, 10, 13, 4, 3, ColMahogany);
            DrawFilledRect(px, w, h, 10, 5, 4, 8, ColCreamLight);
            DrawFilledRect(px, w, h, 11, 5, 2, 6, ColVioletLight);
            DrawFilledRect(px, w, h, 11, 2, 2, 3, ColVioletLight);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Ink_Dropper.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateAccessibleStampSprite(VerdictType verdict)
        {
            const int w = 52;
            const int h = 26;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            Color32 padDark;
            Color32 padLight;
            string fileName;

            switch (verdict)
            {
                case VerdictType.Repouso:
                    padDark = ColGoldDark;
                    padLight = ColGold;
                    fileName = "PA_Stamp_Repouso.png";
                    break;
                case VerdictType.Reencarnacao:
                    padDark = ColBlueDark;
                    padLight = ColBlueLight;
                    fileName = "PA_Stamp_Reencarnacao.png";
                    break;
                default:
                    padDark = ColCrimsonDark;
                    padLight = ColCrimsonLight;
                    fileName = "PA_Stamp_Expurgo.png";
                    break;
            }

            // Base de borracha / placa do carimbo na metade inferior (y = 2..13)
            DrawDitheredRect(px, w, h, 3, 2, w - 6, 11, padDark, padLight, use4x4: false, horizontalGrad: false);
            DrawFilledRect(px, w, h, 3, 12, w - 6, 2, ColSlateLight);

            // Haste de madeira mogno com silhueta acessível distinta no topo:
            DrawDitheredRect(px, w, h, 22, 14, 8, 5, ColMahoganyDark, ColMahoganyLight, use4x4: false, horizontalGrad: true);

            if (verdict == VerdictType.Repouso)
            {
                // Repouso (#D4AF37): Cabo com topo ARREDONDADO / ESFÉRICO
                DrawFilledCircle(px, w, h, 26, 20, 4.8f, ColMahoganyLight);
                DrawFilledCircle(px, w, h, 25, 21, 2.2f, ColGold);
            }
            else if (verdict == VerdictType.Reencarnacao)
            {
                // Reencarnação (#2B5B84): Cabo com topo QUADRADO / RETO
                DrawDitheredRect(px, w, h, 18, 18, 16, 6, ColMahogany, ColMahoganyLight, use4x4: false, horizontalGrad: false);
                DrawFilledRect(px, w, h, 20, 21, 12, 2, ColBlueLight);
            }
            else
            {
                // Expurgo (#9E2A2B): Cabo com topo TRIANGULAR / PONTUDO
                DrawFilledTriangle(px, w, h, new Vector2(17f, 17f), new Vector2(35f, 17f), new Vector2(26f, 24.5f), ColMahoganyLight);
                DrawFilledRect(px, w, h, 25, 19, 2, 3, ColCrimsonLight);
            }

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, fileName, 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateStampSealMarkSprite()
        {
            const int w = 48;
            const int h = 24;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));
            Color32 solid = new Color32(255, 255, 255, 240);
            Color32 worn = new Color32(255, 255, 255, 130);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool outerBorder = x <= 1 || x >= w - 2 || y <= 1 || y >= h - 2;
                    bool innerBorder = (x == 3 || x == w - 4) && y >= 3 && y <= h - 4
                                    || (y == 3 || y == h - 4) && x >= 3 && x <= w - 4;
                    if (outerBorder || innerBorder)
                    {
                        float hVal = DeterministicHash(x, y, 73);
                        if (hVal > 0.14f)
                        {
                            px[y * w + x] = hVal > 0.40f ? solid : worn;
                        }
                    }
                    else if (DeterministicHash(x, y, 91) > 0.94f)
                    {
                        px[y * w + x] = new Color32(255, 255, 255, 65);
                    }
                }
            }

            return SaveAndImportPixelArtSprite(px, w, h, "PA_Stamp_SealMark.png", 16f, TextureWrapMode.Clamp, new Vector4(6f, 6f, 6f, 6f));
        }

        private static Sprite CreateLeverHousingSprite()
        {
            const int w = 24;
            const int h = 64;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            DrawDitheredRect(px, w, h, 2, 2, w - 4, h - 4, ColSlateDark, ColSlateLight, use4x4: true, horizontalGrad: true);
            // Tubo e trilho pneumático central em latão e sombra
            DrawFilledRect(px, w, h, 6, 6, w - 12, h - 12, ColGoldDark);
            DrawFilledRect(px, w, h, 9, 8, w - 18, h - 16, ColInkDeep);
            DrawFilledRect(px, w, h, 4, 4, 2, 2, ColGold);
            DrawFilledRect(px, w, h, w - 6, 4, 2, 2, ColGold);
            DrawFilledRect(px, w, h, 4, h - 6, 2, 2, ColGold);
            DrawFilledRect(px, w, h, w - 6, h - 6, 2, 2, ColGold);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Lever_Housing.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateLeverHandleSprite()
        {
            const int w = 32;
            const int h = 16;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            DrawDitheredRect(px, w, h, 2, 3, w - 4, 10, ColCrimsonDark, ColCrimsonLight, use4x4: false, horizontalGrad: false);
            DrawFilledRect(px, w, h, 11, 2, 10, 12, ColSlateLight);
            DrawFilledRect(px, w, h, 4, 9, 6, 2, ColGold);
            DrawFilledRect(px, w, h, w - 10, 9, 6, 2, ColGold);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Lever_Handle.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreatePaperDocumentSprite(bool isMimeograph)
        {
            const int w = 48;
            const int h = 56;
            Color32 mimeoEdgeLight = new Color32(0xDC, 0xD0, 0xB8, 0xFF);
            Color32 mimeoCenterBase = new Color32(0xE2, 0xD6, 0xBE, 0xFF);
            Color32 mimeoCenterSoftDark = new Color32(0xDD, 0xD1, 0xB8, 0xFF);
            Color32 mimeoCenterSoftLight = new Color32(0xE6, 0xDB, 0xC6, 0xFF);

            Color32 baseLight = isMimeograph ? mimeoEdgeLight : ColCreamLight;
            Color32 baseDark = isMimeograph ? ColMimeograph : ColCream;
            Color32[] px = CreateBuffer(w, h, baseDark);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isBorder = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                    if (isBorder)
                    {
                        px[y * w + x] = ColInkDark;
                        continue;
                    }

                    if (isMimeograph)
                    {
                        bool inAgingRim = x <= 4 || y <= 4 || x >= w - 5 || y >= h - 5;
                        float hash = DeterministicHash(x, y, 103);
                        if (inAgingRim)
                        {
                            Color32 rimCol = PickDitheredColor(ColMimeograph, mimeoEdgeLight, Mathf.Clamp01(0.45f + (hash - 0.5f) * 0.16f), x, y, use4x4: true);
                            px[y * w + x] = rimCol;
                        }
                        else
                        {
                            // Miolo limpo creme-areia (#E2D6BE) com variação mínima (<= 5%) para alto contraste WCAG AAA
                            if (hash < 0.12f)
                            {
                                px[y * w + x] = mimeoCenterSoftDark;
                            }
                            else if (hash > 0.88f)
                            {
                                px[y * w + x] = mimeoCenterSoftLight;
                            }
                            else
                            {
                                px[y * w + x] = mimeoCenterBase;
                            }
                        }
                        continue;
                    }

                    bool nearEdge = x <= 2 || y <= 2 || x >= w - 3 || y >= h - 3;
                    float certHash = DeterministicHash(x, y, 117);
                    float grad = nearEdge ? 0.25f : 0.72f;
                    Color32 c = PickDitheredColor(baseDark, baseLight, Mathf.Clamp01(grad + (certHash - 0.5f) * 0.22f), x, y, use4x4: true);

                    // Faixa sutil de cabeçalho de arquivo
                    if ((y == h - 5 || y == h - 6) && x >= 4 && x <= w - 5)
                    {
                        c = ColMimeographDark;
                    }

                    px[y * w + x] = c;
                }
            }

            if (isMimeograph)
            {
                // Clipe metálico preso no canto superior direito
                DrawFilledRect(px, w, h, w - 11, h - 8, 4, 7, ColSlateLight);
                DrawFilledRect(px, w, h, w - 10, h - 7, 2, 5, ColInkDark);
            }

            string fileName = isMimeograph ? "PA_Doc_Mimeograph.png" : "PA_Doc_Certificate.png";
            return SaveAndImportPixelArtSprite(px, w, h, fileName, 16f, TextureWrapMode.Clamp, new Vector4(6f, 6f, 6f, 10f));
        }

        private static Sprite CreateRedactedBarSprite()
        {
            const int w = 64;
            const int h = 16;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));
            Color32 dryInkMid = new Color32(0x28, 0x2D, 0x36, 0xFF);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float hVal = DeterministicHash(x, y, 139);
                    bool edge = y <= 1 || y >= h - 2 || x <= 1 || x >= w - 2;
                    if (edge && hVal < 0.35f)
                    {
                        continue;
                    }

                    px[y * w + x] = PickDitheredColor(ColInkDeep, dryInkMid, hVal * 0.65f, x, y, use4x4: true);
                }
            }

            return SaveAndImportPixelArtSprite(px, w, h, "PA_Doc_RedactedBar.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateBribeNoteSprite()
        {
            const int w = 48;
            const int h = 32;
            Color32[] px = CreateBuffer(w, h, ColMahogany);

            DrawDitheredRect(px, w, h, 1, 1, w - 2, h - 2, ColMahoganyDark, ColMahoganyLight, use4x4: true, horizontalGrad: false);
            DrawBorder1px(px, w, h, ColViolet);
            // Selo de cera violeta no canto superior esquerdo
            DrawFilledCircle(px, w, h, 7, h - 7, 3.3f, ColViolet);
            DrawFilledCircle(px, w, h, 7, h - 7, 1.5f, ColVioletLight);

            return SaveAndImportPixelArtSprite(px, w, h, "PA_Bribe_Note.png", 16f, TextureWrapMode.Clamp, new Vector4(12f, 6f, 6f, 12f));
        }

        private static Sprite CreateRelicPocketWatchSprite()
        {
            const int w = 32;
            const int h = 32;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            // Coroa superior e argola do relógio
            DrawFilledCircle(px, w, h, 16, 27, 2.2f, ColGold);
            DrawFilledCircle(px, w, h, 16, 27, 1.0f, new Color32(0, 0, 0, 0));
            DrawFilledRect(px, w, h, 13, 23, 6, 3, ColGoldDark);

            // Caixa metálica dourada oxidada + mostrador creme
            DrawFilledCircle(px, w, h, 16, 13.5f, 10.2f, ColGoldDark);
            DrawFilledCircle(px, w, h, 16, 14.0f, 8.8f, ColGold);
            DrawFilledCircle(px, w, h, 16, 13.5f, 6.8f, ColCreamLight);

            // Ponteiros e trinca/fuligem
            DrawPixelLine(px, w, h, 16, 14, 16, 19, ColInkDark);
            DrawPixelLine(px, w, h, 16, 14, 20, 11, ColInkDark);
            DrawFilledCircle(px, w, h, 16, 14, 1.3f, ColCrimson);
            DrawFilledRect(px, w, h, 19, 7, 5, 4, ColMahogany);
            DrawFilledRect(px, w, h, 20, 8, 3, 2, ColInkDeep);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Relic_PocketWatch.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateRelicInsulinSprite()
        {
            const int w = 32;
            const int h = 32;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            // Ampola de insulina 32x32 transparente ao redor
            DrawDitheredRect(px, w, h, 9, 4, 14, 17, ColCream, ColCreamLight, use4x4: true, horizontalGrad: true);
            DrawDitheredRect(px, w, h, 10, 6, 12, 8, ColBlueDark, ColBlueLight, use4x4: true, horizontalGrad: false);
            DrawFilledRect(px, w, h, 11, 9, 10, 2, ColCreamLight);
            DrawFilledRect(px, w, h, 14, 7, 4, 6, ColCrimsonLight); // Cruz médica
            DrawFilledRect(px, w, h, 12, 9, 8, 2, ColCrimsonLight);

            // Gargalo e tampa lacrada dourada
            DrawFilledRect(px, w, h, 12, 21, 8, 3, ColSlateLight);
            DrawDitheredRect(px, w, h, 11, 24, 10, 4, ColGoldDark, ColGoldLight, use4x4: false, horizontalGrad: true);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Relic_Insulin.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateRelicGoldRingSprite()
        {
            const int w = 32;
            const int h = 32;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            DrawFilledCircle(px, w, h, 16, 14, 9.8f, ColGoldDark);
            DrawFilledCircle(px, w, h, 16, 15, 8.2f, ColGoldLight);
            DrawFilledCircle(px, w, h, 16, 14, 4.6f, new Color32(0, 0, 0, 0));

            // Engaste e gema carmim
            DrawFilledRect(px, w, h, 12, 21, 8, 5, ColGoldDark);
            DrawFilledRect(px, w, h, 13, 22, 6, 4, ColCrimsonLight);
            DrawFilledRect(px, w, h, 14, 24, 2, 1, ColWhite);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Relic_GoldRing.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateRelicArchiveKeySprite()
        {
            const int w = 32;
            const int h = 32;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            // Cabeça ornamentada da chave de arquivo (diagonal/horizontal bem legível)
            DrawFilledCircle(px, w, h, 9, 17, 6.2f, ColGoldDark);
            DrawFilledCircle(px, w, h, 9, 17.5f, 4.8f, ColGoldLight);
            DrawFilledCircle(px, w, h, 9, 17, 2.3f, new Color32(0, 0, 0, 0));

            // Haste e dentes metálicos
            DrawDitheredRect(px, w, h, 14, 15, 14, 4, ColGoldDark, ColGold, use4x4: false, horizontalGrad: false);
            DrawFilledRect(px, w, h, 21, 10, 3, 5, ColGoldDark);
            DrawFilledRect(px, w, h, 25, 11, 3, 4, ColGoldLight);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Relic_ArchiveKey.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateRelicBurnedNotebookSprite()
        {
            const int w = 32;
            const int h = 32;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            DrawDitheredRect(px, w, h, 6, 4, 20, 24, ColMahoganyDark, ColMahoganyLight, use4x4: true, horizontalGrad: false);
            DrawFilledRect(px, w, h, 6, 4, 3, 24, ColInkDeep);
            DrawFilledRect(px, w, h, 12, 18, 10, 6, ColCream);
            DrawFilledRect(px, w, h, 13, 20, 8, 1, ColInkDark);
            DrawFilledRect(px, w, h, 19, 2, 4, 6, ColCrimson);
            // Canto superior direito chamuscado pelas chamas
            DrawFilledRect(px, w, h, 21, 22, 6, 6, new Color32(0, 0, 0, 0));
            DrawFilledRect(px, w, h, 19, 21, 3, 3, ColInkDeep);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Relic_BurnedNotebook.png", 16f, TextureWrapMode.Clamp);
        }

        private static Sprite CreateRelicGenericSprite()
        {
            const int w = 32;
            const int h = 32;
            Color32[] px = CreateBuffer(w, h, new Color32(0, 0, 0, 0));

            DrawDitheredRect(px, w, h, 5, 5, 22, 21, ColMimeographDark, ColCream, use4x4: true, horizontalGrad: false);
            DrawFilledRect(px, w, h, 15, 5, 2, 21, ColMahogany);
            DrawFilledRect(px, w, h, 5, 14, 22, 2, ColMahogany);
            DrawFilledCircle(px, w, h, 16, 15, 3.6f, ColCrimson);
            DrawFilledCircle(px, w, h, 16, 15, 1.8f, ColGold);

            ApplySelectiveOutline(px, w, h, ColInkDark);
            return SaveAndImportPixelArtSprite(px, w, h, "PA_Relic_Generic.png", 16f, TextureWrapMode.Clamp);
        }

        #endregion

        #region Primitivas de Rasterização, Bayer Dithering & Importação

        private static Color32[] CreateBuffer(int width, int height, Color32 fill)
        {
            Color32[] buffer = new Color32[width * height];
            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] = fill;
            }
            return buffer;
        }

        private static Color32 PickDitheredColor(Color32 dark, Color32 light, float t, int x, int y, bool use4x4)
        {
            float clamped = Mathf.Clamp01(t);
            float threshold = use4x4
                ? Bayer4x4[y & 3, x & 3]
                : Bayer2x2[y & 1, x & 1];
            return clamped > threshold ? light : dark;
        }

        private static float DeterministicHash(int x, int y, int seed)
        {
            uint n = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0xFFFFu) / 65535f;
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

        private static void DrawDitheredRect(
            Color32[] px,
            int w,
            int h,
            int rx,
            int ry,
            int rw,
            int rh,
            Color32 dark,
            Color32 light,
            bool use4x4,
            bool horizontalGrad)
        {
            int xMin = Mathf.Max(0, rx);
            int yMin = Mathf.Max(0, ry);
            int xMax = Mathf.Min(w, rx + rw);
            int yMax = Mathf.Min(h, ry + rh);

            for (int y = yMin; y < yMax; y++)
            {
                for (int x = xMin; x < xMax; x++)
                {
                    float t = horizontalGrad
                        ? (rw > 1 ? (float)(x - rx) / (rw - 1) : 0.5f)
                        : (rh > 1 ? (float)(y - ry) / (rh - 1) : 0.5f);
                    px[y * w + x] = PickDitheredColor(dark, light, t, x, y, use4x4);
                }
            }
        }

        private static void DrawFilledCircle(Color32[] px, int w, int h, float cx, float cy, float radius, Color32 color)
        {
            float rSq = radius * radius;
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(cx + radius));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(cy + radius));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    if (dx * dx + dy * dy <= rSq)
                    {
                        px[y * w + x] = color;
                    }
                }
            }
        }

        private static void DrawFilledTriangle(Color32[] px, int w, int h, Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    if (IsPointInTriangle(p, a, b, c))
                    {
                        px[y * w + x] = color;
                    }
                }
            }
        }

        private static bool IsPointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(p, a, b);
            float d2 = Cross(p, b, c);
            float d3 = Cross(p, c, a);
            bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
            bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
            return !(hasNeg && hasPos);
        }

        private static float Cross(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
        }

        private static void DrawPixelLine(Color32[] px, int w, int h, int x0, int y0, int x1, int y1, Color32 color)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (steps == 0)
            {
                if (x0 >= 0 && x0 < w && y0 >= 0 && y0 < h)
                {
                    px[y0 * w + x0] = color;
                }
                return;
            }

            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                int pxCoord = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                int pyCoord = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                if (pxCoord >= 0 && pxCoord < w && pyCoord >= 0 && pyCoord < h)
                {
                    px[pyCoord * w + pxCoord] = color;
                }
            }
        }

        private static void DrawBorder1px(Color32[] px, int w, int h, Color32 color)
        {
            for (int x = 0; x < w; x++)
            {
                px[x] = color;
                px[(h - 1) * w + x] = color;
            }
            for (int y = 0; y < h; y++)
            {
                px[y * w] = color;
                px[y * w + (w - 1)] = color;
            }
        }

        private static void PaintSoftEllipse(float[] mask, int w, int h, float cx, float cy, float rx, float ry, float strength)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / Mathf.Max(0.1f, rx);
                    float ny = (y - cy) / Mathf.Max(0.1f, ry);
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    if (d < 1.15f)
                    {
                        float val = Mathf.Clamp01((1.15f - d) / 0.55f) * strength;
                        if (val > mask[y * w + x])
                        {
                            mask[y * w + x] = val;
                        }
                    }
                }
            }
        }

        private static void ApplySelectiveOutline(Color32[] px, int w, int h, Color32 outlineColor)
        {
            Color32[] copy = new Color32[px.Length];
            Array.Copy(px, copy, px.Length);

            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (copy[y * w + x].a != 0)
                    {
                        continue;
                    }

                    bool touchesOpaque = false;
                    for (int n = 0; n < 4; n++)
                    {
                        int nx = x + dx[n];
                        int ny = y + dy[n];
                        if (nx >= 0 && nx < w && ny >= 0 && ny < h && copy[ny * w + nx].a > 128)
                        {
                            touchesOpaque = true;
                            break;
                        }
                    }

                    if (touchesOpaque)
                    {
                        px[y * w + x] = outlineColor;
                    }
                }
            }
        }

        private static Sprite SaveAndImportPixelArtSprite(
            Color32[] pixels,
            int width,
            int height,
            string fileName,
            float pixelsPerUnit,
            TextureWrapMode wrapMode,
            Vector4? border = null)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();

            byte[] pngBytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string assetPath = $"{ArtSpritesFolder}/{fileName}";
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

                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteMode = (int)SpriteImportMode.Single;
                settings.spritePixelsPerUnit = pixelsPerUnit;
                if (border.HasValue)
                {
                    settings.spriteBorder = border.Value;
                }
                importer.SetTextureSettings(settings);

                if (border.HasValue)
                {
                    importer.spriteBorder = border.Value;
                }
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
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

        #endregion
    }
}
