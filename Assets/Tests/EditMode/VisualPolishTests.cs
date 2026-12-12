using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Game;
using WaterBlocks.UI;

namespace WaterBlocks.Tests.EditMode
{
    [TestFixture]
    public sealed class VisualPolishTests
    {
        private static readonly Vector2Int[] ShapeL =
        {
            new Vector2Int(0, 0),
            new Vector2Int(1, 0),
            new Vector2Int(0, 1),
            new Vector2Int(0, 2)
        };

        private static readonly Vector2Int[] Shape2x3 =
        {
            new Vector2Int(0, 0), new Vector2Int(1, 0),
            new Vector2Int(0, 1), new Vector2Int(1, 1),
            new Vector2Int(0, 2), new Vector2Int(1, 2)
        };

        [Test]
        public void BoardView_RendersExactFrameAndCells_AcrossAllLevelSizes_WithoutDuplicates()
        {
            var boardGo = new GameObject("TestBoard");
            BoardView boardView = boardGo.AddComponent<BoardView>();

            try
            {
                boardView.Configure(4, 5, 1f);
                Assert.IsTrue(boardView.HasFrameVisual);
                Assert.AreEqual(20, boardView.RenderedCellCount);

                boardView.Configure(6, 6, 1f);
                Assert.IsTrue(boardView.HasFrameVisual);
                Assert.AreEqual(36, boardView.RenderedCellCount);

                boardView.Configure(6, 8, 1f);
                Assert.IsTrue(boardView.HasFrameVisual);
                Assert.AreEqual(48, boardView.RenderedCellCount);
            }
            finally
            {
                Object.DestroyImmediate(boardGo);
            }
        }

        [Test]
        public void BlockView_MovementArrowIndicators_MatchAllowedMovementAxis()
        {
            var grid = new BoardGrid(6, 8);
            var horizGo = new GameObject("HorizBlock");
            var vertGo = new GameObject("VertBlock");
            var bothGo = new GameObject("BothBlock");

            try
            {
                BlockView horizView = horizGo.AddComponent<BlockView>();
                horizView.Initialize(new BlockController(new BlockData(
                    1, Vector2Int.zero, new[] { Vector2Int.zero, Vector2Int.up }, Color.green, 1f, 1f, MovementAxis.Horizontal)), grid);

                BlockView vertView = vertGo.AddComponent<BlockView>();
                vertView.Initialize(new BlockController(new BlockData(
                    2, Vector2Int.zero, new[] { Vector2Int.zero, Vector2Int.up }, Color.yellow, 1f, 1f, MovementAxis.Vertical)), grid);

                BlockView bothView = bothGo.AddComponent<BlockView>();
                bothView.Initialize(new BlockController(new BlockData(
                    3, Vector2Int.zero, new[] { Vector2Int.zero }, Color.cyan, 1f, 1f, MovementAxis.Both)), grid);

                Assert.IsTrue(horizView.IsArrowIndicatorVisible);
                Assert.AreEqual(MovementAxis.Horizontal, horizView.DisplayedArrowAxis);

                Assert.IsTrue(vertView.IsArrowIndicatorVisible);
                Assert.AreEqual(MovementAxis.Vertical, vertView.DisplayedArrowAxis);

                Assert.IsFalse(bothView.IsArrowIndicatorVisible);
            }
            finally
            {
                Object.DestroyImmediate(horizGo);
                Object.DestroyImmediate(vertGo);
                Object.DestroyImmediate(bothGo);
            }
        }

