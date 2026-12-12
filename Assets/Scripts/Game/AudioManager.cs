using UnityEngine;
using WaterBlocks.Input;
using WaterBlocks.Puzzle;
using WaterBlocks.UI;

namespace WaterBlocks.Game
{
    /// <summary>
    /// Event-driven audio coordinator for Water Blocks SFX and background music.
    /// Listens to Input, Puzzle, Game, and UI events without coupling gameplay logic to audio.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private const float MoveThrottleSeconds = 0.045f;
        private const float TransferThrottleSeconds = 0.08f;

        [Header("Scene References")]
        [SerializeField] private GameManager gameManager;
        [SerializeField] private BlockInputController inputController;
        [SerializeField] private WaterTransferRunner waterTransferRunner;
        [SerializeField] private HUDController hudController;

        [Header("Audio Sources")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource bgmSource;

        [Header("Volumes & Playback")]
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.22f;
        [SerializeField] private bool playBgmOnStart = true;

        [Header("Audio Clips")]
        [SerializeField] private AudioClip selectClip;
        [SerializeField] private AudioClip moveClip;
        [SerializeField] private AudioClip invalidMoveClip;
        [SerializeField] private AudioClip waterTransferClip;
        [SerializeField] private AudioClip storageRemoveClip;
        [SerializeField] private AudioClip receiverCompleteClip;
        [SerializeField] private AudioClip levelSuccessClip;
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField] private AudioClip bgmClip;

        private float _lastMovePlayTime = float.NegativeInfinity;
        private float _lastTransferPlayTime = float.NegativeInfinity;

        public bool IsMuted { get; private set; }
        public string LastPlayedSound { get; private set; }
        public int PlayCount { get; private set; }
        public AudioSource SfxSource => sfxSource;
        public AudioSource BgmSource => bgmSource;

        private void Awake()
        {
            EnsureAudioSources();
        }

        private void OnEnable()
        {
            EnsureAudioSources();
            SubscribeEvents();
        }

