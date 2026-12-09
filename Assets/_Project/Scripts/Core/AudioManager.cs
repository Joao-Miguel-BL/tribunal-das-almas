using System;
using UnityEngine;

namespace TribunalDasAlmas.Core
{
    /// <summary>
    /// Singleton de áudio diegético do Ato I ("O Setor de Triagem 7").
    /// Gerencia loop de ambiência, SFX táteis com variação de pitch, ticks de máquina de escrever
    /// com cooldown mínimo (0.045s) e persistência de volume/mute via PlayerPrefs.
    /// Todos os métodos executam null-checks silenciosos para nunca lançar NullReferenceException.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        private const string PrefsMasterVolumeKey = "Tribunal_MasterVolume";
        private const string PrefsIsMutedKey = "Tribunal_IsMuted";
        private const float DefaultMasterVolume = 0.8f;
        private const float AmbientBaseVolume = 0.28f;
        private const float TypewriterCooldownSeconds = 0.045f;

        [Header("AudioSources Dedicados (Auto-criados se vazios)")]
        [SerializeField] private AudioSource ambientSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource tonalSfxSource;
        [SerializeField] private AudioSource typewriterSource;

        [Header("Clipes Diegéticos — Ambiência & Relógio")]
        [SerializeField] private AudioClip ambFluorescentStation;
        [SerializeField] private AudioClip sfxClockTick;

        [Header("Clipes Diegéticos — Interações Táteis da Bancada")]
        [SerializeField] private AudioClip sfxPaperPickup;
        [SerializeField] private AudioClip sfxPaperDrop;
        [SerializeField] private AudioClip sfxScaleClink;
        [SerializeField] private AudioClip sfxScaleGolden;
        [SerializeField] private AudioClip sfxScaleGuilt;
        [SerializeField] private AudioClip sfxInkDrop;
        [SerializeField] private AudioClip sfxStampHit;
        [SerializeField] private AudioClip sfxLeverLocked;
        [SerializeField] private AudioClip sfxLeverDispatch;

        [Header("Clipes Diegéticos — Personagens, Eventos e UI")]
        [SerializeField] private AudioClip sfxIntercomStatic;
        [SerializeField] private AudioClip sfxTypewriterTick;
        [SerializeField] private AudioClip sfxBribeSlide;
        [SerializeField] private AudioClip sfxShiftBell;
        [SerializeField] private AudioClip sfxKaelInfraction;
        [SerializeField] private AudioClip sfxUiClick;

        private float _masterVolume = DefaultMasterVolume;
        private bool _isMuted;
        private float _lastTypewriterPlayTime = -10f;

        public static AudioManager Instance { get; private set; }

        public float MasterVolume => _masterVolume;
        public bool IsMuted => _isMuted;