        [Test]
        public void BlockView_SelectionFeedback_TogglesVisualStateWithoutChangingLogicalOrigin()
        {
            var grid = new BoardGrid(5, 8);
            var go = new GameObject("SelectableBlock");
            BlockView view = go.AddComponent<BlockView>();
            var controller = new BlockController(new BlockData(
                10, new Vector2Int(2, 3), ShapeL, Color.blue, 1f, 2f, MovementAxis.Both));

            try
            {
                view.Initialize(controller, grid);
                Assert.IsFalse(view.IsSelected);
                Assert.IsFalse(view.IsSelectionOutlineVisible);

                view.SetSelected(true);
                Assert.IsTrue(view.IsSelected);
                Assert.IsTrue(view.IsSelectionOutlineVisible);
                Assert.AreEqual(new Vector2Int(2, 3), controller.GridOrigin);

                view.SetSelected(false);
                Assert.IsFalse(view.IsSelected);
                Assert.IsFalse(view.IsSelectionOutlineVisible);
                Assert.AreEqual(new Vector2Int(2, 3), controller.GridOrigin);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WaterView_MultiCellAndLShapedMasks_SyncFillWithWaterData()
        {
            var grid = new BoardGrid(6, 8);
            var blockGo = new GameObject("LBlock");
            BlockView blockView = blockGo.AddComponent<BlockView>();
            var waterChild = new GameObject("Water");
            waterChild.transform.SetParent(blockGo.transform, false);
            WaterView waterView = waterChild.AddComponent<WaterView>();

            try
            {
                var ctrl = new BlockController(new BlockData(
                    5, new Vector2Int(0, 0), ShapeL, Color.red, 1.5f, 3f, MovementAxis.Both, WaterTankType.Receiver));
                blockView.Initialize(ctrl, grid);

                Assert.AreEqual(4, waterView.MaskCount);
                Assert.AreEqual(3, waterView.BridgeMaskCount);
                Assert.AreSame(waterView, blockView.WaterView);
                Assert.AreEqual(0.5f, waterView.DisplayedFill, 0.0001f);
                Assert.IsFalse(waterView.IsEmptyVisual);
                Assert.IsFalse(waterView.IsFullVisual);

                ctrl.SetWaterAmount(0f);
                waterView.UpdateVisual(ctrl.Water);
                Assert.IsTrue(waterView.IsEmptyVisual);

                ctrl.SetWaterAmount(3f);
                waterView.UpdateVisual(ctrl.Water);
                Assert.IsTrue(waterView.IsFullVisual);

                // Verify 2x3 shape updates mask count and bridge count cleanly
                var rectCtrl = new BlockController(new BlockData(
                    6, new Vector2Int(0, 0), Shape2x3, Color.cyan, 2f, 2f, MovementAxis.Both, WaterTankType.Storage));
                blockView.Initialize(rectCtrl, grid);
                Assert.AreEqual(6, waterView.MaskCount);
                Assert.AreEqual(7, waterView.BridgeMaskCount);
                Assert.IsTrue(waterView.IsFullVisual);

                // Verify 1x1 shape has zero bridges
                var singleCtrl = new BlockController(new BlockData(
                    7, new Vector2Int(0, 0), new[] { Vector2Int.zero }, Color.blue, 1f, 1f));
                blockView.Initialize(singleCtrl, grid);
                Assert.AreEqual(1, waterView.MaskCount);
                Assert.AreEqual(0, waterView.BridgeMaskCount);
            }
            finally
            {
                Object.DestroyImmediate(blockGo);
            }
        }

        [Test]
        public void GameManager_IgnoresHandleChainCompleted_WhenStateIsNotResolving()
        {
            var gameGo = new GameObject("GameManager");
            var blockMgrGo = new GameObject("BlockManager");
            GameManager gameManager = gameGo.AddComponent<GameManager>();
            BlockManager blockManager = blockMgrGo.AddComponent<BlockManager>();

            try
            {
                gameManager.Configure(null, blockManager, null, null, null, autoLoadOnStart: false);
                Assert.AreEqual(GameState.Loading, gameManager.CurrentState);

                gameManager.HandleChainCompleted();
                Assert.AreEqual(GameState.Loading, gameManager.CurrentState);
            }
            finally
            {
                Object.DestroyImmediate(gameGo);
                Object.DestroyImmediate(blockMgrGo);
            }
        }

        [Test]
        public void HUDController_ShowSuccessAndTestComplete_UpdatesTitleAndContinueButton()
        {
            var hudGo = new GameObject("HUD");
            HUDController hud = hudGo.AddComponent<HUDController>();
            var successPanel = new GameObject("SuccessPanel");
            successPanel.transform.SetParent(hudGo.transform);
            var titleText = new GameObject("SUCCESS").AddComponent<Text>();
            titleText.transform.SetParent(successPanel.transform);
            var continueBtn = new GameObject("ContinueButton").AddComponent<Button>();
            continueBtn.transform.SetParent(successPanel.transform);
            var levelLabel = new GameObject("LevelLabel").AddComponent<Text>();
            levelLabel.transform.SetParent(hudGo.transform);
            var tutorialLabel = new GameObject("TutorialText").AddComponent<Text>();
            tutorialLabel.transform.SetParent(hudGo.transform);
            var resetBtn = new GameObject("ResetButton").AddComponent<Button>();
            resetBtn.transform.SetParent(hudGo.transform);

            try
            {
                hud.ConfigureReferences(levelLabel, tutorialLabel, resetBtn, successPanel, continueBtn);
                var soField = typeof(HUDController).GetField("successTitleText",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                soField?.SetValue(hud, titleText);

                hud.ShowLevelInfo("Level 1", "Drag to move the blocks.");
                Assert.IsFalse(hud.IsSuccessVisible);

                hud.ShowSuccess();
                Assert.IsTrue(hud.IsSuccessVisible);
                Assert.AreEqual("SUCCESS", titleText.text);
                Assert.IsTrue(continueBtn.gameObject.activeSelf);

                hud.ShowAllLevelsComplete();
                Assert.IsTrue(hud.IsSuccessVisible);
                Assert.AreEqual("TEST COMPLETE", titleText.text);
                Assert.IsFalse(continueBtn.gameObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(hudGo);
            }
        }

        [Test]
        public void HUDController_ShowAllLevelsComplete_WithSeparatePanel_ResetsOwnTitleScaleWithoutTouchingSuccessTitle()
        {
            var hudGo = new GameObject("HUD");
            HUDController hud = hudGo.AddComponent<HUDController>();
            var successPanel = new GameObject("SuccessPanel");
            successPanel.transform.SetParent(hudGo.transform);
            var successTitle = new GameObject("SuccessTitle").AddComponent<Text>();
            successTitle.transform.SetParent(successPanel.transform);
            successTitle.transform.localScale = Vector3.one * 1.25f;
            var continueBtn = new GameObject("ContinueButton").AddComponent<Button>();
            continueBtn.transform.SetParent(successPanel.transform);

            var allPanel = new GameObject("AllCompletePanel");
            allPanel.transform.SetParent(hudGo.transform);
            allPanel.SetActive(false);
            var allTitle = new GameObject("AllTitle").AddComponent<Text>();
            allTitle.transform.SetParent(allPanel.transform);
            allTitle.transform.localScale = Vector3.one * 0.5f;

            var levelLabel = new GameObject("LevelLabel").AddComponent<Text>();
            levelLabel.transform.SetParent(hudGo.transform);
            var tutorialLabel = new GameObject("TutorialText").AddComponent<Text>();
            tutorialLabel.transform.SetParent(hudGo.transform);
            var resetBtn = new GameObject("ResetButton").AddComponent<Button>();
            resetBtn.transform.SetParent(hudGo.transform);

            try
            {
                hud.ConfigureReferences(levelLabel, tutorialLabel, resetBtn, successPanel, continueBtn, allPanel);
                typeof(HUDController).GetField("successTitleText",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.SetValue(hud, successTitle);

                hud.ShowAllLevelsComplete();

                Assert.IsFalse(hud.IsSuccessVisible);
                Assert.IsTrue(allPanel.activeSelf);
                Assert.AreEqual(Vector3.one, allTitle.transform.localScale);
                Assert.AreEqual(Vector3.one * 1.25f, successTitle.transform.localScale);
            }
            finally
            {
                Object.DestroyImmediate(hudGo);
            }
        }
    }
}
