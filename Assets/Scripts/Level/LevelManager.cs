using System;
using System.Collections.Generic;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Puzzle;

namespace WaterBlocks.Level
{
    /// <summary>
    /// Loads, validates, resets, and advances LevelConfig ScriptableObjects
    /// using BoardView, BlockManager, and WaterTransferRunner.
    /// </summary>
    public sealed class LevelManager : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private BoardView boardView;
        [SerializeField] private BlockManager blockManager;
        [SerializeField] private WaterTransferRunner waterTransferRunner;

        [Header("Levels")]
        [SerializeField] private List<LevelConfig> levels = new List<LevelConfig>();

        private readonly WaterReceiverRegistry _receiverRegistry = new WaterReceiverRegistry();

        public int CurrentLevelIndex { get; private set; } = -1;
        public LevelConfig CurrentLevel { get; private set; }
        public int LevelCount => levels != null ? levels.Count : 0;
        public bool HasNextLevel => levels != null && CurrentLevelIndex >= 0 && CurrentLevelIndex + 1 < levels.Count;
        public WaterReceiverRegistry ReceiverRegistry => _receiverRegistry;

        public event Action<LevelConfig> OnLevelLoaded;
        public event Action OnAllLevelsCompleted;

        public void Configure(
            BoardView board,
            BlockManager manager,
            WaterTransferRunner runner,
            IEnumerable<LevelConfig> levelConfigs = null)
        {
            boardView = board;
            blockManager = manager;
            waterTransferRunner = runner;
            if (levelConfigs != null)
            {
                levels = new List<LevelConfig>(levelConfigs);
            }
        }

        public bool LoadLevel(int index)
        {
            if (levels == null || index < 0 || index >= levels.Count)
            {
                Debug.LogWarning($"[LevelManager] Level index {index} is out of range (count: {LevelCount}).");
                return false;
            }

            LevelConfig config = levels[index];
            if (!LoadLevel(config))
            {
                return false;
            }

            CurrentLevelIndex = index;
            return true;
        }

        public bool LoadLevel(LevelConfig config)
        {
            if (config == null)
            {
                Debug.LogError("[LevelManager] Cannot load a null LevelConfig.");
                return false;
            }

            if (boardView == null || blockManager == null)
            {
                Debug.LogError("[LevelManager] BoardView and BlockManager must be assigned before loading a level.");
                return false;
            }

            if (!config.Validate(out List<string> errors))
            {
                Debug.LogError($"[LevelManager] Invalid LevelConfig '{config.name}':\n- {string.Join("\n- ", errors)}");
                return false;
            }

            waterTransferRunner?.StopActiveTransfers();

            boardView.Configure(config.BoardWidth, config.BoardHeight, config.CellSize);
            blockManager.Initialize(boardView.Grid, boardView.Occupancy);
            blockManager.ClearAllBlocks();
            _receiverRegistry.Clear();

            IReadOnlyList<BlockData> blockDatas = config.Blocks;
            for (int i = 0; i < blockDatas.Count; i++)
            {
                if (!blockManager.TryCreateBlock(blockDatas[i], out _))
                {
                    Debug.LogError($"[LevelManager] Failed to spawn Block {blockDatas[i].Id} while loading Level {config.LevelId}. Rolling back.");
                    blockManager.ClearAllBlocks();
                    _receiverRegistry.Clear();
                    return false;
                }
            }

            if (!_receiverRegistry.TryRegisterAllFromBlocks(blockManager.ActiveBlocks.Values))
            {
                Debug.LogError($"[LevelManager] Failed to register Receivers for Level {config.LevelId}.");
                blockManager.ClearAllBlocks();
                _receiverRegistry.Clear();
                return false;
            }

            waterTransferRunner?.ResetRunner();

            CurrentLevel = config;
            OnLevelLoaded?.Invoke(config);
            return true;
        }

        /// <summary>
        /// Completely reconstructs the current level from its LevelConfig,
        /// recreating any Storage Tanks removed during gameplay.
        /// </summary>
        public bool ResetCurrentLevel()
        {
            if (CurrentLevel == null)
            {
                Debug.LogWarning("[LevelManager] No active level to reset.");
                return false;
            }

            return LoadLevel(CurrentLevel);
        }

        /// <summary>
        /// Loads the next configured level if available; safely emits OnAllLevelsCompleted otherwise.
        /// </summary>
        public bool LoadNextLevel()
        {
            if (!HasNextLevel)
            {
                Debug.Log("[LevelManager] No next level configured. All configured levels completed.");
                OnAllLevelsCompleted?.Invoke();
                return false;
            }

            return LoadLevel(CurrentLevelIndex + 1);
        }
    }
}
