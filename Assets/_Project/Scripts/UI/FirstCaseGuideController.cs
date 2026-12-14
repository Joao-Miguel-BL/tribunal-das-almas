using TMPro;
using TribunalDasAlmas.Core;
using TribunalDasAlmas.Mechanics;
using UnityEngine;
using UnityEngine.UI;

namespace TribunalDasAlmas.UI
{
    /// <summary>
    /// Guia visual silencioso exclusivo do 1º caso do Dia 1 (Dona Zulmira):
    /// destaca em sequência: (1) MANUAL [M] -> (2) 3 Carimbos -> (3) Alavanca de Despacho,
    /// desativando-se permanentemente após o despacho da 1ª alma.
    /// </summary>
    public class FirstCaseGuideController : MonoBehaviour
    {
        private static readonly Color ColorAmberGlow = new Color32(0xD4, 0xAF, 0x37, 0xFF);
        private static readonly Color ColorDarkTag = new Color32(0x1C, 0x20, 0x26, 0xEE);

        [Header("Referências (Auto-resolvidas se vazias)")]
        [SerializeField] private Act1ShiftManager shiftManager;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform stampsRackTransform;
        [SerializeField] private Transform dispatchLeverTransform;
        [SerializeField] private TMP_FontAsset uiFontAsset;

        private Canvas _canvas;
        private GameObject _guideRoot;
        private RectTransform _highlightFrameRect;
        private readonly Image[] _borderEdges = new Image[4];
        private RectTransform _tagPillRect;
        private TextMeshProUGUI _tagLabelText;

        private bool _permanentlyCompleted;
        private bool _manualStepCompleted;
        private float _manualStepTimer;

        public bool IsPermanentlyCompleted => _permanentlyCompleted;

        private void Awake()
        {
            ResolveDependencies();
            BuildGuideCanvas();
            SetGuideVisible(false);
        }

        private void Update()
        {
            if (_permanentlyCompleted)
            {
                SetGuideVisible(false);
                return;
            }

            ResolveDependencies();
            if (shiftManager == null ||
                shiftManager.CurrentDay != 1 ||
                shiftManager.CurrentState != DeskState.InspectingCase ||
                shiftManager.SoulsProcessed > 0)
            {
                SetGuideVisible(false);
                return;
            }

            bool modalOpen = MainMenuUI.IsMenuOrTitleCardOpen ||
                             PauseMenuUI.IsPaused ||
                             GameOverUI.IsGameOverOpen ||
                             EndingScreenUI.IsEndingOpen ||
                             KaelBriefingController.IsAnyModalOpen ||
                             EndOfDayLedgerUI.IsLedgerOpen ||
                             IntercomController.IsPanelOpen ||
                             Act1NarrativeBeatsController.IsInterludeOpen;

            // Se o jogador abriu o Manual durante o passo 1, considera passo 1 cumprido
            if (!_manualStepCompleted && AuditorManualUI.IsManualOpen)
            {
                _manualStepCompleted = true;
            }

            if (modalOpen || AuditorManualUI.IsManualOpen)
            {
                SetGuideVisible(false);
                return;
            }

            // Se o jogador já carimbou direto sem abrir o Manual, pula para a Alavanca
            if (shiftManager.HasStampApplied)
            {
                _manualStepCompleted = true;
                ShowWorldTargetStep(dispatchLeverTransform, new Vector2(2.3f, 2.5f), "3. PUXE A ALAVANCA");
                return;
            }

            if (!_manualStepCompleted)
            {
                _manualStepTimer += Time.unscaledDeltaTime;
                if (_manualStepTimer >= 8.0f)
                {
                    _manualStepCompleted = true;
                }
                else
                {
                    ShowViewportHighlight(
                        new Vector2(0.008f, 0.921f),
                        new Vector2(0.169f, 0.986f),
                        "1. ABRA O MANUAL [M]",
                        placeTagBelow: true);
                    return;
                }
            }

            ShowWorldTargetStep(stampsRackTransform, new Vector2(2.6f, 4.9f), "2. CARIMBE A CERTIDÃO");
        }

