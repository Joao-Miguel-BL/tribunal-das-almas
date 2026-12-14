using System.Collections;
using UnityEngine;

namespace TribunalDasAlmas.Mechanics
{
    /// <summary>
    /// Controlador central de Game Feel tátil da bancada (Bloco 7A):
    /// aplica micro screen-shake suave e amortecido na câmera ao bater carimbos ou
    /// acionar a alavanca pneumática, sempre retornando à posição base exata sem drift.
    /// </summary>
    public class DeskJuiceController : MonoBehaviour
    {
        public static DeskJuiceController Instance { get; private set; }

        [Header("Referência de Câmera")]
        [SerializeField] private Camera targetCamera;

        private Coroutine _shakeCoroutine;
        private Vector3 _cameraBasePosition;
        private bool _isShaking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Instance.targetCamera == null && targetCamera != null)
                {
                    Instance.targetCamera = targetCamera;
                }
                return;
            }

            Instance = this;
            ResolveCameraIfNeeded();
        }

        private void OnEnable()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            ResolveCameraIfNeeded();
        }

        private void OnDisable()
        {
            RestoreCameraImmediately();
        }

        private void OnDestroy()
        {
            RestoreCameraImmediately();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static void Shake(float intensity, float duration)
        {
            if (Instance != null)
            {
                Instance.TriggerShake(intensity, duration);
            }
        }

        /// <summary>
        /// Dispara um micro screen-shake amortecido na câmera sem alterar sua posição base permanente.
        /// </summary>
        public void TriggerShake(float intensity, float duration)
        {
            if (!gameObject.activeInHierarchy || intensity <= 0f || duration <= 0f)
            {
                return;
            }

            if (!ResolveCameraIfNeeded())
            {
                return;
            }

            if (!_isShaking)
            {
                _cameraBasePosition = targetCamera.transform.position;
            }

            if (_shakeCoroutine != null)
            {
                StopCoroutine(_shakeCoroutine);
            }

            _shakeCoroutine = StartCoroutine(ShakeRoutine(intensity, duration));
        }

        private IEnumerator ShakeRoutine(float intensity, float duration)
        {
            _isShaking = true;
            float elapsed = 0f;

            while (elapsed < duration && targetCamera != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float damp = (1f - progress) * (1f - progress);

                float dx = Random.Range(-1f, 1f) * intensity * damp;
                float dy = Random.Range(-1f, 1f) * intensity * damp;
                targetCamera.transform.position = new Vector3(
                    _cameraBasePosition.x + dx,
                    _cameraBasePosition.y + dy,
                    _cameraBasePosition.z);

                yield return null;
            }

            RestoreCameraImmediately();
        }

        private void RestoreCameraImmediately()
        {
            if (_shakeCoroutine != null)
            {
                StopCoroutine(_shakeCoroutine);
                _shakeCoroutine = null;
            }

            if (_isShaking && targetCamera != null)
            {
                targetCamera.transform.position = _cameraBasePosition;
            }

            _isShaking = false;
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
    }
}
