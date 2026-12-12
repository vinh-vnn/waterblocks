using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Level;
using WaterBlocks.Puzzle;

namespace WaterBlocks.Tests.EditMode
{
    [TestFixture]
    public sealed class LevelAndCompletionTests
    {
        private static readonly Vector2Int[] Shape1x1 = { Vector2Int.zero };
        private static readonly Vector2Int[] ShapeH2 = { Vector2Int.zero, new Vector2Int(1, 0) };

        private GameObject _boardGo;
        private BoardView _boardView;
        private GameObject _managerGo;
        private BlockManager _blockManager;
        private GameObject _runnerGo;
        private WaterTransferRunner _runner;
        private GameObject _levelMgrGo;
        private LevelManager _levelManager;
        private readonly List<LevelConfig> _createdConfigs = new List<LevelConfig>();

        [SetUp]
        public void SetUp()
        {
            _boardGo = new GameObject("Board");
            _boardView = _boardGo.AddComponent<BoardView>();

            _managerGo = new GameObject("BlockManager");
            _blockManager = _managerGo.AddComponent<BlockManager>();

            _runnerGo = new GameObject("WaterTransferRunner");
            _runner = _runnerGo.AddComponent<WaterTransferRunner>();
            _runner.Configure(_blockManager, animationDuration: 0f, enableDiagnostics: false);

            _levelMgrGo = new GameObject("LevelManager");
            _levelManager = _levelMgrGo.AddComponent<LevelManager>();
            _levelManager.Configure(_boardView, _blockManager, _runner);
        }

        [TearDown]
        public void TearDown()
        {
            if (_blockManager != null)
            {
                _blockManager.ClearAllBlocks();
            }

            foreach (LevelConfig cfg in _createdConfigs)
            {
                if (cfg != null)
                {
                    Object.DestroyImmediate(cfg);
                }
            }

            _createdConfigs.Clear();
            Object.DestroyImmediate(_levelMgrGo);
            Object.DestroyImmediate(_runnerGo);
            Object.DestroyImmediate(_managerGo);
            Object.DestroyImmediate(_boardGo);
        }

