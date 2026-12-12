using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Game;
using WaterBlocks.Input;
using WaterBlocks.Level;
using WaterBlocks.Puzzle;
using WaterBlocks.UI;

namespace WaterBlocks.Tests.PlayMode
{
    public sealed class Level1VerticalSlicePlayModeTests
    {
        private static readonly Vector2Int[] Shape1x1 = { Vector2Int.zero };

        private GameObject _rootGo;
        private Camera _camera;
        private BoardView _boardView;
        private BlockManager _blockManager;
        private WaterTransferRunner _runner;
        private BlockInputController _inputController;
        private LevelManager _levelManager;
        private HUDController _hudController;
        private GameManager _gameManager;
        private LevelConfig _level1;
        private LevelConfig _level2;

        [SetUp]
        public void SetUp()
        {
            _rootGo = new GameObject("VerticalSliceTestRoot");

            var camGo = new GameObject("TestCamera");
            camGo.transform.SetParent(_rootGo.transform);
            _camera = camGo.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 5f;
            _camera.pixelRect = new Rect(0, 0, 1080, 1920);
            _camera.transform.position = new Vector3(2f, 3.5f, -10f);

            var boardGo = new GameObject("Board");
            boardGo.transform.SetParent(_rootGo.transform);
            _boardView = boardGo.AddComponent<BoardView>();

            var blockMgrGo = new GameObject("BlockManager");
            blockMgrGo.transform.SetParent(_rootGo.transform);
            _blockManager = blockMgrGo.AddComponent<BlockManager>();

            var runnerGo = new GameObject("WaterTransferRunner");
            runnerGo.transform.SetParent(_rootGo.transform);
            _runner = runnerGo.AddComponent<WaterTransferRunner>();
            _runner.Configure(_blockManager, animationDuration: 0.25f, enableDiagnostics: false);

            var inputGo = new GameObject("BlockInputController");
            inputGo.transform.SetParent(_rootGo.transform);
            _inputController = inputGo.AddComponent<BlockInputController>();
            _inputController.ConfigureReferences(_camera, _boardView, _blockManager, _runner);

            // Wire WaterTransferRunner via SerializedObject-free reflection or helper?
            // Let's keep PlayMode tests cleanly wired via public Configure if needed; GameManager handles state.

            var hudGo = new GameObject("HUD");
            hudGo.transform.SetParent(_rootGo.transform);
            _hudController = hudGo.AddComponent<HUDController>();
            var successPanel = new GameObject("SuccessPanel");
            successPanel.transform.SetParent(hudGo.transform);
            successPanel.SetActive(false);
            var levelLabel = new GameObject("LevelLabel").AddComponent<Text>();
            levelLabel.transform.SetParent(hudGo.transform);
            var tutorialLabel = new GameObject("TutorialLabel").AddComponent<Text>();
            tutorialLabel.transform.SetParent(hudGo.transform);
            var resetBtn = new GameObject("ResetBtn").AddComponent<Button>();
            resetBtn.transform.SetParent(hudGo.transform);
            var continueBtn = new GameObject("ContinueBtn").AddComponent<Button>();
            continueBtn.transform.SetParent(hudGo.transform);
            _hudController.ConfigureReferences(levelLabel, tutorialLabel, resetBtn, successPanel, continueBtn);

            _level1 = ScriptableObject.CreateInstance<LevelConfig>();
            _level1.Configure(1, "Level 1", "Drag to move the blocks.", 5, 8, 1f, new[]
            {
                new BlockData(1, new Vector2Int(2, 1), Shape1x1, Color.blue, 0f, 2f, MovementAxis.None, WaterTankType.Receiver),
                new BlockData(2, new Vector2Int(0, 1), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage),
                new BlockData(3, new Vector2Int(4, 1), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage)
            });

            _level2 = ScriptableObject.CreateInstance<LevelConfig>();
            _level2.Configure(2, "Level 2", "Fill each colored block with matching water.", 5, 8, 1f, new[]
            {
                new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.blue, 0f, 1f, MovementAxis.None, WaterTankType.Receiver),
                new BlockData(2, new Vector2Int(3, 0), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage)
            });

            var levelMgrGo = new GameObject("LevelManager");
            levelMgrGo.transform.SetParent(_rootGo.transform);
            _levelManager = levelMgrGo.AddComponent<LevelManager>();
            _levelManager.Configure(_boardView, _blockManager, _runner, new[] { _level1, _level2 });

            var gameMgrGo = new GameObject("GameManager");
            gameMgrGo.transform.SetParent(_rootGo.transform);
            _gameManager = gameMgrGo.AddComponent<GameManager>();
            _gameManager.Configure(_levelManager, _blockManager, _inputController, _runner, _hudController, autoLoadOnStart: false);
        }

        [TearDown]
        public void TearDown()
        {
            if (_blockManager != null)
            {
                _blockManager.ClearAllBlocks();
            }

            Object.Destroy(_level1);
            Object.Destroy(_level2);
            Object.Destroy(_rootGo);
        }

