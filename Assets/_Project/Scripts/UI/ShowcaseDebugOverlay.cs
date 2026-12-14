using System;
using TMPro;
using TribunalDasAlmas.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace TribunalDasAlmas.UI
{
    /// <summary>
    /// Painel oculto de demonstração ao vivo para a Mostra ("MODO MOSTRA").
    /// Inicia 100% invisível e só abre/fecha via atalho Ctrl + Shift + D.
    /// </summary>
    public class ShowcaseDebugOverlay : MonoBehaviour
    {
        private static readonly Color ColorPanelBg = new Color(0.08f, 0.10f, 0.12f, 0.94f);
        private static readonly Color ColorGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);
        private static readonly Color ColorOlive = new Color32(0x4A, 0x54, 0x48, 0xFF);
        private static readonly Color ColorSteel = new Color32(0x34, 0x3C, 0x47, 0xFF);
        private static readonly Color ColorCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);
        private static readonly Color ColorCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);

        [Header("Referências (Bloco 7C)")]
        [SerializeField] private Act1ShiftManager shiftManager;
        [SerializeField] private TMP_FontAsset uiFontAsset;

        private Canvas _canvas;
        private GameObject _panelRoot;
        private TextMeshProUGUI _statusText;
        private bool _isVisible;

        private void Awake()
        {
            ResolveDependencies();
            BuildOverlayCanvas();
            SetPanelVisible(false);
        }

        private void Update()
        {
            if (WasToggleShortcutPressed())
            {
                SetPanelVisible(!_isVisible);
            }

            if (_isVisible)
            {
                RefreshStatusLine();
            }
        }

        private void SetPanelVisible(bool visible)
        {
            _isVisible = visible;
            if (_panelRoot != null)
            {
                _panelRoot.SetActive(visible);
            }

            if (visible)
            {
                EnsureEventSystem();
                RefreshStatusLine();
            }
        }

        private void RefreshStatusLine()
        {
            if (_statusText == null)
            {
                return;
            }

            ResolveDependencies();
            if (shiftManager == null)
            {
                _statusText.text = "ShiftManager ausente";
                return;
            }

            _statusText.text =
                $"Dia {shiftManager.CurrentDay}/5 | {shiftManager.TotalCredits} CR | " +
                $"Postura: {shiftManager.CurrentStanceLabel} | Lembranças: {shiftManager.KeepsakesCount}/3";
        }

        private void BuildOverlayCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            GameObject canvasObj = new GameObject("UI_ShowcaseDebugCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 220;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("ShowcaseDebug_PanelBorder");
            _panelRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform borderRect = _panelRoot.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.01f, 0.30f);
            borderRect.anchorMax = new Vector2(0.24f, 0.87f);
            borderRect.offsetMin = Vector2.zero;
            borderRect.offsetMax = Vector2.zero;
            _panelRoot.AddComponent<Image>().color = ColorGold;

            GameObject innerObj = new GameObject("Inner");
            innerObj.transform.SetParent(_panelRoot.transform, false);
            RectTransform innerRect = innerObj.AddComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(3f, 3f);
            innerRect.offsetMax = new Vector2(-3f, -3f);
            innerObj.AddComponent<Image>().color = ColorPanelBg;

            CreateText(
                "Header",
                innerObj.transform,
                new Vector2(0.04f, 0.90f),
                new Vector2(0.96f, 0.98f),
                "MODO MOSTRA [Ctrl+Shift+D]",
                18f,
                ColorGold);

            // Linha de Pulo de Dias 1..5
            for (int d = 1; d <= 5; d++)
            {
                int dayTarget = d;
                float xMin = 0.04f + (d - 1) * 0.186f;
                float xMax = xMin + 0.172f;
                CreateBtn(
                    $"Btn_Day{d}",
                    innerObj.transform,
                    new Vector2(xMin, 0.78f),
                    new Vector2(xMax, 0.88f),
                    $"Dia {d}",
                    ColorSteel,
                    () =>
                    {
                        ResolveDependencies();
                        shiftManager?.ShowcaseJumpToDay(dayTarget);
                        RefreshStatusLine();
                    });
            }

            // +50 CR
            CreateBtn(
                "Btn_AddCredits",
                innerObj.transform,
                new Vector2(0.04f, 0.65f),
                new Vector2(0.96f, 0.75f),
                "+50 CR (Créditos para Loja)",
                ColorOlive,
                () =>
                {
                    ResolveDependencies();
                    shiftManager?.ShowcaseAddCredits(50);
                    RefreshStatusLine();
                });

            // Forçar Alinhamento
            CreateBtn(
                "Btn_ForceLucid",
                innerObj.transform,
                new Vector2(0.04f, 0.52f),
                new Vector2(0.49f, 0.62f),
                "Forçar Lúcido",
                ColorOlive,
                () =>
                {
                    ResolveDependencies();
                    shiftManager?.ShowcaseForceAlignment(AlignmentStance.Lucido);
                    RefreshStatusLine();
                });

            CreateBtn(
                "Btn_ForceCorporate",
                innerObj.transform,
                new Vector2(0.51f, 0.52f),
                new Vector2(0.96f, 0.62f),
                "Forçar Corporativo",
                ColorSteel,
                () =>
                {
                    ResolveDependencies();
                    shiftManager?.ShowcaseForceAlignment(AlignmentStance.Corporativo);
                    RefreshStatusLine();
                });

            // Finais Diretos
            CreateBtn(
                "Btn_EndTrue",
                innerObj.transform,
                new Vector2(0.04f, 0.39f),
                new Vector2(0.96f, 0.49f),
                "Ver Final Verdadeiro (Quebra do Ciclo)",
                ColorOlive,
                () =>
                {
                    ResolveDependencies();
                    SetPanelVisible(false);
                    shiftManager?.ShowcaseTriggerEnding(0);
                });

            CreateBtn(
                "Btn_EndCorp",
                innerObj.transform,
                new Vector2(0.04f, 0.27f),
                new Vector2(0.96f, 0.37f),
                "Ver Final Corporativo (Engrenagem)",
                ColorSteel,
                () =>
                {
                    ResolveDependencies();
                    SetPanelVisible(false);
                    shiftManager?.ShowcaseTriggerEnding(1);
                });

            CreateBtn(
                "Btn_EndBad",
                innerObj.transform,
                new Vector2(0.04f, 0.15f),
                new Vector2(0.96f, 0.25f),
                "Ver Final Ruim (Insolvência)",
                ColorCrimson,
                () =>
                {
                    ResolveDependencies();
                    SetPanelVisible(false);
                    shiftManager?.ShowcaseTriggerEnding(2);
                });

            _statusText = CreateText(
                "StatusFooter",
                innerObj.transform,
                new Vector2(0.04f, 0.02f),
                new Vector2(0.96f, 0.13f),
                string.Empty,
                14f,
                ColorCream);
        }

        private void CreateBtn(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, string label, Color bg, Action onClick)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);
            RectTransform rect = btnObj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image img = btnObj.AddComponent<Image>();
            img.color = bg;

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateText("Label", btnObj.transform, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.96f), label, 15f, Color.white);
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, string content, float fontSize, Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset uiFont = uiFontAsset != null ? uiFontAsset : Act1TypographyRuntime.UiFont;
            if (uiFont != null)
            {
                tmp.font = uiFont;
            }
            else if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }

            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 10f;
            tmp.fontSizeMax = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void ResolveDependencies()
        {
            if (shiftManager == null)
            {
                shiftManager = FindFirstObjectByType<Act1ShiftManager>();
            }
        }

        private static bool WasToggleShortcutPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return false;
            }

            bool ctrlHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
            bool shiftHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            return ctrlHeld && shiftHeld && kb.dKey.wasPressedThisFrame;
#else
            bool ctrlHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            return ctrlHeld && shiftHeld && Input.GetKeyDown(KeyCode.D);
#endif
        }

        private static void EnsureEventSystem()
        {
            EventSystem current = EventSystem.current != null
                ? EventSystem.current
                : FindFirstObjectByType<EventSystem>();

            if (current == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                current = esObj.AddComponent<EventSystem>();
            }

#if ENABLE_INPUT_SYSTEM
            if (current.GetComponent<InputSystemUIInputModule>() == null)
            {
                StandaloneInputModule legacy = current.GetComponent<StandaloneInputModule>();
                if (legacy != null)
                {
                    Destroy(legacy);
                }

                current.gameObject.AddComponent<InputSystemUIInputModule>();
            }
#else
            if (current.GetComponent<StandaloneInputModule>() == null)
            {
                current.gameObject.AddComponent<StandaloneInputModule>();
            }
#endif
        }
    }
}
