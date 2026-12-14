using System.Collections;
using TMPro;
using TribunalDasAlmas.Core;
using TribunalDasAlmas.UI;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace TribunalDasAlmas.Mechanics
{
    /// <summary>
    /// Dispara 1 micro-evento rápido (~4–6s) na metade de cada turno nos Dias 2 a 5
    /// sem bloquear a interação do jogador (oscilação de luz, alerta de Kael, estalo do Interfone
    /// e Auditoria Relâmpago).
    /// </summary>
    public class ShiftMicroEventController : MonoBehaviour
    {
        private static readonly Color ColorCrimson = new Color32(0x9E, 0x2A, 0x2B, 0xFF);
        private static readonly Color ColorVoidBg = new Color32(0x1C, 0x20, 0x26, 0xEE);

        [Header("Referências (Bloco 7C)")]
        [SerializeField] private Act1ShiftManager shiftManager;
        [SerializeField] private AlignmentGameplayController alignmentController;
        [SerializeField] private DialogueSubtitleUI subtitleUI;
        [SerializeField] private Light2D globalLight2D;
        [SerializeField] private TMP_FontAsset uiFontAsset;

        private Canvas _hudCanvas;
        private GameObject _flashAuditBadgeObj;
        private Image _flashAuditBorderImg;
        private TextMeshProUGUI _flashAuditText;

        private bool _eventTriggeredThisDay;
        private Coroutine _activeEventCoroutine;

        public bool EventTriggeredThisDay => _eventTriggeredThisDay;

        private void Awake()
        {
            ResolveDependencies();
            BuildAlertCanvas();
            HideFlashAuditBadge();
        }

        private void Update()
        {
            ResolveDependencies();
            if (shiftManager == null || _eventTriggeredThisDay)
            {
                return;
            }

            int day = shiftManager.CurrentDay;
            if (day < 2 || day > 5)
            {
                return;
            }

            if (shiftManager.CurrentState != DeskState.InspectingCase ||
                shiftManager.IsShiftTimeExpired ||
                MainMenuUI.IsMenuOrTitleCardOpen ||
                PauseMenuUI.IsPaused ||
                GameOverUI.IsGameOverOpen ||
                EndingScreenUI.IsEndingOpen ||
                KaelBriefingController.IsAnyModalOpen ||
                EndOfDayLedgerUI.IsLedgerOpen ||
                Act1NarrativeBeatsController.IsInterludeOpen)
            {
                return;
            }

            float effectiveDuration = Mathf.Max(15f, shiftManager.EffectiveShiftDurationSeconds);
            float progress = 1f - (shiftManager.RemainingTime / effectiveDuration);
            float triggerRatio = GetTriggerRatioForDay(day);

            if (progress >= triggerRatio)
            {
                _eventTriggeredThisDay = true;
                TriggerMicroEventForDay(day);
            }
        }

        public void ResetForNewDay(int dayNumber)
        {
            _eventTriggeredThisDay = false;

            if (_activeEventCoroutine != null)
            {
                StopCoroutine(_activeEventCoroutine);
                _activeEventCoroutine = null;
            }

            RestoreBaseLight();
            HideFlashAuditBadge();
        }

        private static float GetTriggerRatioForDay(int day)
        {
            return day switch
            {
                2 => 0.50f,
                3 => 0.45f,
                4 => 0.50f,
                5 => 0.60f, // 40% restantes (~60% decorridos)
                _ => 2.0f
            };
        }

        private void TriggerMicroEventForDay(int day)
        {
            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            if (_activeEventCoroutine != null)
            {
                StopCoroutine(_activeEventCoroutine);
            }

            switch (day)
            {
                case 2:
                    _activeEventCoroutine = StartCoroutine(Day2LightFlickerRoutine());
                    break;
                case 3:
                    _activeEventCoroutine = StartCoroutine(Day3RedactionAuditAlertRoutine());
                    break;
                case 4:
                    _activeEventCoroutine = StartCoroutine(Day4IntercomWhisperRoutine());
                    break;
                case 5:
                    _activeEventCoroutine = StartCoroutine(Day5FlashAuditRoutine());
                    break;
            }
        }

        private IEnumerator Day2LightFlickerRoutine()
        {
            ResolveDependencies();
            AudioManager.Instance?.PlayIntercom();

            if (subtitleUI != null)
            {
                subtitleUI.ShowSubtitle(DialogueSubtitleUI.SpeakerAuditor, "A luz desse setor nunca firma...", 4.5f);
            }

            if (globalLight2D != null)
            {
                float baseIntensity = globalLight2D.intensity;
                Color baseColor = alignmentController != null ? alignmentController.GetLightBaseColor() : globalLight2D.color;

                float[] pattern = { 0.45f, 1.0f, 0.30f, 0.92f, 0.50f, 1.0f, 0.65f, 1.0f };
                float[] waits = { 0.10f, 0.14f, 0.08f, 0.22f, 0.09f, 0.18f, 0.10f, 0.20f };

                for (int i = 0; i < pattern.Length; i++)
                {
                    if (globalLight2D != null)
                    {
                        globalLight2D.intensity = baseIntensity * pattern[i];
                        globalLight2D.color = Color.Lerp(baseColor, new Color(0.75f, 0.84f, 0.90f, 1f), 1f - pattern[i]);
                    }
                    yield return new WaitForSeconds(waits[i]);
                }

                if (globalLight2D != null)
                {
                    globalLight2D.intensity = baseIntensity;
                    globalLight2D.color = baseColor;
                }
            }

            _activeEventCoroutine = null;
        }

        private IEnumerator Day3RedactionAuditAlertRoutine()
        {
            AudioManager.Instance?.PlayShiftBell();
            if (subtitleUI != null)
            {
                subtitleUI.ShowSubtitle(
                    DialogueSubtitleUI.SpeakerKael,
                    "AUDITORIA DE RASURAS EM CURSO: A Diretoria acompanha de perto o dossiê do Dr. Otávio Magalhães.",
                    5.2f);
            }

            yield return new WaitForSeconds(5.2f);
            _activeEventCoroutine = null;
        }

        private IEnumerator Day4IntercomWhisperRoutine()
        {
            AudioManager.Instance?.PlayIntercom();
            if (subtitleUI != null)
            {
                subtitleUI.ShowSubtitle(
                    DialogueSubtitleUI.SpeakerSoul,
                    "...Gabriel... você ainda lembra do seu próprio nome?...",
                    4.8f);
            }

            yield return new WaitForSeconds(4.9f);
            AudioManager.Instance?.PlayIntercom();
            _activeEventCoroutine = null;
        }

        private IEnumerator Day5FlashAuditRoutine()
        {
            BuildAlertCanvas();
            AudioManager.Instance?.PlayKaelInfraction();

            if (subtitleUI != null)
            {
                subtitleUI.ShowSubtitle(
                    DialogueSubtitleUI.SpeakerKael,
                    "AUDITORIA RELÂMPAGO ATIVA: Supervisão direta sobre o Setor 7 até o encerramento do turno.",
                    5.5f);
            }

            if (_flashAuditBadgeObj != null)
            {
                _flashAuditBadgeObj.SetActive(true);
                const float duration = 5.6f;
                float elapsed = 0f;

                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    if (_flashAuditBorderImg != null)
                    {
                        float pulse = (Mathf.Sin(elapsed * 8f) + 1f) * 0.5f;
                        _flashAuditBorderImg.color = Color.Lerp(ColorCrimson, new Color(1f, 0.42f, 0.42f, 1f), pulse);
                    }
                    yield return null;
                }
            }

            HideFlashAuditBadge();
            _activeEventCoroutine = null;
        }

        private void HideFlashAuditBadge()
        {
            if (_flashAuditBadgeObj != null)
            {
                _flashAuditBadgeObj.SetActive(false);
            }
        }

        private void RestoreBaseLight()
        {
            ResolveDependencies();
            if (globalLight2D != null)
            {
                globalLight2D.intensity = 1f;
                if (alignmentController != null)
                {
                    globalLight2D.color = alignmentController.GetLightBaseColor();
                }
            }
        }

        private void BuildAlertCanvas()
        {
            if (_hudCanvas != null)
            {
                return;
            }

            GameObject canvasObj = new GameObject("UI_ShiftMicroEventCanvas");
            canvasObj.transform.SetParent(transform, false);

            _hudCanvas = canvasObj.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 76;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _flashAuditBadgeObj = new GameObject("Badge_FlashAudit");
            _flashAuditBadgeObj.transform.SetParent(canvasObj.transform, false);
            RectTransform rect = _flashAuditBadgeObj.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.35f, 0.925f);
            rect.anchorMax = new Vector2(0.595f, 0.980f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            _flashAuditBorderImg = _flashAuditBadgeObj.AddComponent<Image>();
            _flashAuditBorderImg.color = ColorCrimson;
            _flashAuditBorderImg.raycastTarget = false;

            GameObject inner = new GameObject("Inner");
            inner.transform.SetParent(_flashAuditBadgeObj.transform, false);
            RectTransform inRect = inner.AddComponent<RectTransform>();
            inRect.anchorMin = Vector2.zero;
            inRect.anchorMax = Vector2.one;
            inRect.offsetMin = new Vector2(3f, 3f);
            inRect.offsetMax = new Vector2(-3f, -3f);
            Image bgImg = inner.AddComponent<Image>();
            bgImg.color = ColorVoidBg;
            bgImg.raycastTarget = false;

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(inner.transform, false);
            RectTransform tRect = txtObj.AddComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(8f, 2f);
            tRect.offsetMax = new Vector2(-8f, -2f);

            _flashAuditText = txtObj.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset uiFont = uiFontAsset != null ? uiFontAsset : Act1TypographyRuntime.UiFont;
            if (uiFont != null)
            {
                _flashAuditText.font = uiFont;
            }
            else if (_flashAuditText.font == null && TMP_Settings.defaultFontAsset != null)
            {
                _flashAuditText.font = TMP_Settings.defaultFontAsset;
            }

            _flashAuditText.text = "AUDITORIA RELÂMPAGO ATIVA";
            _flashAuditText.fontSize = 18f;
            _flashAuditText.fontStyle = FontStyles.Bold;
            _flashAuditText.alignment = TextAlignmentOptions.Center;
            _flashAuditText.color = new Color32(0xFF, 0x8A, 0x80, 0xFF);
            _flashAuditText.raycastTarget = false;
        }

        private void ResolveDependencies()
        {
            if (shiftManager == null)
            {
                shiftManager = FindFirstObjectByType<Act1ShiftManager>();
            }

            if (alignmentController == null)
            {
                alignmentController = FindFirstObjectByType<AlignmentGameplayController>();
            }

            if (subtitleUI == null)
            {
                subtitleUI = FindFirstObjectByType<DialogueSubtitleUI>();
            }

            if (globalLight2D == null)
            {
                globalLight2D = FindFirstObjectByType<Light2D>();
            }
        }
    }
}
