using System.Collections;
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
    /// Controla os Interlúdios Narrativos obrigatórios entre os dias do Ato I ("UI_LoreInterlude"),
    /// revelando progressivamente a identidade e o passado de Gabriel Lacerda nos Dias 3, 4 e 5.
    /// </summary>
    public class Act1NarrativeBeatsController : MonoBehaviour
    {
        private static readonly Color ColorBackdrop = new Color(0.067f, 0.078f, 0.098f, 0.95f); // #111419
        private static readonly Color ColorBorderMahogany = new Color32(0x2E, 0x23, 0x1E, 0xFF); // #2E231E
        private static readonly Color ColorPaperCream = new Color32(0xDF, 0xD5, 0xC0, 0xFF);   // #DFD5C0
        private static readonly Color ColorInkDark = new Color32(0x1C, 0x20, 0x26, 0xFF);      // #1C2026
        private static readonly Color ColorGold = new Color32(0xD4, 0xAF, 0x37, 0xFF);         // #D4AF37
        private static readonly Color ColorCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);      // #9E2A2B
        private static readonly Color ColorOlive = new Color32(0x4A, 0x54, 0x48, 0xFF);        // #4A5448

        [Header("Tipografia (Bloco 7C)")]
        [SerializeField] private TMP_FontAsset documentFontAsset;
        [SerializeField] private TMP_FontAsset uiFontAsset;

        private Canvas _canvas;
        private GameObject _root;
        private Image _sealImage;
        private TextMeshProUGUI _sealText;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _bodyText;
        private TextMeshProUGUI _buttonText;
        private Button _continueButton;

        private bool _awaitingContinue;

        public static bool IsInterludeOpen { get; private set; }
        public bool IsOpen => _root != null && _root.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsInterludeOpen = false;
        }

        private void Awake()
        {
            BuildCanvas();
            HideImmediate();
        }

        private void OnDisable()
        {
            HideImmediate();
        }

        private void OnDestroy()
        {
            if (IsInterludeOpen)
            {
                IsInterludeOpen = false;
            }
        }

        /// <summary>
        /// Exibe o interlúdio dramático correspondente à transição entre <paramref name="completedDay"/> e <paramref name="nextDay"/>,
        /// aguardando clique em CONTINUAR (ou Espaço/Enter) antes de liberar o dia seguinte.
        /// </summary>
        public IEnumerator ShowTransitionInterludeIfNeededRoutine(int completedDay, int nextDay)
        {
            if (!TryGetInterludeBeat(completedDay, nextDay, out string sealLabel, out Color sealColor, out string title, out string body))
            {
                yield break;
            }

            BuildCanvas();
            EnsureEventSystem();

            if (_sealImage != null)
            {
                _sealImage.color = sealColor;
            }

            if (_sealText != null)
            {
                _sealText.text = sealLabel;
                _sealText.color = sealColor == ColorGold ? ColorInkDark : Color.white;
            }

            if (_titleText != null)
            {
                _titleText.text = title;
            }

            if (_bodyText != null)
            {
                _bodyText.text = body;
            }

            if (_buttonText != null)
            {
                _buttonText.text = "CONTINUAR";
            }

            _awaitingContinue = true;
            IsInterludeOpen = true;
            _root.SetActive(true);
            AudioManager.Instance?.PlayPaperPickup();

            // Breve trava de segurança para não consumir o clique que assinou o Balancete
            yield return new WaitForSecondsRealtime(0.35f);

            while (_awaitingContinue)
            {
                if (WasSkipOrContinueKeyPressed())
                {
                    AudioManager.Instance?.PlayUIClick();
                    _awaitingContinue = false;
                    break;
                }
                yield return null;
            }

            HideImmediate();
        }

        public void HideImmediate()
        {
            _awaitingContinue = false;
            IsInterludeOpen = false;

            if (_root != null)
            {
                _root.SetActive(false);
            }
        }

        private void OnContinueClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            _awaitingContinue = false;
        }

        private static bool TryGetInterludeBeat(
            int completedDay,
            int nextDay,
            out string sealLabel,
            out Color sealColor,
            out string title,
            out string body)
        {
            if (completedDay == 2 && nextDay == 3)
            {
                sealLabel = "REVELAÇÃO I — OBJETO ENCONTRADO SOB O MATA-BORRÃO";
                sealColor = ColorGold;
                title = "GABRIEL LACERDA — SETOR 7";
                body =
                    "Ao organizar os papéis no fim do turno, sua mão toca algo metálico preso sob a borda do mata-borrão verde.\n\n" +
                    "É um crachá funcional parcialmente chamuscado pelo fogo de 1968. No verso, apesar da fuligem, o nome gravado a punção não deixa dúvida:\n\n" +
                    "<b>MATRÍCULA ANTERIOR: GABRIEL LACERDA — ESCRIVÃO DO SETOR 7</b>\n\n" +
                    "O escrivão \"desaparecido\" de quem todos falam nos corredores nunca fugiu do Limbo. Era você — antes do Tribunal apagar sua memória e devolvê-lo a esta cadeira como Auditor 404.";
                return true;
            }

            if (completedDay == 3 && nextDay == 4)
            {
                sealLabel = "REVELAÇÃO II — MEMORANDO INTERNO RASGADO";
                sealColor = ColorCrimson;
                title = "A FRAUDE DO LIVRO-RAZÃO";
                body =
                    "Preso ao forro da gaveta de carimbos, você encontra meio memorando administrativo assinado pela cúpula do Setor 7 em dezembro de 1968:\n\n" +
                    "<i>\"...as diretrizes rígidas do Livro-Razão não servem para medir virtude alguma. Use infrações técnicas para encaminhar testemunhas inconvenientes do incêndio direto ao EXPURGO antes que falem no Interfone.\"</i>\n\n" +
                    "Na saída do guichê, o Inspetor Kael observa sua pausa em silêncio e ajusta os óculos brancos:\n" +
                    "<b>\"Notei sua hesitação hoje, 404. Não confunda piedade com trabalho.\"</b>";
                return true;
            }

            if (completedDay == 4 && nextDay == 5)
            {
                sealLabel = "REVELAÇÃO III — ARQUIVO CONFIDENCIAL Nº 000";
                sealColor = ColorCrimson;
                title = "DOSSIÊ Nº 000: GABRIEL LACERDA";
                body =
                    "Antes do último expediente, uma pasta parda sem fotografia surge sozinha sobre o tampo da bancada. A capa traz apenas o número <b>000</b>.\n\n" +
                    "Dentro dela está o seu próprio registro completo: antes de ocupar esta cadeira, <b>Gabriel Lacerda</b> tentou denunciar as fraudes e o incêndio criminoso do Setor 7. Como punição, foi condenado a operar a própria máquina burocrática sem lembrar de quem era.\n\n" +
                    "Hoje é o último turno do ciclo. A escolha final está em suas mãos.";
                return true;
            }

            sealLabel = string.Empty;
            sealColor = ColorGold;
            title = string.Empty;
            body = string.Empty;
            return false;
        }

        private void BuildCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            EnsureEventSystem();

            GameObject canvasObj = new GameObject("UI_LoreInterludeCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 125;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            _root = new GameObject("LoreInterlude_Backdrop");
            _root.transform.SetParent(canvasObj.transform, false);
            RectTransform rootRect = _root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            _root.AddComponent<Image>().color = ColorBackdrop;

            // Moldura em Mogno (#2E231E)
            GameObject borderObj = new GameObject("LoreInterlude_Border");
            borderObj.transform.SetParent(_root.transform, false);
            RectTransform borderRect = borderObj.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(1060f, 670f);
            borderObj.AddComponent<Image>().color = ColorBorderMahogany;

            // Papel envelhecido (#DFD5C0)
            GameObject paperObj = new GameObject("LoreInterlude_Paper");
            paperObj.transform.SetParent(borderObj.transform, false);
            RectTransform paperRect = paperObj.AddComponent<RectTransform>();
            paperRect.anchorMin = Vector2.zero;
            paperRect.anchorMax = Vector2.one;
            paperRect.offsetMin = new Vector2(10f, 10f);
            paperRect.offsetMax = new Vector2(-10f, -10f);
            paperObj.AddComponent<Image>().color = ColorPaperCream;

            // Faixa de selo superior
            GameObject sealObj = new GameObject("LoreInterlude_Seal");
            sealObj.transform.SetParent(paperObj.transform, false);
            RectTransform sealRect = sealObj.AddComponent<RectTransform>();
            sealRect.anchorMin = new Vector2(0.05f, 0.87f);
            sealRect.anchorMax = new Vector2(0.95f, 0.945f);
            sealRect.offsetMin = Vector2.zero;
            sealRect.offsetMax = Vector2.zero;
            _sealImage = sealObj.AddComponent<Image>();
            _sealImage.color = ColorGold;

            _sealText = CreateTmp(
                "SealLabel",
                sealObj.transform,
                Vector2.zero,
                Vector2.one,
                string.Empty,
                20f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorInkDark,
                useDocFont: false);

            // Título em Special Elite
            _titleText = CreateTmp(
                "LoreInterlude_Title",
                paperObj.transform,
                new Vector2(0.06f, 0.74f),
                new Vector2(0.94f, 0.855f),
                string.Empty,
                38f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                ColorInkDark,
                useDocFont: true);

            // Divisor fino
            GameObject divObj = new GameObject("Divider");
            divObj.transform.SetParent(paperObj.transform, false);
            RectTransform divRect = divObj.AddComponent<RectTransform>();
            divRect.anchorMin = new Vector2(0.08f, 0.725f);
            divRect.anchorMax = new Vector2(0.92f, 0.731f);
            divRect.offsetMin = Vector2.zero;
            divRect.offsetMax = Vector2.zero;
            divObj.AddComponent<Image>().color = ColorBorderMahogany;

            // Corpo do texto em Special Elite
            _bodyText = CreateTmp(
                "LoreInterlude_Body",
                paperObj.transform,
                new Vector2(0.07f, 0.17f),
                new Vector2(0.93f, 0.705f),
                string.Empty,
                25f,
                FontStyles.Normal,
                TextAlignmentOptions.TopLeft,
                ColorInkDark,
                useDocFont: true);
            _bodyText.enableAutoSizing = true;
            _bodyText.fontSizeMin = 18f;
            _bodyText.fontSizeMax = 26f;

            // Botão CONTINUAR em Pixelify Sans
            GameObject btnObj = new GameObject("Btn_ContinueLore");
            btnObj.transform.SetParent(paperObj.transform, false);
            RectTransform btnRect = btnObj.AddComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.32f, 0.04f);
            btnRect.anchorMax = new Vector2(0.68f, 0.135f);
            btnRect.offsetMin = Vector2.zero;
            btnRect.offsetMax = Vector2.zero;
            btnObj.AddComponent<Image>().color = ColorGold;

            GameObject btnInner = new GameObject("Inner");
            btnInner.transform.SetParent(btnObj.transform, false);
            RectTransform biRect = btnInner.AddComponent<RectTransform>();
            biRect.anchorMin = Vector2.zero;
            biRect.anchorMax = Vector2.one;
            biRect.offsetMin = new Vector2(3f, 3f);
            biRect.offsetMax = new Vector2(-3f, -3f);
            Image btnImg = btnInner.AddComponent<Image>();
            btnImg.color = ColorOlive;

            _continueButton = btnObj.AddComponent<Button>();
            _continueButton.targetGraphic = btnImg;
            _continueButton.onClick.AddListener(OnContinueClicked);

            _buttonText = CreateTmp(
                "Label",
                btnInner.transform,
                Vector2.zero,
                Vector2.one,
                "CONTINUAR",
                24f,
                FontStyles.Bold,
                TextAlignmentOptions.Center,
                Color.white,
                useDocFont: false);
        }

        private TextMeshProUGUI CreateTmp(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            string content,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            Color color,
            bool useDocFont)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset docFont = documentFontAsset != null ? documentFontAsset : Act1TypographyRuntime.DocumentFont;
            TMP_FontAsset uiFont = uiFontAsset != null ? uiFontAsset : Act1TypographyRuntime.UiFont;
            TMP_FontAsset chosen = useDocFont ? (docFont != null ? docFont : uiFont) : (uiFont != null ? uiFont : docFont);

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

        private static bool WasSkipOrContinueKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
#else
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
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
