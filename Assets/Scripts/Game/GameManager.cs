using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Input;
using WaterBlocks.Level;
using WaterBlocks.Puzzle;
using WaterBlocks.UI;

[assembly: InternalsVisibleTo("WaterBlocks.Tests.EditMode")]

namespace WaterBlocks.Game
{
    public enum GameState
    {
        Loading = 0,
        Playing = 1,
        Resolving = 2,
        LevelComplete = 3
    }

    /// <summary>
    /// Coordinates high-level gameplay state transitions, input locking,
    /// completion checking, reset, and continue actions across LevelManager,
    /// WaterTransferRunner, BlockInputController, and HUDController.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private LevelManager levelManager;
        [SerializeField] private BlockManager blockManager;
        [SerializeField] private BlockInputController inputController;
        [SerializeField] private WaterTransferRunner waterTransferRunner;
        [SerializeField] private HUDController hudController;

        [Header("Startup")]
        [SerializeField] private bool loadFirstLevelOnStart = true;

        private readonly PuzzleCompletionChecker _completionChecker = new PuzzleCompletionChecker();

        public GameState CurrentState { get; private set; } = GameState.Loading;
        public PuzzleCompletionChecker CompletionChecker => _completionChecker;

        public event Action<GameState> OnStateChanged;

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void Start()
        {
            if (loadFirstLevelOnStart)
            {
                StartFirstLevel();
            }
        }

        public void Configure(
            LevelManager levelMgr,
            BlockManager blockMgr,
            BlockInputController inputCtrl,
            WaterTransferRunner runner,
            HUDController hud = null,
            bool autoLoadOnStart = false)
        {
            UnsubscribeEvents();

            levelManager = levelMgr;
            blockManager = blockMgr;
            inputController = inputCtrl;
            waterTransferRunner = runner;
            hudController = hud;
            loadFirstLevelOnStart = autoLoadOnStart;

            if (isActiveAndEnabled)
            {
                SubscribeEvents();
            }
        }

        public bool StartFirstLevel()
        {
            if (levelManager == null)
            {
                Debug.LogError("[GameManager] LevelManager reference is missing.");
                return false;
            }

            SetState(GameState.Loading);
            _completionChecker.Reset();
            inputController?.SetInputEnabled(false);
            inputController?.ResetInputState();

            if (!levelManager.LoadLevel(0))
            {
                return false;
            }

            EnterPlayingState(levelManager.CurrentLevel);
            return true;
        }

        public bool RestartCurrentLevel()
        {
            if (levelManager == null)
            {
                return false;
            }

            SetState(GameState.Loading);
            _completionChecker.Reset();
            inputController?.SetInputEnabled(false);
            inputController?.ResetInputState();

            if (!levelManager.ResetCurrentLevel())
            {
                return false;
            }

            EnterPlayingState(levelManager.CurrentLevel);
            return true;
        }

        public bool ContinueToNextLevel()
        {
            if (levelManager == null)
            {
                return false;
            }

            if (!levelManager.HasNextLevel)
            {
                levelManager.LoadNextLevel();
                return false;
            }

            SetState(GameState.Loading);
            _completionChecker.Reset();
            inputController?.SetInputEnabled(false);
            inputController?.ResetInputState();

            if (!levelManager.LoadNextLevel())
            {
                return false;
            }

            EnterPlayingState(levelManager.CurrentLevel);
            return true;
        }

        private void EnterPlayingState(LevelConfig config)
        {
            if (config != null)
            {
                hudController?.ShowLevelInfo(config.LevelTitle, config.TutorialText);
            }
            else
            {
                hudController?.HideSuccess();
            }

            SetState(GameState.Playing);
            inputController?.SetInputEnabled(true);
        }

        private void HandleChainStarted()
        {
            if (CurrentState == GameState.LevelComplete)
            {
                return;
            }

            SetState(GameState.Resolving);
        }

        private void HandleReceiverCompleted(int receiverBlockId)
        {
            _completionChecker.MarkReceiverCompleted(receiverBlockId);
        }

        internal void HandleChainCompleted()
        {
            if (CurrentState != GameState.Resolving || blockManager == null)
            {
                return;
            }

            bool completed = _completionChecker.EvaluateCompletion(
                blockManager.ActiveBlocks.Values,
                isTransferResolving: false);

            if (!completed)
            {
                SetState(GameState.Playing);
                inputController?.SetInputEnabled(true);
            }
        }

        private void HandleLevelCompleted()
        {
            SetState(GameState.LevelComplete);
            inputController?.SetInputEnabled(false);
            hudController?.ShowSuccess();
        }

        private void HandleAllLevelsCompleted()
        {
            SetState(GameState.LevelComplete);
            inputController?.SetInputEnabled(false);
            hudController?.ShowAllLevelsComplete();
        }

        private void HandleResetClicked()
        {
            RestartCurrentLevel();
        }

        private void HandleContinueClicked()
        {
            ContinueToNextLevel();
        }

        private void SetState(GameState newState)
        {
            if (CurrentState == newState)
            {
                return;
            }

            CurrentState = newState;
            OnStateChanged?.Invoke(newState);
        }

        private void SubscribeEvents()
        {
            _completionChecker.OnLevelCompleted -= HandleLevelCompleted;
            _completionChecker.OnLevelCompleted += HandleLevelCompleted;

            if (waterTransferRunner != null)
            {
                waterTransferRunner.OnChainStarted -= HandleChainStarted;
                waterTransferRunner.OnChainStarted += HandleChainStarted;
                waterTransferRunner.OnReceiverCompleted -= HandleReceiverCompleted;
                waterTransferRunner.OnReceiverCompleted += HandleReceiverCompleted;
                waterTransferRunner.OnChainCompleted -= HandleChainCompleted;
                waterTransferRunner.OnChainCompleted += HandleChainCompleted;
            }

            if (levelManager != null)
            {
                levelManager.OnAllLevelsCompleted -= HandleAllLevelsCompleted;
                levelManager.OnAllLevelsCompleted += HandleAllLevelsCompleted;
            }

            if (hudController != null)
            {
                hudController.OnResetClicked -= HandleResetClicked;
                hudController.OnResetClicked += HandleResetClicked;
                hudController.OnContinueClicked -= HandleContinueClicked;
                hudController.OnContinueClicked += HandleContinueClicked;
            }
        }

        private void UnsubscribeEvents()
        {
            _completionChecker.OnLevelCompleted -= HandleLevelCompleted;

            if (waterTransferRunner != null)
            {
                waterTransferRunner.OnChainStarted -= HandleChainStarted;
                waterTransferRunner.OnReceiverCompleted -= HandleReceiverCompleted;
                waterTransferRunner.OnChainCompleted -= HandleChainCompleted;
            }

            if (levelManager != null)
            {
                levelManager.OnAllLevelsCompleted -= HandleAllLevelsCompleted;
            }

            if (hudController != null)
            {
                hudController.OnResetClicked -= HandleResetClicked;
                hudController.OnContinueClicked -= HandleContinueClicked;
            }
        }
    }
}
