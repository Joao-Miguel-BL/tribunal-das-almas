using System;
using System.Collections;
using UnityEngine;

namespace TribunalDasAlmas.Core
{
    /// <summary>
    /// Singleton de áudio diegético e musical (BGM) do Ato I ("O Setor de Triagem 7").
    /// Gerencia loop de ambiência, SFX táteis com controle individual de ganho e debounce,
    /// ticks de máquina de escrever, trilha musical com crossfade (0.8s) e persistência via PlayerPrefs.
    /// Todos os métodos executam null-checks silenciosos para nunca lançar NullReferenceException.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        private const string PrefsMasterVolumeKey = "Tribunal_MasterVolume";
        private const string PrefsMusicVolumeKey = "Tribunal_MusicVolume";
        private const string PrefsIsMutedKey = "Tribunal_IsMuted";
        private const float DefaultMasterVolume = 0.8f;
        private const float DefaultMusicVolume = 0.35f;
        private const float AmbientBaseVolume = 0.24f;
        private const float TypewriterCooldownSeconds = 0.045f;

        [Header("AudioSources Dedicados (Auto-criados se vazios)")]
        [SerializeField] private AudioSource ambientSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource tonalSfxSource;
        [SerializeField] private AudioSource typewriterSource;
        [SerializeField] private AudioSource musicSource;

        [Header("Ganhos Individuais & Debounce (Bloco 5A)")]
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.65f;
        [SerializeField, Range(0f, 1f)] private float paperVolume = 0.25f;
        [SerializeField, Range(0f, 1f)] private float uiClickVolume = 0.22f;
        [SerializeField, Range(0f, 1f)] private float typewriterVolume = 0.20f;
        [SerializeField, Range(0.02f, 0.25f)] private float clickDebounceSeconds = 0.08f;

        [Header("Trilhas Musicais / BGM (Assets/_Project/Audio/Music/)")]
        [SerializeField] private AudioClip bgmMenu;
        [SerializeField] private AudioClip bgmDesk;
        [SerializeField] private AudioClip bgmEndingFreedom;
        [SerializeField] private AudioClip bgmEndingDark;
        [SerializeField, Range(0.1f, 3f)] private float musicFadeDuration = 0.8f;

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

        private AudioSource _musicCrossfadeSource;
        private AudioSource _activeMusicSource;
        private AudioClip _currentMusicClip;
        private Coroutine _musicFadeCoroutine;

        private float _masterVolume = DefaultMasterVolume;
        private float _musicVolume = DefaultMusicVolume;
        private bool _isMuted;
        private float _lastTypewriterPlayTime = -10f;
        private float _lastPaperPickupTime = -10f;
        private float _lastPaperDropTime = -10f;
        private float _lastUiClickTime = -10f;

        public static AudioManager Instance { get; private set; }

        public float MasterVolume => _masterVolume;
        public float MusicVolume => _musicVolume;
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

