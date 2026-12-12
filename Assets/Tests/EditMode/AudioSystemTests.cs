using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Game;
using WaterBlocks.Input;
using WaterBlocks.Level;
using WaterBlocks.Puzzle;
using WaterBlocks.UI;
using Object = UnityEngine.Object;

namespace WaterBlocks.Tests.EditMode
{
    [TestFixture]
    public sealed class AudioSystemTests
    {
        private static readonly Vector2Int[] Shape1x1 = { Vector2Int.zero };

        private AudioClip _dummyClip;
        private AudioClip _dummyBgm;

        [SetUp]
        public void SetUp()
        {
            _dummyClip = AudioClip.Create("TestSfx", 64, 1, 44100, false);
            _dummyBgm = AudioClip.Create("TestBgm", 64, 1, 44100, false);
        }

        [TearDown]
        public void TearDown()
        {
            if (_dummyClip != null)
            {
                Object.DestroyImmediate(_dummyClip);
            }

            if (_dummyBgm != null)
            {
                Object.DestroyImmediate(_dummyBgm);
            }
        }

        [Test]
        public void AudioManager_RespondsToInputEvents_SelectMoveAndInvalidMove()
        {
            var root = new GameObject("AudioInputRoot");
            try
            {
                var camGo = new GameObject("Cam");
                camGo.transform.SetParent(root.transform);
                Camera cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                cam.pixelRect = new Rect(0, 0, 1080, 1920);
                cam.transform.position = new Vector3(2f, 2f, -10f);

                var board = new GameObject("Board").AddComponent<BoardView>();
                board.transform.SetParent(root.transform);
                board.Configure(4, 5, 1f);

                var manager = new GameObject("BlockManager").AddComponent<BlockManager>();
                manager.transform.SetParent(root.transform);
                manager.Initialize(board.Grid, board.Occupancy);

                var input = new GameObject("Input").AddComponent<BlockInputController>();
                input.transform.SetParent(root.transform);
                input.ConfigureReferences(cam, board, manager);

                var audio = new GameObject("AudioManager").AddComponent<AudioManager>();
                audio.transform.SetParent(root.transform);
                audio.Configure(null, input, null, null);
                AssignAllDummyClips(audio);

                var data = new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Horizontal);
                Assert.IsTrue(manager.TryCreateBlock(data, out _));

                // Select
                Assert.IsTrue(input.ProcessPointerDown(GridToScreen(cam, board.Grid, new Vector2Int(0, 0))));
                Assert.AreEqual("Select", audio.LastPlayedSound);
                Assert.AreEqual(1, audio.PlayCount);

                // Valid horizontal move
                Assert.IsTrue(input.ProcessPointerMove(GridToScreen(cam, board.Grid, new Vector2Int(1, 0))));
                Assert.AreEqual("Move", audio.LastPlayedSound);
                Assert.AreEqual(2, audio.PlayCount);

                // Invalid vertical move on Horizontal block
                Assert.IsFalse(input.ProcessPointerMove(GridToScreen(cam, board.Grid, new Vector2Int(1, 1))));
                Assert.AreEqual("InvalidMove", audio.LastPlayedSound);
                Assert.AreEqual(3, audio.PlayCount);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AudioManager_RespondsToWaterEvents_TransferStorageRemoveAndReceiverComplete()
        {
            var root = new GameObject("AudioWaterRoot");
            try
            {
                var grid = new BoardGrid(4, 5);
                var occupancy = new GridOccupancy(grid);

                var manager = new GameObject("BlockManager").AddComponent<BlockManager>();
                manager.transform.SetParent(root.transform);
                manager.Initialize(grid, occupancy);

                var runner = new GameObject("Runner").AddComponent<WaterTransferRunner>();
                runner.transform.SetParent(root.transform);
                runner.Configure(manager, animationDuration: 0f, enableDiagnostics: false);

                var audio = new GameObject("AudioManager").AddComponent<AudioManager>();
                audio.transform.SetParent(root.transform);
                audio.Configure(null, null, runner, null);
                AssignAllDummyClips(audio);

                Assert.IsTrue(manager.TryCreateBlock(
                    new BlockData(1, new Vector2Int(1, 0), Shape1x1, Color.blue, 0f, 1f, MovementAxis.None, WaterTankType.Receiver),
                    out _));
                Assert.IsTrue(manager.TryCreateBlock(
                    new BlockData(2, new Vector2Int(0, 0), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage),
                    out _));

                IEnumerator flow = runner.CreateSequentialChainEnumerator();
                Assert.IsTrue(flow.MoveNext());
                Assert.AreEqual("WaterTransfer", audio.LastPlayedSound);
                Assert.AreEqual(1, audio.PlayCount);

                Assert.IsFalse(flow.MoveNext());
                Assert.AreEqual("ReceiverComplete", audio.LastPlayedSound);
                Assert.AreEqual(3, audio.PlayCount); // WaterTransfer -> StorageRemove -> ReceiverComplete
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AudioManager_RespondsToLevelCompleteAndHudButtonEvents()
        {
            var root = new GameObject("AudioGameHudRoot");
            LevelConfig level1 = ScriptableObject.CreateInstance<LevelConfig>();
            LevelConfig level2 = ScriptableObject.CreateInstance<LevelConfig>();

            try
            {
                level1.Configure(1, "Level 1", "", 4, 5, 1f, new[]
                {
                    new BlockData(1, new Vector2Int(1, 0), Shape1x1, Color.blue, 0f, 1f, MovementAxis.None, WaterTankType.Receiver),
                    new BlockData(2, new Vector2Int(0, 0), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage)
                });
                level2.Configure(2, "Level 2", "", 4, 5, 1f, new[]
                {
                    new BlockData(1, new Vector2Int(1, 0), Shape1x1, Color.cyan, 0f, 1f, MovementAxis.None, WaterTankType.Receiver),
                    new BlockData(2, new Vector2Int(0, 0), Shape1x1, Color.cyan, 1f, 1f, MovementAxis.Both, WaterTankType.Storage)
                });

                var board = new GameObject("Board").AddComponent<BoardView>();
                board.transform.SetParent(root.transform);

                var blockMgr = new GameObject("BlockManager").AddComponent<BlockManager>();
                blockMgr.transform.SetParent(root.transform);

                var runner = new GameObject("Runner").AddComponent<WaterTransferRunner>();
                runner.transform.SetParent(root.transform);
                runner.Configure(blockMgr, animationDuration: 0f, enableDiagnostics: false);

                var hud = new GameObject("HUD").AddComponent<HUDController>();
                hud.transform.SetParent(root.transform);
                var successPanel = new GameObject("SuccessPanel");
                successPanel.transform.SetParent(hud.transform);
                var levelLabel = new GameObject("LevelLabel").AddComponent<Text>();
                levelLabel.transform.SetParent(hud.transform);
                var tutorial = new GameObject("Tutorial").AddComponent<Text>();
                tutorial.transform.SetParent(hud.transform);
                var resetBtn = new GameObject("Reset").AddComponent<Button>();
                resetBtn.transform.SetParent(hud.transform);
                var continueBtn = new GameObject("Continue").AddComponent<Button>();
                continueBtn.transform.SetParent(hud.transform);
                hud.ConfigureReferences(levelLabel, tutorial, resetBtn, successPanel, continueBtn);

                var levelMgr = new GameObject("LevelMgr").AddComponent<LevelManager>();
                levelMgr.transform.SetParent(root.transform);
                levelMgr.Configure(board, blockMgr, runner, new[] { level1, level2 });

                var gameMgr = new GameObject("GameMgr").AddComponent<GameManager>();
                gameMgr.transform.SetParent(root.transform);
                gameMgr.Configure(levelMgr, blockMgr, null, runner, hud, autoLoadOnStart: false);

                var audio = new GameObject("AudioManager").AddComponent<AudioManager>();
                audio.transform.SetParent(root.transform);
                audio.Configure(gameMgr, null, runner, hud);
                AssignAllDummyClips(audio);

                Assert.IsTrue(gameMgr.StartFirstLevel());

                IEnumerator flow = runner.CreateSequentialChainEnumerator();
                while (flow.MoveNext())
                {
                }

                Assert.AreEqual(GameState.LevelComplete, gameMgr.CurrentState);
                Assert.AreEqual("LevelSuccess", audio.LastPlayedSound);
                int countAfterWin = audio.PlayCount;

                continueBtn.onClick.Invoke();
                Assert.AreEqual("UiClick", audio.LastPlayedSound);
                Assert.AreEqual(countAfterWin + 1, audio.PlayCount);

                resetBtn.onClick.Invoke();
                Assert.AreEqual("UiClick", audio.LastPlayedSound);
                Assert.AreEqual(countAfterWin + 2, audio.PlayCount);
            }
            finally
            {
                Object.DestroyImmediate(level1);
                Object.DestroyImmediate(level2);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AudioManager_ToggleMute_SuppressesSfxUpdatesHudLabelAndMutesBgm()
        {
            var root = new GameObject("AudioMuteRoot");
            try
            {
                var hud = new GameObject("HUD").AddComponent<HUDController>();
                hud.transform.SetParent(root.transform);
                var soundBtn = new GameObject("SoundBtn").AddComponent<Button>();
                soundBtn.transform.SetParent(hud.transform);
                var soundLabel = new GameObject("SoundLabel").AddComponent<Text>();
                soundLabel.transform.SetParent(soundBtn.transform);
                hud.ConfigureReferences(null, null, null, null, null, null, soundBtn, soundLabel);

                var audio = new GameObject("AudioManager").AddComponent<AudioManager>();
                audio.transform.SetParent(root.transform);
                audio.Configure(null, null, null, hud);
                AssignAllDummyClips(audio);

                Assert.IsFalse(audio.IsMuted);
                Assert.IsFalse(audio.BgmSource.mute);
                Assert.AreEqual("SOUND", soundLabel.text);

                // Mute via HUD button
                soundBtn.onClick.Invoke();
                Assert.IsTrue(audio.IsMuted);
                Assert.IsTrue(audio.BgmSource.mute);
                Assert.AreEqual("MUTE", soundLabel.text);

                // SFX calls are ignored while muted
                audio.PlaySelect();
                audio.PlayMove();
                audio.PlayWaterTransfer();
                Assert.AreEqual(0, audio.PlayCount);

                // Unmute via HUD button plays click confirmation
                soundBtn.onClick.Invoke();
                Assert.IsFalse(audio.IsMuted);
                Assert.IsFalse(audio.BgmSource.mute);
                Assert.AreEqual("SOUND", soundLabel.text);
                Assert.AreEqual("UiClick", audio.LastPlayedSound);
                Assert.AreEqual(1, audio.PlayCount);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private void AssignAllDummyClips(AudioManager audio)
        {
            audio.SetClips(
                _dummyClip,
                _dummyClip,
                _dummyClip,
                _dummyClip,
                _dummyClip,
                _dummyClip,
                _dummyClip,
                _dummyClip,
                _dummyBgm);
        }

        private static Vector2 GridToScreen(Camera cam, BoardGrid grid, Vector2Int cell)
        {
            Vector3 world = grid.GridToWorld(cell);
            Vector3 screen = cam.WorldToScreenPoint(world);
            return new Vector2(screen.x, screen.y);
        }
    }
}