        private void Start()
        {
            SyncHudMuteState();
            StartBgmIfEligible();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        public void Configure(
            GameManager gameMgr,
            BlockInputController inputCtrl,
            WaterTransferRunner runner,
            HUDController hud = null)
        {
            UnsubscribeEvents();

            gameManager = gameMgr;
            inputController = inputCtrl;
            waterTransferRunner = runner;
            hudController = hud;

            EnsureAudioSources();
            SyncHudMuteState();

            if (isActiveAndEnabled)
            {
                SubscribeEvents();
            }
        }

        public void SetClips(
            AudioClip select,
            AudioClip move,
            AudioClip invalidMove,
            AudioClip waterTransfer,
            AudioClip storageRemove,
            AudioClip receiverComplete,
            AudioClip levelSuccess,
            AudioClip uiClick,
            AudioClip bgm = null)
        {
            selectClip = select;
            moveClip = move;
            invalidMoveClip = invalidMove;
            waterTransferClip = waterTransfer;
            storageRemoveClip = storageRemove;
            receiverCompleteClip = receiverComplete;
            levelSuccessClip = levelSuccess;
            uiClickClip = uiClick;
            bgmClip = bgm;

            EnsureAudioSources();
            if (bgmSource != null)
            {
                bgmSource.clip = bgmClip;
            }
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            EnsureAudioSources();
            if (bgmSource != null)
            {
                bgmSource.mute = IsMuted;
            }

            SyncHudMuteState();
            if (!IsMuted)
            {
                StartBgmIfEligible();
            }
        }

        public void ToggleMute()
        {
            SetMuted(!IsMuted);
        }

        public void PlaySelect()
        {
            PlaySfx("Select", selectClip, randomizePitch: true);
        }

        public void PlayMove()
        {
            PlayThrottledSfx("Move", moveClip, MoveThrottleSeconds, ref _lastMovePlayTime, randomizePitch: true, volumeScale: 0.72f);
        }

        public void PlayInvalidMove()
        {
            PlaySfx("InvalidMove", invalidMoveClip, randomizePitch: false, volumeScale: 0.85f);
        }

        public void PlayWaterTransfer()
        {
            PlayThrottledSfx("WaterTransfer", waterTransferClip, TransferThrottleSeconds, ref _lastTransferPlayTime, randomizePitch: false);
        }

        public void PlayStorageRemove()
        {
            PlaySfx("StorageRemove", storageRemoveClip, randomizePitch: true, volumeScale: 0.85f);
        }

        public void PlayReceiverComplete()
        {
            PlaySfx("ReceiverComplete", receiverCompleteClip, randomizePitch: false);
        }

        public void PlayLevelSuccess()
        {
            PlaySfx("LevelSuccess", levelSuccessClip, randomizePitch: false);
        }

        public void PlayUiClick()
        {
            PlaySfx("UiClick", uiClickClip, randomizePitch: false, volumeScale: 0.85f);
        }

        private void PlayThrottledSfx(
            string soundName,
            AudioClip clip,
            float minInterval,
            ref float lastTime,
            bool randomizePitch,
            float volumeScale = 1f)
        {
            if (IsMuted)
            {
                return;
            }

            if (minInterval > 0f && Application.isPlaying)
            {
                float now = Time.unscaledTime;
                if (now - lastTime < minInterval)
                {
                    return;
                }

                lastTime = now;
            }

            PlaySfx(soundName, clip, randomizePitch, volumeScale);
        }

        private void PlaySfx(string soundName, AudioClip clip, bool randomizePitch, float volumeScale = 1f)
        {
            if (IsMuted)
            {
                return;
            }

            EnsureAudioSources();
            if (clip == null)
            {
                return;
            }

            LastPlayedSound = soundName;
            PlayCount++;

            if (sfxSource != null)
            {
                sfxSource.pitch = randomizePitch && Application.isPlaying
                    ? Random.Range(0.96f, 1.04f)
                    : 1f;
                if (Application.isPlaying)
                {
                    sfxSource.PlayOneShot(clip, Mathf.Clamp01(sfxVolume * volumeScale));
                }
            }
        }

        private void EnsureAudioSources()
        {
            if (sfxSource == null)
            {
                Transform existing = transform.Find("SfxSource");
                if (existing != null)
                {
                    sfxSource = existing.GetComponent<AudioSource>();
                }

                if (sfxSource == null)
                {
                    var sfxGo = new GameObject("SfxSource");
                    sfxGo.transform.SetParent(transform, false);
                    sfxSource = sfxGo.AddComponent<AudioSource>();
                }
            }

            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            sfxSource.spatialBlend = 0f;

            if (bgmSource == null)
            {
                Transform existing = transform.Find("BgmSource");
                if (existing != null)
                {
                    bgmSource = existing.GetComponent<AudioSource>();
                }

                if (bgmSource == null)
                {
                    var bgmGo = new GameObject("BgmSource");
                    bgmGo.transform.SetParent(transform, false);
                    bgmSource = bgmGo.AddComponent<AudioSource>();
                }
            }

            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.spatialBlend = 0f;
            bgmSource.volume = bgmVolume;
            bgmSource.mute = IsMuted;
            if (bgmClip != null && bgmSource.clip != bgmClip)
            {
                bgmSource.clip = bgmClip;
            }
        }

        private void StartBgmIfEligible()
        {
            if (!playBgmOnStart || bgmSource == null || bgmClip == null)
            {
                return;
            }

            bgmSource.clip = bgmClip;
            bgmSource.volume = bgmVolume;
            bgmSource.mute = IsMuted;
            if (Application.isPlaying && !IsMuted && !bgmSource.isPlaying)
            {
                bgmSource.Play();
            }
        }

        private void SyncHudMuteState()
        {
            hudController?.SetSoundMuted(IsMuted);
        }

        private void HandleBlockSelected(int blockId) => PlaySelect();
        private void HandleBlockMoved(int blockId) => PlayMove();
        private void HandleBlockMoveRejected(int blockId) => PlayInvalidMove();
        private void HandleTransferTriggered() => PlayWaterTransfer();
        private void HandleStorageRemoved(int blockId) => PlayStorageRemove();
        private void HandleReceiverCompleted(int blockId) => PlayReceiverComplete();

        private void HandleGameStateChanged(GameState newState)
        {
            if (newState == GameState.LevelComplete)
            {
                PlayLevelSuccess();
            }
        }

        private void HandleHudButtonClicked() => PlayUiClick();

        private void HandleSoundToggleClicked()
        {
            ToggleMute();
            if (!IsMuted)
            {
                PlayUiClick();
            }
        }

        private void SubscribeEvents()
        {
            if (inputController != null)
            {
                inputController.OnBlockSelected -= HandleBlockSelected;
                inputController.OnBlockSelected += HandleBlockSelected;
                inputController.OnBlockMoved -= HandleBlockMoved;
                inputController.OnBlockMoved += HandleBlockMoved;
                inputController.OnBlockMoveRejected -= HandleBlockMoveRejected;
                inputController.OnBlockMoveRejected += HandleBlockMoveRejected;
            }

            if (waterTransferRunner != null)
            {
                waterTransferRunner.OnTransferTriggered -= HandleTransferTriggered;
                waterTransferRunner.OnTransferTriggered += HandleTransferTriggered;
                waterTransferRunner.OnStorageRemoved -= HandleStorageRemoved;
                waterTransferRunner.OnStorageRemoved += HandleStorageRemoved;
                waterTransferRunner.OnReceiverCompleted -= HandleReceiverCompleted;
                waterTransferRunner.OnReceiverCompleted += HandleReceiverCompleted;
            }

            if (gameManager != null)
            {
                gameManager.OnStateChanged -= HandleGameStateChanged;
                gameManager.OnStateChanged += HandleGameStateChanged;
            }

            if (hudController != null)
            {
                hudController.OnResetClicked -= HandleHudButtonClicked;
                hudController.OnResetClicked += HandleHudButtonClicked;
                hudController.OnContinueClicked -= HandleHudButtonClicked;
                hudController.OnContinueClicked += HandleHudButtonClicked;
                hudController.OnSoundToggleClicked -= HandleSoundToggleClicked;
                hudController.OnSoundToggleClicked += HandleSoundToggleClicked;
            }
        }

        private void UnsubscribeEvents()
        {
            if (inputController != null)
            {
                inputController.OnBlockSelected -= HandleBlockSelected;
                inputController.OnBlockMoved -= HandleBlockMoved;
                inputController.OnBlockMoveRejected -= HandleBlockMoveRejected;
            }

            if (waterTransferRunner != null)
            {
                waterTransferRunner.OnTransferTriggered -= HandleTransferTriggered;
                waterTransferRunner.OnStorageRemoved -= HandleStorageRemoved;
                waterTransferRunner.OnReceiverCompleted -= HandleReceiverCompleted;
            }

            if (gameManager != null)
            {
                gameManager.OnStateChanged -= HandleGameStateChanged;
            }

            if (hudController != null)
            {
                hudController.OnResetClicked -= HandleHudButtonClicked;
                hudController.OnContinueClicked -= HandleHudButtonClicked;
                hudController.OnSoundToggleClicked -= HandleSoundToggleClicked;
            }
        }
    }
}