        public void ResetForNewRun()
        {
            _permanentlyCompleted = false;
            _manualStepCompleted = false;
            _manualStepTimer = 0f;
            SetGuideVisible(false);
        }

        public void DisableGuidePermanently()
        {
            _permanentlyCompleted = true;
            SetGuideVisible(false);
        }

        private void ShowWorldTargetStep(Transform target, Vector2 fallbackWorldSize, string label)
        {
            if (target == null || targetCamera == null)
            {
                SetGuideVisible(false);
                return;
            }

            Bounds worldBounds = ComputeCombinedWorldBounds(target, fallbackWorldSize);
            Vector3 vpMin = targetCamera.WorldToViewportPoint(new Vector3(worldBounds.min.x, worldBounds.min.y, target.position.z));
            Vector3 vpMax = targetCamera.WorldToViewportPoint(new Vector3(worldBounds.max.x, worldBounds.max.y, target.position.z));

            Vector2 minAnchor = new Vector2(Mathf.Clamp(vpMin.x - 0.010f, 0.01f, 0.94f), Mathf.Clamp(vpMin.y - 0.015f, 0.02f, 0.92f));
            Vector2 maxAnchor = new Vector2(Mathf.Clamp(vpMax.x + 0.010f, minAnchor.x + 0.04f, 0.99f), Mathf.Clamp(vpMax.y + 0.015f, minAnchor.y + 0.04f, 0.98f));

            ShowViewportHighlight(minAnchor, maxAnchor, label, placeTagBelow: false);
        }

        private void ShowViewportHighlight(Vector2 anchorMin, Vector2 anchorMax, string label, bool placeTagBelow)
        {
            BuildGuideCanvas();
            SetGuideVisible(true);

            _highlightFrameRect.anchorMin = anchorMin;
            _highlightFrameRect.anchorMax = anchorMax;
            _highlightFrameRect.offsetMin = Vector2.zero;
            _highlightFrameRect.offsetMax = Vector2.zero;

            float pulse = (Mathf.Sin(Time.unscaledTime * 5.5f) + 1f) * 0.5f;
            Color edgeColor = ColorAmberGlow;
            edgeColor.a = Mathf.Lerp(0.45f, 1.0f, pulse);
            for (int i = 0; i < _borderEdges.Length; i++)
            {
                if (_borderEdges[i] != null)
                {
                    _borderEdges[i].color = edgeColor;
                }
            }

            if (_tagPillRect != null)
            {
                float centerX = Mathf.Clamp((anchorMin.x + anchorMax.x) * 0.5f, 0.11f, 0.89f);
                float tagYMin = placeTagBelow ? Mathf.Max(0.02f, anchorMin.y - 0.046f) : Mathf.Min(0.94f, anchorMax.y + 0.008f);
                float tagYMax = tagYMin + 0.038f;
                _tagPillRect.anchorMin = new Vector2(centerX - 0.095f, tagYMin);
                _tagPillRect.anchorMax = new Vector2(centerX + 0.095f, tagYMax);
                _tagPillRect.offsetMin = Vector2.zero;
                _tagPillRect.offsetMax = Vector2.zero;
            }

            if (_tagLabelText != null)
            {
                _tagLabelText.text = label;
            }
        }

