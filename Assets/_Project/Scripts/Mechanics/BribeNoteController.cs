using System.Collections;
using TMPro;
using TribunalDasAlmas.Core;
using TribunalDasAlmas.UI;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TribunalDasAlmas.Mechanics
{
    /// <summary>
    /// Mecânica M6 — Bilhete de Suborno de Valter Sombra (Zona E).
    /// Quando o caso ativo possui hasBribeOffer == true (ex.: Dr. Otávio Magalhães no Dia 2),
    /// desliza pela fresta inferior um bilhete escuro (#2E231E, texto #BB8FCE) assinado por "V. Sombra"
    /// oferecendo +25 CR e remoção de 1 advertência de Kael por carimbar REPOUSO ETERNO.
    /// O jogador pode aceitar o acordo, ignorá-lo ou arrastá-lo até a Balança do Pesar (DD-013).
    /// </summary>
    public class BribeNoteController : MonoBehaviour
    {
        private static readonly Color ColorAcceptIdle = new Color32(0x6C, 0x34, 0x83, 0xFF);     // #6C3483
        private static readonly Color ColorAcceptConfirmed = new Color32(0xD4, 0xAF, 0x37, 0xFF);// #D4AF37

        [Header("Referências")]
        [SerializeField] private Act1ShiftManager shiftManager;
        [SerializeField] private DialogueSubtitleUI subtitleUI;
        [SerializeField] private WeighingScaleController weighingScale;
        [SerializeField] private Camera targetCamera;

        [Header("Componentes do Bilhete")]
        [SerializeField] private DraggableDocument noteDraggable;
        [SerializeField] private BoxCollider2D acceptButtonCollider;
        [SerializeField] private SpriteRenderer acceptButtonBg;
        [SerializeField] private TextMeshPro noteBodyText;
        [SerializeField] private TextMeshPro acceptButtonText;

        [Header("Animação de Entrada/Saída (Zona E)")]
        [SerializeField] private Vector3 hiddenPosition = new Vector3(-5.2f, -13.8f, -0.05f);
        [SerializeField] private Vector3 visiblePosition = new Vector3(-5.2f, -7.8f, -0.05f);
        [SerializeField] private float slideDuration = 0.45f;

        private static int s_lastAcceptClickedFrame = -1;

        private Coroutine _slideCoroutine;
        private bool _isActiveForCase;
        private bool _isAccepted;
        private bool _hasTriggeredScaleTaunt;

        public static bool WasAcceptClickedThisFrame => s_lastAcceptClickedFrame == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_lastAcceptClickedFrame = -1;
        }

        private void Awake()
        {
            if (noteDraggable == null)
            {
                noteDraggable = GetComponent<DraggableDocument>();
            }

            if (noteDraggable != null)
            {
                noteDraggable.IsBribeNote = true;
                noteDraggable.IsRelic = false;
            }

            HideNoteImmediate();
        }

        private void OnEnable()
        {
            ResolveDependencies();
            SubscribeEvents();
        }

        private void Start()
        {
            ResolveDependencies();
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void Update()
        {
            if (!_isActiveForCase || _isAccepted)
            {
                return;
            }

            if (MainMenuUI.IsMenuOrTitleCardOpen ||
                PauseMenuUI.IsPaused ||
                GameOverUI.IsGameOverOpen ||
                EndingScreenUI.IsEndingOpen ||
                KaelBriefingController.IsAnyModalOpen ||
                AuditorManualUI.IsManualOpen ||
                IntercomController.IsPanelOpen ||
                EndOfDayLedgerUI.IsLedgerOpen ||
                (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
            {
                return;
            }

            if (!ResolveCameraIfNeeded() || acceptButtonCollider == null)
            {
                return;
            }

            if (!TryReadLeftClick(out Vector2 screenPos))
            {
                return;
            }

            float depth = Mathf.Abs(targetCamera.transform.position.z - acceptButtonCollider.transform.position.z);
            Vector3 worldPos = targetCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, depth));
            Vector2 point2D = new Vector2(worldPos.x, worldPos.y);

            if (acceptButtonCollider.OverlapPoint(point2D))
            {
                AcceptOffer();
            }
        }

        /// <summary>
        /// Recolhe suavemente o bilhete pela fresta inferior ao despachar o caso.
        /// </summary>
        public void HideNote()
        {
            if (!_isActiveForCase && !gameObject.activeSelf)
            {
                return;
            }

            _isActiveForCase = false;
            if (_slideCoroutine != null)
            {
                StopCoroutine(_slideCoroutine);
            }

            if (gameObject.activeInHierarchy)
            {
                _slideCoroutine = StartCoroutine(SlideOutAndHideRoutine());
            }
            else
            {
                HideNoteImmediate();
            }
        }

        public void HideNoteImmediate()
        {
            if (_slideCoroutine != null)
            {
                StopCoroutine(_slideCoroutine);
                _slideCoroutine = null;
            }

            _isActiveForCase = false;
            _isAccepted = false;
            _hasTriggeredScaleTaunt = false;
            transform.position = hiddenPosition;

            if (noteDraggable != null)
            {
                noteDraggable.SetInteractable(false);
                noteDraggable.ResetZoom(instant: true);
            }

            gameObject.SetActive(false);
        }

        private void AcceptOffer()
        {
            if (_isAccepted)
            {
                return;
            }

            s_lastAcceptClickedFrame = Time.frameCount;
            _isAccepted = true;
            AudioManager.Instance?.PlayUIClick();

            if (shiftManager != null)
            {
                shiftManager.AcceptBribeForCurrentCase();
            }

            RefreshButtonVisuals(accepted: true);

            if (subtitleUI != null)
            {
                subtitleUI.ShowSubtitle(
                    DialogueSubtitleUI.SpeakerValterSombra,
                    "Acordo selado, Auditor 404. Carimbe REPOUSO ETERNO para o doutor e eu deposito +25 CR e apago 1 advertência de Kael.");
            }
        }

        private void HandleCaseLoaded(SoulCaseData caseData, int caseIndex)
        {
            if (caseData == null || !caseData.hasBribeOffer)
            {
                HideNoteImmediate();
                return;
            }

            ShowForCase(caseData);
        }

        private void ShowForCase(SoulCaseData caseData)
        {
            if (_slideCoroutine != null)
            {
                StopCoroutine(_slideCoroutine);
            }

            _isActiveForCase = true;
            _isAccepted = false;
            _hasTriggeredScaleTaunt = false;

            if (noteBodyText != null)
            {
                noteBodyText.text =
                    "<b>PROPOSTA CONFIDENCIAL</b>\n" +
                    "Carimbe <b>REPOUSO ETERNO</b>.\n" +
                    "Retorno: <b>+25 CR</b> e <b>-1 Advertência</b>.\n" +
                    "<i>— V. Sombra</i>";
            }

            RefreshButtonVisuals(accepted: false);

            transform.position = hiddenPosition;
            gameObject.SetActive(true);

            if (noteDraggable != null)
            {
                noteDraggable.IsBribeNote = true;
                noteDraggable.SetInteractable(false);
                noteDraggable.ResetZoom(instant: true);
            }

            AudioManager.Instance?.PlayBribeSlide();

            _slideCoroutine = StartCoroutine(SlideInRoutine());
        }

        private void HandleBribeNoteWeighed(DraggableDocument weighedDoc)
        {
            if (!_isActiveForCase || weighedDoc != noteDraggable)
            {
                return;
            }

            if (subtitleUI != null && !_hasTriggeredScaleTaunt)
            {
                _hasTriggeredScaleTaunt = true;
                AudioManager.Instance?.PlayBribeSlide();
                subtitleUI.ShowSubtitle(
                    DialogueSubtitleUI.SpeakerValterSombra,
                    "Pesando meu bilhete na Balança, Auditor? Haha... pragmatismo sempre pesa mais que moralidade. Sem multas pela curiosidade.");
            }
        }

        private IEnumerator SlideInRoutine()
        {
            float duration = Mathf.Max(0.05f, slideDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                transform.position = Vector3.Lerp(hiddenPosition, visiblePosition, t);
                yield return null;
            }

            transform.position = visiblePosition;
            if (noteDraggable != null)
            {
                noteDraggable.SetInteractable(true);
                noteDraggable.BringToFront();
            }

            _slideCoroutine = null;
        }

        private IEnumerator SlideOutAndHideRoutine()
        {
            if (noteDraggable != null)
            {
                noteDraggable.SetInteractable(false);
            }

            Vector3 startPos = transform.position;
            float duration = Mathf.Max(0.05f, slideDuration * 0.75f);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                transform.position = Vector3.Lerp(startPos, hiddenPosition, t);
                yield return null;
            }

            HideNoteImmediate();
        }

        private void RefreshButtonVisuals(bool accepted)
        {
            if (acceptButtonBg != null)
            {
                acceptButtonBg.color = accepted ? ColorAcceptConfirmed : ColorAcceptIdle;
            }

            if (acceptButtonText != null)
            {
                acceptButtonText.text = accepted ? "ACORDO ACEITO" : "ACEITAR ACORDO";
                acceptButtonText.color = accepted ? new Color32(0x1C, 0x20, 0x26, 0xFF) : Color.white;
            }
        }

        private void SubscribeEvents()
        {
            if (shiftManager != null)
            {
                shiftManager.OnCaseLoaded -= HandleCaseLoaded;
                shiftManager.OnCaseLoaded += HandleCaseLoaded;
            }

            if (weighingScale != null)
            {
                weighingScale.OnBribeNoteWeighed -= HandleBribeNoteWeighed;
                weighingScale.OnBribeNoteWeighed += HandleBribeNoteWeighed;
            }
        }

        private void UnsubscribeEvents()
        {
            if (shiftManager != null)
            {
                shiftManager.OnCaseLoaded -= HandleCaseLoaded;
            }

            if (weighingScale != null)
            {
                weighingScale.OnBribeNoteWeighed -= HandleBribeNoteWeighed;
            }
        }

        private void ResolveDependencies()
        {
            if (shiftManager == null)
            {
                shiftManager = FindFirstObjectByType<Act1ShiftManager>();
            }

            if (subtitleUI == null)
            {
                subtitleUI = FindFirstObjectByType<DialogueSubtitleUI>();
            }

            if (weighingScale == null)
            {
                weighingScale = FindFirstObjectByType<WeighingScaleController>();
            }
        }

        private bool ResolveCameraIfNeeded()
        {
            if (targetCamera != null)
            {
                return true;
            }

            targetCamera = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            return targetCamera != null;
        }

        private static bool TryReadLeftClick(out Vector2 screenPosition)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
            {
                screenPosition = Vector2.zero;
                return false;
            }

            screenPosition = mouse.position.ReadValue();
            return true;
#else
            if (!Input.GetMouseButtonDown(0))
            {
                screenPosition = Vector2.zero;
                return false;
            }

            screenPosition = Input.mousePosition;
            return true;
#endif
        }
    }
}
