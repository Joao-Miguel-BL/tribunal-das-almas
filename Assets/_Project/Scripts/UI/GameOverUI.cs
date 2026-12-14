using System;
using TMPro;
using TribunalDasAlmas.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace TribunalDasAlmas.UI
{
    /// <summary>
    /// Dados exibidos na tela de Demissão (Game Over) por insolvência contábil no Setor 7.
    /// </summary>
    [Serializable]
    public struct GameOverStats
    {
        public int dayReached;
        public int maxDays;
        public int totalSoulsProcessed;
        public int totalCorrectVerdicts;
        public int currentCredits;
        public int dayFinesTotal;
        public int dailyTax;
        public int dayErrors;
        public int kaelStrikes;
        public bool isInsolvency;
        public string dismissalReason;
    }

    /// <summary>
    /// Tela oficial de Game Over ("DEMISSÃO SUMÁRIA — AUTO DE EXPURGO FUNCIONAL")
    /// em estilo arquivo selado Carmim (#9E2A2B) sobre #1C2026.
    /// </summary>
    public class GameOverUI : MonoBehaviour
    {
        private static readonly Color ColorBackdrop = new Color(0.03f, 0.02f, 0.03f, 0.93f);
        private static readonly Color ColorVoidBg = new Color32(0x1C, 0x20, 0x26, 0xFF);      // #1C2026
        private static readonly Color ColorCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);     // #9E2A2B
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);  // #DFD5C0
        private static readonly Color ColorGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);        // #D4AF37
        private static readonly Color ColorOlive = new Color32(0x4A, 0x54, 0x48, 0xFF);       // #4A5448
        private static readonly Color ColorSteel = new Color32(0x34, 0x3C, 0x47, 0xFF);       // #343C47

        [Header("Referências (Opcional)")]
        [SerializeField] private TMP_FontAsset customFontAsset;
        [SerializeField] private Sprite gameOverBackgroundSprite;

        private Canvas _canvas;
        private GameObject _root;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _narrativeText;
        private TextMeshProUGUI _statsText;

        private Action _onRestartDayCallback;
        private Action _onReturnToMenuCallback;

        public static bool IsGameOverOpen { get; private set; }
        public bool IsOpen => _root != null && _root.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsGameOverOpen = false;
        }

        private void Awake()
        {
            BuildCanvas();
            HideGameOver();
        }

        private void OnDisable()
        {
            HideGameOver();
        }

        private void OnDestroy()
        {
            IsGameOverOpen = false;
        }

        /// <summary>
        /// Exibe a tela de Demissão Sumária com estatísticas da tentativa e ações de recuperação.
        /// </summary>
        public void ShowGameOver(GameOverStats stats, Action onRestartDay, Action onReturnToMenu)
        {
            BuildCanvas();
            EnsureEventSystem();

            _onRestartDayCallback = onRestartDay;
            _onReturnToMenuCallback = onReturnToMenu;

            int maxDays = stats.maxDays > 0 ? stats.maxDays : Act1UpgradeCatalog.MaxAct1Days;
            int dayReached = Mathf.Clamp(stats.dayReached, 1, maxDays);
            string reasonLine = string.IsNullOrWhiteSpace(stats.dismissalReason)
                ? string.Empty
                : $"\n\n<color=#FF9E9E><b>Motivo Imediato:</b> {stats.dismissalReason}</color>";

            if (_titleText != null)
            {
                _titleText.text = stats.isInsolvency
                    ? "DEMISSÃO POR INSOLVÊNCIA — DÉFICIT NO SETOR 7"
                    : "DEMISSÃO SUMÁRIA — AUTO DE EXPURGO FUNCIONAL";
            }

            _narrativeText.text =
                "<b>PARECER FINAL DO INSPETOR KAEL (CONFORMIDADE 07-K):</b>\n\n" +
                (stats.isInsolvency
                    ? $"\"Auditor 404, suas multas de glosa (-{stats.dayFinesTotal} CR) consumiram suas reservas e você não cobriu a Taxa Diária de {stats.dailyTax} CR. A Diretoria não sustenta funcionários deficitários. Sua matrícula foi encerrada.\""
                    : "\"Auditor 404, você falhou reiteradamente em cumprir as diretrizes do Setor de Triagem 7. Seu contrato foi revogado com efeito imediato.\"") +
                reasonLine;

            _statsText.text =
                "<b>REGISTRO DA TENTATIVA</b>\n" +
                "──────────────────────────────\n" +
                $"• <b>Dia Alcançado:</b> Dia {dayReached} de {maxDays}\n" +
                $"• <b>Almas Julgadas:</b> {stats.totalSoulsProcessed}\n" +
                $"• <b>Acertos:</b> {stats.totalCorrectVerdicts}\n" +
                $"• <b>Glosas no Turno:</b> {stats.dayErrors} (-{stats.dayFinesTotal} CR)\n" +
                $"• <b>Saldo Pós-Taxa:</b> {stats.currentCredits} CR";

            _root.SetActive(true);
            IsGameOverOpen = true;
            AudioManager.Instance?.PlayKaelInfraction();
            AudioManager.Instance?.PlayEndingDarkMusic();
        }

        /// <summary>
        /// Oculta a tela de Game Over.
        /// </summary>
        public void HideGameOver()
        {
            if (_root != null)
            {
                _root.SetActive(false);
            }

            IsGameOverOpen = false;
        }

        private void OnRestartDayClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            Action callback = _onRestartDayCallback;
            HideGameOver();
            callback?.Invoke();
        }

        private void OnReturnToMenuClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            Action callback = _onReturnToMenuCallback;
            HideGameOver();
            callback?.Invoke();
        }

        private void BuildCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            EnsureEventSystem();

            GameObject canvasObj = new GameObject("UI_GameOverCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 150;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            _root = new GameObject("GameOver_Root");
            _root.transform.SetParent(canvasObj.transform, false);
            RectTransform rootRect = _root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            Image rootBgImg = _root.AddComponent<Image>();

            if (gameOverBackgroundSprite != null)
            {
                rootBgImg.sprite = gameOverBackgroundSprite;
                rootBgImg.preserveAspect = false;
                rootBgImg.color = Color.white;

                // Caixa metálica rebitada na parte inferior da arte (60% superiores preservados!)
                GameObject bottomBox = new GameObject("GameOver_BottomMetallicBox");
                bottomBox.transform.SetParent(_root.transform, false);
                RectTransform bbRect = bottomBox.AddComponent<RectTransform>();
                bbRect.anchorMin = new Vector2(0.035f, 0.045f);
                bbRect.anchorMax = new Vector2(0.965f, 0.36f);
                bbRect.offsetMin = Vector2.zero;
                bbRect.offsetMax = Vector2.zero;

                _titleText = CreateText(
                    "GameOverTitle",
                    bottomBox.transform,
                    new Vector2(0.02f, 0.77f),
                    new Vector2(0.98f, 0.97f),
                    "DEMISSÃO POR INSOLVÊNCIA — DÉFICIT NO SETOR 7",
                    30f,
                    FontStyles.Bold,
                    TextAlignmentOptions.Center,
                    new Color32(0xFF, 0x6B, 0x6B, 0xFF));

                _narrativeText = CreateText(
                    "NarrativeText",
                    bottomBox.transform,
                    new Vector2(0.02f, 0.05f),
                    new Vector2(0.49f, 0.75f),
                    string.Empty,
                    18f,
                    FontStyles.Normal,
                    TextAlignmentOptions.TopLeft,
                    ColorPaperCream);
                _narrativeText.enableAutoSizing = true;
                _narrativeText.fontSizeMin = 14f;
                _narrativeText.fontSizeMax = 19f;

                _statsText = CreateText(
                    "StatsText",
                    bottomBox.transform,
                    new Vector2(0.51f, 0.05f),
                    new Vector2(0.75f, 0.75f),
                    string.Empty,
                    18f,
                    FontStyles.Normal,
                    TextAlignmentOptions.TopLeft,
                    ColorPaperCream);
                _statsText.enableAutoSizing = true;
                _statsText.fontSizeMin = 14f;
                _statsText.fontSizeMax = 19f;

                CreateButton(
                    "Btn_ReiniciarDia",
                    bottomBox.transform,
                    new Vector2(0.77f, 0.42f),
                    new Vector2(0.985f, 0.74f),
                    "REINICIAR DIA ATUAL",
                    ColorOlive,
                    ColorGold,
                    ColorPaperCream,
                    19f,
                    OnRestartDayClicked);

                CreateButton(
                    "Btn_VoltarMenu",
                    bottomBox.transform,
                    new Vector2(0.77f, 0.06f),
                    new Vector2(0.985f, 0.38f),
                    "VOLTAR AO MENU PRINCIPAL",
                    ColorSteel,
                    ColorCrimson,
                    ColorPaperCream,
                    18f,
                    OnReturnToMenuClicked);

                return;
            }

            rootBgImg.color = ColorBackdrop;

            GameObject borderObj = new GameObject("GameOver_Border");
            borderObj.transform.SetParent(_root.transform, false);
            RectTransform borderRect = borderObj.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(1060f, 700f);
            borderObj.AddComponent<Image>().color = ColorCrimson;

            GameObject panelObj = CreateInset("GameOver_Panel", borderObj.transform, 6f, ColorVoidBg);

            // Faixa superior em Carmim (#9E2A2B)
            GameObject headerBar = new GameObject("HeaderBar");
            headerBar.transform.SetParent(panelObj.transform, false);
            RectTransform hRect = headerBar.AddComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 0.80f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.offsetMin = Vector2.zero;
            hRect.offsetMax = Vector2.zero;
            headerBar.AddComponent<Image>().color = ColorCrimson;

            CreateText(
                "StampTag",
                headerBar.transform,
                new Vector2(0.04f, 0.62f),
                new Vector2(0.96f, 0.94f),
                "ARQUIVO SELADO — INSPETOR KAEL (07-K)",
                20f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorPaperCream);

            _titleText = CreateText(
                "GameOverTitle",
                headerBar.transform,
                new Vector2(0.04f, 0.06f),
                new Vector2(0.96f, 0.64f),
                "DEMISSÃO POR INSOLVÊNCIA — DÉFICIT NO SETOR 7",
                32f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Color.white);

            // Coluna esquerda: texto narrativo de Kael
            _narrativeText = CreateText(
                "NarrativeText",
                panelObj.transform,
                new Vector2(0.05f, 0.22f),
                new Vector2(0.58f, 0.75f),
                string.Empty,
                22f,
                FontStyles.Normal,
                TextAlignmentOptions.TopLeft,
                ColorPaperCream);

            // Coluna direita: caixa de estatísticas
            GameObject statsFrame = new GameObject("StatsBox_Frame");
            statsFrame.transform.SetParent(panelObj.transform, false);
            RectTransform sfRect = statsFrame.AddComponent<RectTransform>();
            sfRect.anchorMin = new Vector2(0.61f, 0.24f);
            sfRect.anchorMax = new Vector2(0.95f, 0.75f);
            sfRect.offsetMin = Vector2.zero;
            sfRect.offsetMax = Vector2.zero;
            statsFrame.AddComponent<Image>().color = ColorCrimson;

            GameObject statsBg = CreateInset("StatsBox_Bg", statsFrame.transform, 3f, ColorSteel);
            _statsText = CreateText(
                "StatsText",
                statsBg.transform,
                new Vector2(0.06f, 0.06f),
                new Vector2(0.94f, 0.94f),
                string.Empty,
                21f,
                FontStyles.Normal,
                TextAlignmentOptions.TopLeft,
                ColorPaperCream);

            // 2 Botões inferiores
            CreateButton(
                "Btn_ReiniciarDia",
                panelObj.transform,
                new Vector2(0.06f, 0.05f),
                new Vector2(0.48f, 0.16f),
                "REINICIAR DIA ATUAL",
                ColorOlive,
                ColorGold,
                ColorPaperCream,
                23f,
                OnRestartDayClicked);

            CreateButton(
                "Btn_VoltarMenu",
                panelObj.transform,
                new Vector2(0.52f, 0.05f),
                new Vector2(0.94f, 0.16f),
                "VOLTAR AO MENU PRINCIPAL",
                ColorSteel,
                ColorCrimson,
                ColorPaperCream,
                23f,
                OnReturnToMenuClicked);
        }

        private void CreateButton(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string label,
            Color bgColor,
            Color borderColor,
            Color textColor,
            float fontSize,
            Action onClick)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);
            RectTransform rect = btnObj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            btnObj.AddComponent<Image>().color = borderColor;
            GameObject innerObj = CreateInset("Inner", btnObj.transform, 2f, bgColor);
            Image innerImg = innerObj.GetComponent<Image>();

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = innerImg;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateText(
                "Label",
                innerObj.transform,
                new Vector2(0.04f, 0f),
                new Vector2(0.96f, 1f),
                label,
                fontSize,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                textColor);
        }

        private static GameObject CreateInset(string name, Transform parent, float inset, Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            obj.AddComponent<Image>().color = color;
            return obj;
        }

        private TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string content,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            bool isTitle = name.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0;
            TMP_FontAsset docFont = Act1TypographyRuntime.DocumentFont != null ? Act1TypographyRuntime.DocumentFont : customFontAsset;
            TMP_FontAsset uiFont = Act1TypographyRuntime.UiFont != null ? Act1TypographyRuntime.UiFont : customFontAsset;
            TMP_FontAsset chosen = isTitle
                ? (docFont != null ? docFont : uiFont)
                : (uiFont != null ? uiFont : docFont);

            if (chosen != null)
            {
                tmp.font = chosen;
            }
            else if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }

            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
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