        private static Bounds ComputeCombinedWorldBounds(Transform target, Vector2 fallbackSize)
        {
            SpriteRenderer[] renderers = target.GetComponentsInChildren<SpriteRenderer>(false);
            bool hasBounds = false;
            Bounds combined = new Bounds(target.position, Vector3.zero);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].enabled)
                {
                    if (!hasBounds)
                    {
                        combined = renderers[i].bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(renderers[i].bounds);
                    }
                }
            }

            if (!hasBounds)
            {
                combined = new Bounds(target.position, new Vector3(fallbackSize.x, fallbackSize.y, 0.1f));
            }

            return combined;
        }

        private void SetGuideVisible(bool visible)
        {
            if (_guideRoot != null && _guideRoot.activeSelf != visible)
            {
                _guideRoot.SetActive(visible);
            }
        }

        private void BuildGuideCanvas()
        {
            if (_canvas != null)
            {
                return;
            }

            GameObject canvasObj = new GameObject("UI_FirstCaseGuideCanvas");
            canvasObj.transform.SetParent(transform, false);

            _canvas = canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 78;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _guideRoot = new GameObject("FirstCaseGuide_Root");
            _guideRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform rootRect = _guideRoot.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            GameObject frameObj = new GameObject("HighlightFrame");
            frameObj.transform.SetParent(_guideRoot.transform, false);
            _highlightFrameRect = frameObj.AddComponent<RectTransform>();

            // 4 bordas finas sem bloquear clique no interior
            _borderEdges[0] = CreateEdge("Top", frameObj.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero);
            _borderEdges[1] = CreateEdge("Bottom", frameObj.transform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 4f));
            _borderEdges[2] = CreateEdge("Left", frameObj.transform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 0f));
            _borderEdges[3] = CreateEdge("Right", frameObj.transform, new Vector2(1f, 0f), Vector2.one, new Vector2(-4f, 0f), Vector2.zero);

            GameObject pillObj = new GameObject("GuideTagPill");
            pillObj.transform.SetParent(_guideRoot.transform, false);
            _tagPillRect = pillObj.AddComponent<RectTransform>();
            Image pillBorder = pillObj.AddComponent<Image>();
            pillBorder.color = ColorAmberGlow;
            pillBorder.raycastTarget = false;

            GameObject pillInner = new GameObject("Inner");
            pillInner.transform.SetParent(pillObj.transform, false);
            RectTransform piRect = pillInner.AddComponent<RectTransform>();
            piRect.anchorMin = Vector2.zero;
            piRect.anchorMax = Vector2.one;
            piRect.offsetMin = new Vector2(2f, 2f);
            piRect.offsetMax = new Vector2(-2f, -2f);
            Image piImg = pillInner.AddComponent<Image>();
            piImg.color = ColorDarkTag;
            piImg.raycastTarget = false;

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(pillInner.transform, false);
            RectTransform txtRect = txtObj.AddComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(6f, 2f);
            txtRect.offsetMax = new Vector2(-6f, -2f);

            _tagLabelText = txtObj.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset uiFont = uiFontAsset != null ? uiFontAsset : Act1TypographyRuntime.UiFont;
            if (uiFont != null)
            {
                _tagLabelText.font = uiFont;
            }
            else if (_tagLabelText.font == null && TMP_Settings.defaultFontAsset != null)
            {
                _tagLabelText.font = TMP_Settings.defaultFontAsset;
            }

            _tagLabelText.fontSize = 15f;
            _tagLabelText.enableAutoSizing = true;
            _tagLabelText.fontSizeMin = 11f;
            _tagLabelText.fontSizeMax = 16f;
            _tagLabelText.fontStyle = FontStyles.Bold;
            _tagLabelText.alignment = TextAlignmentOptions.Center;
            _tagLabelText.color = ColorAmberGlow;
            _tagLabelText.raycastTarget = false;
        }

        private static Image CreateEdge(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            RectTransform rect = obj.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            Image img = obj.AddComponent<Image>();
            img.color = ColorAmberGlow;
            img.raycastTarget = false;
            return img;
        }

        private void ResolveDependencies()
        {
            if (shiftManager == null)
            {
                shiftManager = FindFirstObjectByType<Act1ShiftManager>();
            }

            if (targetCamera == null)
            {
                targetCamera = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            }

            if (stampsRackTransform == null)
            {
                StampController stamps = FindFirstObjectByType<StampController>();
                if (stamps != null)
                {
                    stampsRackTransform = stamps.transform;
                }
            }

            if (dispatchLeverTransform == null)
            {
                PneumaticLeverController lever = FindFirstObjectByType<PneumaticLeverController>();
                if (lever != null)
                {
                    dispatchLeverTransform = lever.transform;
                }
            }
        }
    }
}