        public event Action<float, bool> OnVolumeChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureAudioSources();
            LoadVolumeSettings();
            ApplyVolumeSettings();
        }

        private void Start()
        {
            StartAmbientLoop();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Define o volume global (0 a 1), aplica em AudioListener/ambience e salva em PlayerPrefs.
        /// </summary>
        public void SetMasterVolume(float volume)
        {
            _masterVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefsMasterVolumeKey, _masterVolume);
            PlayerPrefs.Save();

            ApplyVolumeSettings();
            OnVolumeChanged?.Invoke(_masterVolume, _isMuted);
        }

        /// <summary>
        /// Ativa ou desativa o mute global e salva em PlayerPrefs.
        /// </summary>
        public void SetMuted(bool muted)
        {
            _isMuted = muted;
            PlayerPrefs.SetInt(PrefsIsMutedKey, _isMuted ? 1 : 0);
            PlayerPrefs.Save();

            ApplyVolumeSettings();
            OnVolumeChanged?.Invoke(_masterVolume, _isMuted);
        }

        /// <summary>
        /// Alterna entre som ativado e mudo.
        /// </summary>
        public void ToggleMute()
        {
            SetMuted(!_isMuted);
        }

        #region Métodos Públicos de Reprodução Segura

        public void PlayPaperPickup()
        {
            PlayWithPitchVariance(sfxPaperPickup, 0.72f, 0.95f, 1.05f);
        }

        public void PlayPaperDrop()
        {
            PlayWithPitchVariance(sfxPaperDrop, 0.72f, 0.95f, 1.05f);
        }

        public void PlayScaleClink()
        {
            PlayTonal(sfxScaleClink, 0.65f, 1.0f);
        }

        public void PlayScaleResult(KarmicWeightType weight)
        {
            PlayTonal(sfxScaleClink, 0.55f, 1.0f);

            switch (weight)
            {
                case KarmicWeightType.AltruisticLevitation:
                    PlayTonal(sfxScaleGolden, 0.78f, 1.0f);
                    break;

                case KarmicWeightType.HeavyGuilt:
                    PlayTonal(sfxScaleGuilt, 0.85f, 1.0f);
                    break;
            }
        }

        public void PlayInkReveal()
        {
            PlayTonal(sfxInkDrop, 0.82f, 1.0f);
        }

        public void PlayStamp()
        {
            PlayWithPitchVariance(sfxStampHit, 0.85f, 0.95f, 1.05f);
        }

        public void PlayLeverLocked()
        {
            PlayTonal(sfxLeverLocked, 0.80f, 1.0f);
        }

        public void PlayLeverDispatch()
        {
            PlayTonal(sfxLeverDispatch, 0.82f, 1.0f);
        }

        public void PlayIntercom()
        {
            PlayWithPitchVariance(sfxIntercomStatic, 0.70f, 0.97f, 1.03f);
        }

        public void PlayTypewriterTick()
        {
            if (_isMuted || sfxTypewriterTick == null || typewriterSource == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now - _lastTypewriterPlayTime < TypewriterCooldownSeconds)
            {
                return;
            }

            _lastTypewriterPlayTime = now;
            typewriterSource.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
            typewriterSource.PlayOneShot(sfxTypewriterTick, 0.34f);
        }

        public void PlayBribeSlide()
        {
            PlayTonal(sfxBribeSlide, 0.76f, 1.0f);
        }

        public void PlayShiftBell()
        {
            PlayTonal(sfxShiftBell, 0.78f, 1.0f);
        }

        public void PlayKaelInfraction()
        {
            PlayTonal(sfxKaelInfraction, 0.86f, 1.0f);
        }

        public void PlayClockTick(bool urgent = false)
        {
            float pitch = urgent ? 1.18f : 1.0f;
            float vol = urgent ? 0.56f : 0.38f;
            PlayTonal(sfxClockTick, vol, pitch);
        }

        public void PlayUIClick()
        {
            PlayWithPitchVariance(sfxUiClick, 0.62f, 0.96f, 1.04f);
        }

        #endregion

        private void StartAmbientLoop()
        {
            if (ambientSource == null || ambFluorescentStation == null)
            {
                return;
            }

            ambientSource.clip = ambFluorescentStation;
            ambientSource.loop = true;
            ambientSource.volume = AmbientBaseVolume;
            ambientSource.mute = _isMuted;
            if (!ambientSource.isPlaying)
            {
                ambientSource.Play();
            }
        }

        private void PlayWithPitchVariance(AudioClip clip, float volumeScale, float minPitch, float maxPitch)
        {
            if (_isMuted || clip == null || sfxSource == null)
            {
                return;
            }

            sfxSource.pitch = UnityEngine.Random.Range(minPitch, maxPitch);
            sfxSource.PlayOneShot(clip, volumeScale);
        }

        private void PlayTonal(AudioClip clip, float volumeScale, float pitch)
        {
            if (_isMuted || clip == null || tonalSfxSource == null)
            {
                return;
            }

            tonalSfxSource.pitch = pitch;
            tonalSfxSource.PlayOneShot(clip, volumeScale);
        }

        private void EnsureAudioSources()
        {
            if (ambientSource == null)
            {
                ambientSource = CreateChildAudioSource("AudioSource_Ambient", loop: true, ignoreListenerPause: false);
            }
            else
            {
                ambientSource.loop = true;
                ambientSource.playOnAwake = false;
            }

            if (sfxSource == null)
            {
                sfxSource = CreateChildAudioSource("AudioSource_SFX", loop: false, ignoreListenerPause: true);
            }
            else
            {
                sfxSource.loop = false;
                sfxSource.playOnAwake = false;
                sfxSource.ignoreListenerPause = true;
            }

            if (tonalSfxSource == null)
            {
                tonalSfxSource = CreateChildAudioSource("AudioSource_TonalSFX", loop: false, ignoreListenerPause: true);
            }
            else
            {
                tonalSfxSource.loop = false;
                tonalSfxSource.playOnAwake = false;
                tonalSfxSource.ignoreListenerPause = true;
            }

            if (typewriterSource == null)
            {
                typewriterSource = CreateChildAudioSource("AudioSource_Typewriter", loop: false, ignoreListenerPause: true);
            }
            else
            {
                typewriterSource.loop = false;
                typewriterSource.playOnAwake = false;
                typewriterSource.ignoreListenerPause = true;
            }
        }

        private AudioSource CreateChildAudioSource(string childName, bool loop, bool ignoreListenerPause)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            AudioSource src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = ignoreListenerPause;
            return src;
        }

        private void LoadVolumeSettings()
        {
            _masterVolume = PlayerPrefs.HasKey(PrefsMasterVolumeKey)
                ? Mathf.Clamp01(PlayerPrefs.GetFloat(PrefsMasterVolumeKey, DefaultMasterVolume))
                : DefaultMasterVolume;

            _isMuted = PlayerPrefs.GetInt(PrefsIsMutedKey, 0) == 1;
        }

        private void ApplyVolumeSettings()
        {
            AudioListener.volume = _isMuted ? 0f : _masterVolume;

            if (ambientSource != null)
            {
                ambientSource.volume = AmbientBaseVolume;
                ambientSource.mute = _isMuted;
            }
        }
    }
}