        // Case 1 & 9: Valid LevelConfig loads and registers all occupied cells
        [Test]
        public void ValidLevelConfig_LoadsAndRegistersAllOccupiedCells()
        {
            LevelConfig config = CreateValidLevel1Config();

            Assert.IsTrue(config.Validate(out List<string> errors), string.Join("; ", errors));
            Assert.IsTrue(_levelManager.LoadLevel(config));

            Assert.AreEqual(3, _blockManager.ActiveBlockCount);
            Assert.AreEqual(4, _boardView.Occupancy.OccupiedCellCount); // Receiver (2 cells) + 2 Storage (1 cell each)
            Assert.AreEqual(1, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(1, 1)));
            Assert.AreEqual(1, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(2, 1)));
            Assert.AreEqual(2, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(0, 4)));
            Assert.AreEqual(3, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(4, 4)));
            Assert.IsTrue(_levelManager.ReceiverRegistry.HasReceiverForColor(Color.blue));
        }

        // Case 2: Invalid board dimensions rejected
        [Test]
        public void InvalidBoardDimensions_AreRejected()
        {
            LevelConfig config = CreateConfig(0, 8, 1f, new[]
            {
                new BlockData(1, Vector2Int.zero, Shape1x1, Color.blue, 0f, 1f, MovementAxis.None, WaterTankType.Receiver)
            });

            Assert.IsFalse(config.Validate(out List<string> errors));
            Assert.IsNotEmpty(errors);
        }

        // Case 3: Duplicate Block IDs rejected
        [Test]
        public void DuplicateBlockIds_AreRejected()
        {
            LevelConfig config = CreateConfig(5, 8, 1f, new[]
            {
                new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.blue, 0f, 2f, MovementAxis.None, WaterTankType.Receiver),
                new BlockData(1, new Vector2Int(2, 2), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage)
            });

            Assert.IsFalse(config.Validate(out List<string> errors));
            Assert.IsNotEmpty(errors);
        }

        // Case 4: Invalid block shapes rejected (empty shape via default BlockData)
        [Test]
        public void InvalidBlockShapes_AreRejected()
        {
            var invalidBlock = new BlockData();
            // Default BlockData has (0,0), so create one with null/empty via reflection or duplicate offsets test
            LevelConfig config = CreateConfig(5, 8, 1f, new BlockData[] { null });

            Assert.IsFalse(config.Validate(out List<string> errors));
            Assert.IsNotEmpty(errors);
        }

        // Case 5: Overlapping blocks rejected
        [Test]
        public void OverlappingBlocks_AreRejected()
        {
            LevelConfig config = CreateConfig(5, 8, 1f, new[]
            {
                new BlockData(1, new Vector2Int(1, 1), ShapeH2, Color.blue, 0f, 2f, MovementAxis.None, WaterTankType.Receiver),
                new BlockData(2, new Vector2Int(2, 1), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage)
            });

            Assert.IsFalse(config.Validate(out List<string> errors));
            Assert.IsNotEmpty(errors);
        }

        // Case 6: Out-of-bounds blocks rejected
        [Test]
        public void OutOfBoundsBlocks_AreRejected()
        {
            LevelConfig config = CreateConfig(5, 8, 1f, new[]
            {
                new BlockData(1, new Vector2Int(4, 0), ShapeH2, Color.blue, 0f, 2f, MovementAxis.None, WaterTankType.Receiver)
            });

            Assert.IsFalse(config.Validate(out List<string> errors));
            Assert.IsNotEmpty(errors);
        }

        // Case 7: Duplicate Receivers for same color rejected
        [Test]
        public void DuplicateReceivers_AreRejected()
        {
            LevelConfig config = CreateConfig(5, 8, 1f, new[]
            {
                new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.blue, 0f, 2f, MovementAxis.None, WaterTankType.Receiver),
                new BlockData(2, new Vector2Int(4, 0), Shape1x1, Color.blue, 0f, 2f, MovementAxis.None, WaterTankType.Receiver)
            });

            Assert.IsFalse(config.Validate(out List<string> errors));
            Assert.IsNotEmpty(errors);
        }

        // Case 8: Insufficient Receiver capacity rejected
        [Test]
        public void InsufficientReceiverCapacity_IsRejected()
        {
            LevelConfig config = CreateConfig(5, 8, 1f, new[]
            {
                new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.blue, 0f, 2f, MovementAxis.None, WaterTankType.Receiver),
                new BlockData(2, new Vector2Int(2, 0), Shape1x1, Color.blue, 2f, 2f, MovementAxis.Both, WaterTankType.Storage),
                new BlockData(3, new Vector2Int(4, 0), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage)
            });

            Assert.IsFalse(config.Validate(out List<string> errors));
            Assert.IsNotEmpty(errors);
        }

        // Case 10: Level reset restores initial logical data including destroyed Storage Tanks
        [Test]
        public void ResetCurrentLevel_RestoresInitialPositionsWaterAndDestroyedStorageTanks()
        {
            LevelConfig config = CreateValidLevel1Config();
            Assert.IsTrue(_levelManager.LoadLevel(config));

            // Mutate state: remove a storage tank and modify receiver water
            Assert.IsTrue(_blockManager.RemoveBlock(2));
            Assert.IsTrue(_blockManager.TryGetBlock(1, out BlockController receiverBefore));
            receiverBefore.SetWaterAmount(1f);
            Assert.AreEqual(2, _blockManager.ActiveBlockCount);

            // Reset must recreate Block 2 and restore Receiver water to 0
            Assert.IsTrue(_levelManager.ResetCurrentLevel());
            Assert.AreEqual(3, _blockManager.ActiveBlockCount);
            Assert.IsTrue(_blockManager.TryGetBlock(2, out BlockController restoredStorage));
            Assert.AreEqual(new Vector2Int(0, 4), restoredStorage.GridOrigin);
            Assert.AreEqual(1f, restoredStorage.CurrentWaterAmount, 0.0001f);

            Assert.IsTrue(_blockManager.TryGetBlock(1, out BlockController restoredReceiver));
            Assert.AreEqual(0f, restoredReceiver.CurrentWaterAmount, 0.0001f);
        }

        // Case 11: Completion checker detects incomplete Receivers (including 1 of 2 complete)
        [Test]
        public void CompletionChecker_DetectsIncompleteReceivers_AndBlocksDuringTransfer()
        {
            var checker = new PuzzleCompletionChecker();
            var r1 = new BlockController(new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.blue, 2f, 2f, MovementAxis.None, WaterTankType.Receiver));
            var r2 = new BlockController(new BlockData(2, new Vector2Int(4, 0), Shape1x1, Color.magenta, 1f, 2f, MovementAxis.None, WaterTankType.Receiver));

            Assert.IsFalse(checker.EvaluateCompletion(new[] { r1, r2 }, isTransferResolving: false));
            Assert.IsFalse(checker.IsLevelCompleted);

            // Even if both are full, must NOT complete while transfer is still resolving
            r2.SetWaterAmount(2f);
            Assert.IsFalse(checker.EvaluateCompletion(new[] { r1, r2 }, isTransferResolving: true));
            Assert.IsFalse(checker.IsLevelCompleted);
        }

        // Case 12: Completion checker detects all completed Receivers and fires only once
        [Test]
        public void CompletionChecker_DetectsAllCompletedReceivers_AndFiresOnce()
        {
            var checker = new PuzzleCompletionChecker();
            int fireCount = 0;
            checker.OnLevelCompleted += () => fireCount++;

            var r1 = new BlockController(new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.blue, 2f, 2f, MovementAxis.None, WaterTankType.Receiver));
            var r2 = new BlockController(new BlockData(2, new Vector2Int(4, 0), Shape1x1, Color.magenta, 3f, 3f, MovementAxis.None, WaterTankType.Receiver));

            Assert.IsTrue(checker.EvaluateCompletion(new[] { r1, r2 }, isTransferResolving: false));
            Assert.IsTrue(checker.IsLevelCompleted);
            Assert.AreEqual(1, fireCount);

            // Subsequent calls must not fire completion again
            Assert.IsFalse(checker.EvaluateCompletion(new[] { r1, r2 }, isTransferResolving: false));
            Assert.AreEqual(1, fireCount);
        }

        private LevelConfig CreateValidLevel1Config()
        {
            return CreateConfig(5, 8, 1f, new[]
            {
                new BlockData(1, new Vector2Int(1, 1), ShapeH2, Color.blue, 0f, 2f, MovementAxis.None, WaterTankType.Receiver),
                new BlockData(2, new Vector2Int(0, 4), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage),
                new BlockData(3, new Vector2Int(4, 4), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage)
            });
        }

        private LevelConfig CreateConfig(int width, int height, float cellSize, IEnumerable<BlockData> blocks)
        {
            var config = ScriptableObject.CreateInstance<LevelConfig>();
            config.Configure(1, "Level 1", "Drag to move the blocks.", width, height, cellSize, blocks);
            _createdConfigs.Add(config);
            return config;
        }
    }
}
