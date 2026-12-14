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
    /// Os 3 finais distintos avaliados ao encerramento do Dia 5 do Ato I.
    /// </summary>
    public enum Act1EndingType
    {
        SaltoLivre = 1,
        SocioDoAbismo = 2,
        EngrenagemPerfeita = 3
    }

    /// <summary>
    /// Estatísticas finais exibidas na tela de encerramento do Ato I.
    /// </summary>
    [Serializable]
    public struct Act1EndingStats
    {
        public Act1EndingType endingType;
        public int daysCompleted;
        public int maxDays;
        public int totalSoulsProcessed;
        public int totalCorrectVerdicts;
        public int totalWrongVerdicts;
        public int totalFinesPaid;
        public int finalCredits;
        public int lucidityLevel;
        public int bribesAcceptedCount;
        public string dominantStyleLabel;
        public int keepsakesCollected;
    }

    /// <summary>
    /// Tela de Encerramento com os 3 Finais Distintos do Ato I:
    /// 1) O Salto Livre (#D4AF37), 2) Sócio do Abismo (#BB8FCE), 3) A Engrenagem Perfeita (#9E2A2B).
    /// </summary>
    public class EndingScreenUI : MonoBehaviour
    {
        private static readonly Color ColorBackdrop = new Color(0.03f, 0.04f, 0.05f, 0.94f);
        private static readonly Color ColorVoidBg = new Color32(0x1C, 0x20, 0x26, 0xFF);      // #1C2026
        private static readonly Color ColorSteel = new Color32(0x34, 0x3C, 0x47, 0xFF);       // #343C47
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);  // #DFD5C0
        private static readonly Color ColorGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);        // #D4AF37
        private static readonly Color ColorVioletLight = new Color32(0xBB, 0x8F, 0xCE, 0xFF); // #BB8FCE
        private static readonly Color ColorVioletDark = new Color32(0x6C, 0x34, 0x83, 0xFF);  // #6C3483
        private static readonly Color ColorCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);     // #9E2A2B
        private static readonly Color ColorOlive = new Color32(0x4A, 0x54, 0x48, 0xFF);       // #4A5448

        [Header("Referências (Opcional)")]
        [SerializeField] private TMP_FontAsset customFontAsset;
        [SerializeField] private Sprite bgEndingFreedom;
        [SerializeField] private Sprite bgEndingAbyss;
        [SerializeField] private Sprite bgEndingBureaucracy;

        private Canvas _canvas;
        private GameObject _root;
        private Image _rootBgImage;
        private Image _outerBorderImage;
        private Image _badgeBgImage;
        private Image _headerDividerImage;
        private TextMeshProUGUI _badgeText;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _subtitleText;
        private TextMeshProUGUI _epilogueText;
        private TextMeshProUGUI _statsText;

        private Action _onPlayAgainCallback;
        private Action _onReturnToMenuCallback;

        public static bool IsEndingOpen { get; private set; }
        public bool IsOpen => _root != null && _root.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsEndingOpen = false;
        }

        private void Awake()
        {
            BuildCanvas();
            HideEnding();
        }

        private void OnDisable()
        {
            HideEnding();
        }

        private void OnDestroy()
        {
            IsEndingOpen = false;
        }

        /// <summary>
        /// Exibe o desfecho correspondente do Ato I com epílogo e estatísticas completas.
        /// </summary>
        public void ShowEnding(Act1EndingStats stats, Action onPlayAgain, Action onReturnToMenu)
        {
            BuildCanvas();
            EnsureEventSystem();

            _onPlayAgainCallback = onPlayAgain;
            _onReturnToMenuCallback = onReturnToMenu;

            ApplyEndingVisuals(stats.endingType);

            int accuracyPct = stats.totalSoulsProcessed > 0
                ? Mathf.RoundToInt(100f * stats.totalCorrectVerdicts / stats.totalSoulsProcessed)
                : 0;
            int maxDays = stats.maxDays > 0 ? stats.maxDays : Act1UpgradeCatalog.MaxAct1Days;
            int completedDays = stats.daysCompleted > 0 ? Mathf.Clamp(stats.daysCompleted, 1, maxDays) : maxDays;
            string styleLabel = string.IsNullOrWhiteSpace(stats.dominantStyleLabel) ? "NEUTRO" : stats.dominantStyleLabel;

            _statsText.text =
                "<b>RELATÓRIO DA JORNADA — ATO I</b>\n" +
                "──────────────────────────────\n" +
                $"• <b>Dias Concluídos:</b> {completedDays}/{maxDays}\n" +
                $"• <b>Estilo Predominante:</b> {styleLabel}\n" +
                $"• <b>Créditos Finais:</b> {stats.finalCredits} CR\n" +
                $"• <b>Lucidez Alcançada:</b> {stats.lucidityLevel}/2\n" +
                $"• <b>Lembranças na Mesa:</b> {stats.keepsakesCollected}/3\n" +
                $"• <b>Taxa de Acerto:</b> {accuracyPct}% ({stats.totalCorrectVerdicts}/{stats.totalSoulsProcessed})";

            _root.SetActive(true);
            IsEndingOpen = true;

            if (stats.endingType == Act1EndingType.SaltoLivre)
            {
                AudioManager.Instance?.PlayEndingFreedomMusic();
            }
            else
            {
                AudioManager.Instance?.PlayEndingDarkMusic();
            }
        }

        /// <summary>
        /// Oculta a tela de encerramento.
        /// </summary>
        public void HideEnding()
        {
            if (_root != null)
            {
                _root.SetActive(false);
            }

            IsEndingOpen = false;
        }

        private void ApplyEndingVisuals(Act1EndingType endingType)
        {
            Color accent;
            Color badgeBg;
            Color badgeTextColor;
            string badgeLabel;
            string title;
            string subtitle;
            string epilogue;

            switch (endingType)
            {
                case Act1EndingType.SaltoLivre:
                    accent = ColorGold;
                    badgeBg = ColorGold;
                    badgeTextColor = ColorVoidBg;
                    badgeLabel = "FINAL VERDADEIRO — ATO I";
                    title = "QUEBRA DO CICLO";
                    subtitle = "CAMINHO LÚCIDO — GABRIEL LACERDA";
                    epilogue =
                        "Ao reunir os vestígios de 1968, o Dossiê Nº 000 e as testemunhas salvas no guichê, <b>Gabriel Lacerda</b> " +
                        "recusa o novo apagamento de memória imposto pelo Inspetor Kael, estilhaça a engrenagem do Setor 7 e expõe " +
                        "o esquema do Tribunal diante das almas da estação.";
                    break;

                case Act1EndingType.SocioDoAbismo:
                    accent = ColorVioletLight;
                    badgeBg = ColorVioletDark;
                    badgeTextColor = Color.white;
                    badgeLabel = "FINAL CLANDESTINO — ATO I";
                    title = "SÓCIO DO ABISMO";
                    subtitle = "PACTO COM VALTER SOMBRA";
                    epilogue =
                        "A comporta sob a bancada se abre em fumaça violácea. Valter Sombra recolhe os carimbos " +
                        "adulterados e promove Gabriel a operador clandestino nos dutos inferiores — " +
                        "rico em créditos, mas definitivamente refém do submundo.";
                    break;

                default:
                    accent = ColorCrimson;
                    badgeBg = ColorCrimson;
                    badgeTextColor = Color.white;
                    badgeLabel = "FINAL CORPORATIVO — ATO I";
                    title = "ENGRENAGEM ETERNA";
                    subtitle = "CONFORMIDADE ABSOLUTA — ESCRIVÃO MODELO";
                    epilogue =
                        "O Inspetor Kael registra 'Conformidade Exemplar' na ficha do guichê. As últimas " +
                        "lembranças de <b>Gabriel Lacerda</b> são arquivadas sob a luz fluorescente, e o " +
                        "Auditor 404 aceita seu lugar eterno no Setor 7 como o escrivão modelo da máquina burocrática.";
                    break;
            }

            Sprite chosenBg = endingType switch
            {
                Act1EndingType.SaltoLivre => bgEndingFreedom,
                Act1EndingType.SocioDoAbismo => bgEndingAbyss,
                _ => bgEndingBureaucracy
            };

            if (_rootBgImage != null && chosenBg != null)
            {
                _rootBgImage.sprite = chosenBg;
                _rootBgImage.preserveAspect = false;
                _rootBgImage.color = Color.white;
            }

            if (_outerBorderImage != null)
            {
                _outerBorderImage.color = accent;
            }
            if (_headerDividerImage != null)
            {
                _headerDividerImage.color = accent;
            }

            _badgeBgImage.color = badgeBg;
            _badgeText.color = badgeTextColor;
            _badgeText.text = badgeLabel;
            _titleText.color = accent;
            _titleText.text = title;
            _subtitleText.text = subtitle;
            _epilogueText.text = epilogue;
        }

        private void OnPlayAgainClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            Action callback = _onPlayAgainCallback;
            HideEnding();
            callback?.Invoke();
        }

        private void OnReturnToMenuClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            Action callback = _onReturnToMenuCallback;
            HideEnding();
            callback?.Invoke();
        }

        private void BuildCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            EnsureEventSystem();

            GameObject canvasObj = new GameObject("UI_EndingScreenCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 155;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            _root = new GameObject("EndingScreen_Root");
            _root.transform.SetParent(canvasObj.transform, false);
            RectTransform rootRect = _root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            _rootBgImage = _root.AddComponent<Image>();

            if (bgEndingFreedom != null || bgEndingAbyss != null || bgEndingBureaucracy != null)
            {
                _rootBgImage.color = Color.white;

                // Todo o texto e controles acomodados na faixa metálica rebitada inferior (topo 60% ilustrado livre!)
                GameObject bottomBox = new GameObject("Ending_BottomMetallicBox");
                bottomBox.transform.SetParent(_root.transform, false);
                RectTransform bbRect = bottomBox.AddComponent<RectTransform>();
                bbRect.anchorMin = new Vector2(0.035f, 0.045f);
                bbRect.anchorMax = new Vector2(0.965f, 0.365f);
                bbRect.offsetMin = Vector2.zero;
                bbRect.offsetMax = Vector2.zero;

                GameObject badgeObjArt = new GameObject("Ending_Badge");
                badgeObjArt.transform.SetParent(bottomBox.transform, false);
                RectTransform baRect = badgeObjArt.AddComponent<RectTransform>();
                baRect.anchorMin = new Vector2(0.015f, 0.77f);
                baRect.anchorMax = new Vector2(0.24f, 0.95f);
                baRect.offsetMin = Vector2.zero;
                baRect.offsetMax = Vector2.zero;
                _badgeBgImage = badgeObjArt.AddComponent<Image>();
                _badgeBgImage.color = ColorGold;

                _badgeText = CreateText("BadgeLabel", badgeObjArt.transform, Vector2.zero, Vector2.one, "FINAL 1 DE 3 DESBLOQUEADO", 15f, FontStyles.Bold, TextAlignmentOptions.Center, ColorVoidBg);

                _titleText = CreateText("EndingTitle", bottomBox.transform, new Vector2(0.255f, 0.76f), new Vector2(0.62f, 0.96f), "O SALTO LIVRE", 32f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, ColorGold);
                _subtitleText = CreateText("EndingSubtitle", bottomBox.transform, new Vector2(0.63f, 0.76f), new Vector2(0.985f, 0.96f), "FINAL CANÔNICO / HUMANISTA", 18f, FontStyles.Bold, TextAlignmentOptions.MidlineRight, ColorPaperCream);

                _epilogueText = CreateText("EpilogueText", bottomBox.transform, new Vector2(0.015f, 0.04f), new Vector2(0.49f, 0.72f), string.Empty, 18f, FontStyles.Normal, TextAlignmentOptions.TopLeft, ColorPaperCream);
                _epilogueText.enableAutoSizing = true;
                _epilogueText.fontSizeMin = 14f;
                _epilogueText.fontSizeMax = 19f;

                _statsText = CreateText("StatsText", bottomBox.transform, new Vector2(0.505f, 0.04f), new Vector2(0.755f, 0.72f), string.Empty, 17f, FontStyles.Normal, TextAlignmentOptions.TopLeft, ColorPaperCream);
                _statsText.enableAutoSizing = true;
                _statsText.fontSizeMin = 13f;
                _statsText.fontSizeMax = 18f;

                CreateText("ActFooter", bottomBox.transform, new Vector2(0.77f, 0.56f), new Vector2(0.985f, 0.72f), "FIM DO ATO I — A HISTÓRIA CONTINUA NO ATO II", 14f, FontStyles.Bold, TextAlignmentOptions.Center, ColorGold);

                CreateButton(
                    "Btn_JogarNovamente",
                    bottomBox.transform,
                    new Vector2(0.77f, 0.30f),
                    new Vector2(0.985f, 0.54f),
                    "JOGAR NOVAMENTE\n(BUSCAR OUTRO FINAL)",
                    ColorOlive,
                    ColorGold,
                    ColorPaperCream,
                    15f,
                    OnPlayAgainClicked);

                CreateButton(
                    "Btn_MenuPrincipal",
                    bottomBox.transform,
                    new Vector2(0.77f, 0.05f),
                    new Vector2(0.985f, 0.27f),
                    "MENU PRINCIPAL",
                    ColorSteel,
                    ColorGold,
                    ColorPaperCream,
                    18f,
                    OnReturnToMenuClicked);

                return;
            }

            _rootBgImage.color = ColorBackdrop;

            GameObject borderObj = new GameObject("Ending_Border");
            borderObj.transform.SetParent(_root.transform, false);
            RectTransform borderRect = borderObj.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(1260f, 780f);
            _outerBorderImage = borderObj.AddComponent<Image>();
            _outerBorderImage.color = ColorGold;

            GameObject panelObj = CreateInset("Ending_Panel", borderObj.transform, 5f, ColorVoidBg);

            // Badge superior "FINAL X DE 3 DESBLOQUEADO"
            GameObject badgeObj = new GameObject("Ending_Badge");
            badgeObj.transform.SetParent(panelObj.transform, false);
            RectTransform badgeRect = badgeObj.AddComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0.28f, 0.89f);
            badgeRect.anchorMax = new Vector2(0.72f, 0.96f);
            badgeRect.offsetMin = Vector2.zero;
            badgeRect.offsetMax = Vector2.zero;
            _badgeBgImage = badgeObj.AddComponent<Image>();
            _badgeBgImage.color = ColorGold;

            _badgeText = CreateText(
                "BadgeLabel",
                badgeObj.transform,
                Vector2.zero,
                Vector2.one,
                "FINAL 1 DE 3 DESBLOQUEADO",
                22f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorVoidBg);

            _titleText = CreateText(
                "EndingTitle",
                panelObj.transform,
                new Vector2(0.06f, 0.77f),
                new Vector2(0.94f, 0.88f),
                "O SALTO LIVRE",
                48f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorGold);

            _subtitleText = CreateText(
                "EndingSubtitle",
                panelObj.transform,
                new Vector2(0.10f, 0.71f),
                new Vector2(0.90f, 0.77f),
                "FINAL CANÔNICO / HUMANISTA",
                22f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorPaperCream);

            GameObject divider = new GameObject("HeaderDivider");
            divider.transform.SetParent(panelObj.transform, false);
            RectTransform divRect = divider.AddComponent<RectTransform>();
            divRect.anchorMin = new Vector2(0.08f, 0.695f);
            divRect.anchorMax = new Vector2(0.92f, 0.703f);
            divRect.offsetMin = Vector2.zero;
            divRect.offsetMax = Vector2.zero;
            _headerDividerImage = divider.AddComponent<Image>();
            _headerDividerImage.color = ColorGold;
            _headerDividerImage.raycastTarget = false;

            // Epílogo à esquerda
            _epilogueText = CreateText(
                "EpilogueText",
                panelObj.transform,
                new Vector2(0.06f, 0.25f),
                new Vector2(0.57f, 0.66f),
                string.Empty,
                24f,
                FontStyles.Normal,
                TextAlignmentOptions.TopLeft,
                ColorPaperCream);

            // Tabela de estatísticas à direita
            GameObject statsFrame = new GameObject("StatsTable_Frame");
            statsFrame.transform.SetParent(panelObj.transform, false);
            RectTransform sfRect = statsFrame.AddComponent<RectTransform>();
            sfRect.anchorMin = new Vector2(0.60f, 0.26f);
            sfRect.anchorMax = new Vector2(0.94f, 0.66f);
            sfRect.offsetMin = Vector2.zero;
            sfRect.offsetMax = Vector2.zero;
            statsFrame.AddComponent<Image>().color = ColorSteel;

            GameObject statsBg = CreateInset("StatsTable_Bg", statsFrame.transform, 3f, new Color32(0x16, 0x1A, 0x20, 0xFF));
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

            // Rodapé obrigatório
            CreateText(
                "ActFooter",
                panelObj.transform,
                new Vector2(0.06f, 0.16f),
                new Vector2(0.94f, 0.23f),
                "FIM DO ATO I — A HISTÓRIA CONTINUA NO ATO II",
                22f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorGold);

            // 2 Botões finais
            CreateButton(
                "Btn_JogarNovamente",
                panelObj.transform,
                new Vector2(0.08f, 0.04f),
                new Vector2(0.56f, 0.14f),
                "JOGAR NOVAMENTE (BUSCAR OUTRO FINAL)",
                ColorOlive,
                ColorGold,
                ColorPaperCream,
                22f,
                OnPlayAgainClicked);

            CreateButton(
                "Btn_MenuPrincipal",
                panelObj.transform,
                new Vector2(0.60f, 0.04f),
                new Vector2(0.92f, 0.14f),
                "MENU PRINCIPAL",
                ColorSteel,
                ColorGold,
                ColorPaperCream,
                22f,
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
                new Vector2(0.03f, 0f),
                new Vector2(0.97f, 1f),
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