        [UnityTest]
        public IEnumerator Level1_FullVerticalSlice_LoadDragTransferSuccessContinueAndReset()
        {
            // 1 & 2. Level 1 loads and renders blocks at configured positions
            Assert.IsTrue(_gameManager.StartFirstLevel());
            Assert.AreEqual(GameState.Playing, _gameManager.CurrentState);
            Assert.IsFalse(_hudController.IsSuccessVisible);
            Assert.AreEqual(3, _blockManager.ActiveBlockCount);

            Assert.IsTrue(_blockManager.TryGetBlockView(1, out BlockView receiverView));
            Assert.AreEqual(_boardView.Grid.GridToWorld(new Vector2Int(2, 1)), receiverView.transform.position);

            int completionEvents = 0;
            _gameManager.CompletionChecker.OnLevelCompleted += () => completionEvents++;

            // 3 & 4 & 5. Drag Block 2 from (0,1) to (1,1) adjacent to Receiver (2,1) triggers transfer while keeping input unlocked
            Assert.IsTrue(_inputController.ProcessPointerDown(GridToScreen(new Vector2Int(0, 1))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridToScreen(new Vector2Int(1, 1))));
            _inputController.ProcessPointerUp();

            Assert.IsTrue(_runner.IsResolvingChain);
            Assert.AreEqual(GameState.Resolving, _gameManager.CurrentState);
            Assert.IsTrue(_inputController.InputEnabled);

            // Wait for initial slide snap (~0.08s), then drag the transferring Storage Block 2 to (1,2) while transfer is active
            Assert.IsTrue(_blockManager.TryGetBlock(2, out BlockController transferringStorage));
            Assert.IsTrue(_blockManager.TryGetBlockView(2, out BlockView storageView));
            yield return new WaitWhile(() => storageView.IsAnimating && _runner.IsResolvingChain);

            Assert.IsTrue(_runner.IsResolvingChain);
            Assert.IsTrue(_inputController.ProcessPointerDown(GridToScreen(new Vector2Int(1, 1))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridToScreen(new Vector2Int(1, 2))));
            _inputController.ProcessPointerUp();
            Assert.AreEqual(new Vector2Int(1, 2), transferringStorage.GridOrigin);

            yield return new WaitWhile(() => _runner.IsResolvingChain);

            // Still 1 storage left -> back to Playing, Block 2 removed and its moved cell (1,2) released
            Assert.AreEqual(GameState.Playing, _gameManager.CurrentState);
            Assert.IsTrue(_inputController.InputEnabled);
            Assert.IsFalse(_hudController.IsSuccessVisible);
            Assert.IsFalse(_boardView.Occupancy.IsCellOccupied(new Vector2Int(1, 2)));
            Assert.AreEqual(2, _blockManager.ActiveBlockCount);

            // 9. Reset mid-level recreates destroyed Storage Tank 2
            Assert.IsTrue(_gameManager.RestartCurrentLevel());
            Assert.AreEqual(3, _blockManager.ActiveBlockCount);
            Assert.IsTrue(_blockManager.TryGetBlock(2, out _));

            // Complete Level 1: move both Storage blocks adjacent to Receiver (2,1)
            Assert.IsTrue(_inputController.ProcessPointerDown(GridToScreen(new Vector2Int(0, 1))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridToScreen(new Vector2Int(1, 1))));
            _inputController.ProcessPointerUp();
            Assert.IsTrue(_runner.IsResolvingChain);
            yield return new WaitWhile(() => _runner.IsResolvingChain);

            Assert.IsTrue(_inputController.ProcessPointerDown(GridToScreen(new Vector2Int(4, 1))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridToScreen(new Vector2Int(3, 1))));
            _inputController.ProcessPointerUp();
            Assert.IsTrue(_runner.IsResolvingChain);
            yield return new WaitWhile(() => _runner.IsResolvingChain);

            // 6 & 7. SUCCESS appears only after completion and triggers once
            Assert.AreEqual(GameState.LevelComplete, _gameManager.CurrentState);
            Assert.IsFalse(_inputController.InputEnabled);
            Assert.IsTrue(_hudController.IsSuccessVisible);
            Assert.AreEqual(1, completionEvents);

            // 8. CONTINUE loads Level 2, and calling CONTINUE after last level is safe
            Assert.IsTrue(_gameManager.ContinueToNextLevel());
            Assert.AreEqual(2, _levelManager.CurrentLevel.LevelId);
            Assert.AreEqual(GameState.Playing, _gameManager.CurrentState);
            Assert.IsFalse(_hudController.IsSuccessVisible);
            Assert.IsFalse(_gameManager.ContinueToNextLevel()); // Safe when no next level exists
        }

        private Vector2 GridToScreen(Vector2Int cell)
        {
            Vector3 world = _boardView.Grid.GridToWorld(cell);
            Vector3 screen = _camera.WorldToScreenPoint(world);
            return new Vector2(screen.x, screen.y);
        }
    }
}