            if (_currentMusicClip == null && UI.MainMenuUI.IsMenuOrTitleCardOpen)
            {
                PlayMenuMusic();
            }
        }

        private void OnDestroy()
        {
            if (_musicFadeCoroutine != null)
            {
                StopCoroutine(_musicFadeCoroutine);
                _musicFadeCoroutine = null;
            }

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
        /// Define o volume específico das trilhas musicais (0 a 1) e salva em PlayerPrefs.
        /// </summary>
        public void SetMusicVolume(float volume)
        {
            _musicVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefsMusicVolumeKey, _musicVolume);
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

        #region Trilhas Musicais (BGM) com Crossfade

        public void PlayMenuMusic()
        {
            PlayMusic(bgmMenu);
        }

        public void PlayDeskMusic()
        {
            PlayMusic(bgmDesk);
        }

        public void PlayEndingFreedomMusic()
        {
            PlayMusic(bgmEndingFreedom);
        }

        public void PlayEndingDarkMusic()
        {
            PlayMusic(bgmEndingDark);
        }

        /// <summary>
        /// Inicia ou realiza crossfade suave (0.8s) para a trilha informada.
        /// Caso targetClip seja nulo, faz fade-out silencioso sem erros.
        /// </summary>
        public void PlayMusic(AudioClip targetClip)
        {
            EnsureAudioSources();

            if (targetClip == _currentMusicClip &&
                _activeMusicSource != null &&
                (_activeMusicSource.isPlaying || targetClip == null))
            {
                return;
            }

            _currentMusicClip = targetClip;

            if (_musicFadeCoroutine != null)
            {
                StopCoroutine(_musicFadeCoroutine);
                _musicFadeCoroutine = null;
            }

            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            _musicFadeCoroutine = StartCoroutine(CrossfadeMusicRoutine(targetClip));
        }

        private IEnumerator CrossfadeMusicRoutine(AudioClip nextClip)
        {
            AudioSource outgoing = _activeMusicSource != null ? _activeMusicSource : musicSource;
            AudioSource incoming = outgoing == musicSource ? _musicCrossfadeSource : musicSource;

            if (incoming == null)
            {
                _musicFadeCoroutine = null;
                yield break;
            }

            float duration = Mathf.Max(0.1f, musicFadeDuration);
            float outgoingStartVol = (outgoing != null && outgoing.isPlaying) ? outgoing.volume : 0f;

            if (nextClip != null)
            {
                incoming.clip = nextClip;
                incoming.loop = true;
                incoming.volume = 0f;
                incoming.mute = _isMuted;
                incoming.Play();
                _activeMusicSource = incoming;
            }
            else
            {
                incoming.Stop();
                incoming.clip = null;
                incoming.volume = 0f;
                _activeMusicSource = outgoing;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                if (outgoing != null && outgoing.isPlaying)
                {
                    outgoing.volume = Mathf.Lerp(outgoingStartVol, 0f, t);
                    outgoing.mute = _isMuted;
                }

                if (nextClip != null && incoming != null)
                {
                    incoming.volume = Mathf.Lerp(0f, _musicVolume, t);
                    incoming.mute = _isMuted;
                }

                yield return null;
            }

            if (outgoing != null && outgoing != incoming)
            {
                outgoing.Stop();
                outgoing.clip = null;
                outgoing.volume = 0f;
            }

            if (nextClip != null && incoming != null)
            {
                incoming.volume = _musicVolume;
                incoming.mute = _isMuted;
            }

            _musicFadeCoroutine = null;
        }

        #endregion

        #region Métodos Públicos de Reprodução Segura

        public void PlayPaperPickup()
        {
            float now = Time.unscaledTime;
            if (now - _lastPaperPickupTime < clickDebounceSeconds)
            {
                return;
            }

            _lastPaperPickupTime = now;
            PlayWithPitchVariance(sfxPaperPickup, paperVolume, 0.96f, 1.04f);
        }

        public void PlayPaperDrop()
        {
            float now = Time.unscaledTime;
            if (now - _lastPaperDropTime < clickDebounceSeconds)
            {
                return;
            }

            _lastPaperDropTime = now;
            PlayWithPitchVariance(sfxPaperDrop, paperVolume * 0.92f, 0.96f, 1.04f);
        }

        public void PlayScaleClink()
        {
            PlayTonal(sfxScaleClink, 0.65f * sfxVolume, 1.0f);
        }

        public void PlayScaleResult(KarmicWeightType weight)
        {
            PlayTonal(sfxScaleClink, 0.55f * sfxVolume, 1.0f);

            switch (weight)
            {
                case KarmicWeightType.AltruisticLevitation:
                    PlayTonal(sfxScaleGolden, 0.78f * sfxVolume, 1.0f);
                    break;

                case KarmicWeightType.HeavyGuilt:
                    PlayTonal(sfxScaleGuilt, 0.85f * sfxVolume, 1.0f);
                    break;
            }
        }

        public void PlayInkReveal()
        {
            PlayTonal(sfxInkDrop, 0.82f * sfxVolume, 1.0f);
        }

        public void PlayStamp()
        {
            PlayWithPitchVariance(sfxStampHit, 0.85f * sfxVolume, 0.95f, 1.05f);
        }

        public void PlayLeverLocked()
        {
            PlayTonal(sfxLeverLocked, 0.80f * sfxVolume, 1.0f);
        }

        public void PlayLeverDispatch()
        {
            PlayTonal(sfxLeverDispatch, 0.82f * sfxVolume, 1.0f);
        }

        public void PlayIntercom()
        {
            PlayWithPitchVariance(sfxIntercomStatic, 0.70f * sfxVolume, 0.97f, 1.03f);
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
            typewriterSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            typewriterSource.PlayOneShot(sfxTypewriterTick, typewriterVolume);
        }

        public void PlayBribeSlide()
        {
            PlayTonal(sfxBribeSlide, 0.76f * sfxVolume, 1.0f);
        }

        public void PlayShiftBell()
        {
            PlayTonal(sfxShiftBell, 0.78f * sfxVolume, 1.0f);
        }

        public void PlayKaelInfraction()
        {
            PlayTonal(sfxKaelInfraction, 0.86f * sfxVolume, 1.0f);
        }

        public void PlayClockTick(bool urgent = false)
        {
            float pitch = urgent ? 1.18f : 1.0f;
            float vol = (urgent ? 0.56f : 0.38f) * sfxVolume;
            PlayTonal(sfxClockTick, vol, pitch);
        }

        public void PlayUIClick()
        {
            float now = Time.unscaledTime;
            // Debounce e proteção para nunca empilhar clique de UI com arraste de papel
            if (now - _lastUiClickTime < clickDebounceSeconds ||
                now - _lastPaperPickupTime < clickDebounceSeconds)
            {
                return;
            }

            _lastUiClickTime = now;
            PlayWithPitchVariance(sfxUiClick, uiClickVolume, 0.97f, 1.03f);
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

            if (musicSource == null)
            {
                musicSource = CreateChildAudioSource("AudioSource_MusicPrimary", loop: true, ignoreListenerPause: true);
            }
            else
            {
                musicSource.loop = true;
                musicSource.playOnAwake = false;
                musicSource.ignoreListenerPause = true;
            }

            if (_musicCrossfadeSource == null)
            {
                _musicCrossfadeSource = CreateChildAudioSource("AudioSource_MusicCrossfade", loop: true, ignoreListenerPause: true);
            }

            if (_activeMusicSource == null)
            {
                _activeMusicSource = musicSource;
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

            _musicVolume = PlayerPrefs.HasKey(PrefsMusicVolumeKey)
                ? Mathf.Clamp01(PlayerPrefs.GetFloat(PrefsMusicVolumeKey, DefaultMusicVolume))
                : DefaultMusicVolume;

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

            if (_musicFadeCoroutine == null && _activeMusicSource != null && _activeMusicSource.isPlaying)
            {
                _activeMusicSource.volume = _musicVolume;
                _activeMusicSource.mute = _isMuted;
            }
            else if (musicSource != null)
            {
                musicSource.mute = _isMuted;
            }

            if (_musicCrossfadeSource != null)
            {
                _musicCrossfadeSource.mute = _isMuted;
            }
        }
    }
}
