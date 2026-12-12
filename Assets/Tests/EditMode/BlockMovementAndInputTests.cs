using System.Collections;
using NUnit.Framework;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Input;
using WaterBlocks.Puzzle;

namespace WaterBlocks.Tests.EditMode
{
    [TestFixture]
    public sealed class BlockMovementAndInputTests
    {
        private static readonly Vector2Int[] Shape1x1 = { new Vector2Int(0, 0) };
        private static readonly Vector2Int[] ShapeHorizontal2 = { new Vector2Int(0, 0), new Vector2Int(1, 0) };
        private static readonly Vector2Int[] ShapeVertical2 = { new Vector2Int(0, 0), new Vector2Int(0, 1) };
        private static readonly Vector2Int[] ShapeL =
        {
            new Vector2Int(0, 0),
            new Vector2Int(0, 1),
            new Vector2Int(1, 0)
        };

        private GameObject _cameraGo;
        private Camera _camera;
        private GameObject _boardGo;
        private BoardView _boardView;
        private GameObject _managerGo;
        private BlockManager _blockManager;
        private GameObject _inputGo;
        private BlockInputController _inputController;

        [SetUp]
        public void SetUp()
        {
            _cameraGo = new GameObject("TestCamera");
            _camera = _cameraGo.AddComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = 5f;
            _camera.pixelRect = new Rect(0, 0, 1080, 1920);
            _camera.transform.position = new Vector3(2f, 3.5f, -10f);

            _boardGo = new GameObject("TestBoard");
            _boardView = _boardGo.AddComponent<BoardView>();
            _boardView.InitializeGrid();

            _managerGo = new GameObject("TestBlockManager");
            _blockManager = _managerGo.AddComponent<BlockManager>();
            _blockManager.Initialize(_boardView.Grid, _boardView.Occupancy);

            _inputGo = new GameObject("TestInputController");
            _inputController = _inputGo.AddComponent<BlockInputController>();
            _inputController.ConfigureReferences(_camera, _boardView, _blockManager);
        }

        [TearDown]
        public void TearDown()
        {
            if (_blockManager != null)
            {
                _blockManager.ClearAllBlocks();
            }

            Object.DestroyImmediate(_inputGo);
            Object.DestroyImmediate(_managerGo);
            Object.DestroyImmediate(_boardGo);
            Object.DestroyImmediate(_cameraGo);
        }

        [Test]
        public void SelectBlock_ByTouchingNonOriginCellOfLShape_SelectsCompleteBlock()
        {
            var data = new BlockData(1, new Vector2Int(1, 2), ShapeL, Color.yellow, 1f, 3f, MovementAxis.Both);
            Assert.IsTrue(_blockManager.TryCreateBlock(data, out BlockController controller));

            // Touch (2, 2), which is offset (1, 0) of the L-shape, NOT the origin (1, 2)
            Vector2 screenPos = GridCellToScreen(new Vector2Int(2, 2));
            bool selected = _inputController.ProcessPointerDown(screenPos);

            Assert.IsTrue(selected);
            Assert.AreSame(controller, _inputController.SelectedBlock);
        }

        [Test]
        public void Drag_1x1Block_MovesToValidCell_AndSyncsView()
        {
            var data = new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 1f, 2f, MovementAxis.Both);
            Assert.IsTrue(_blockManager.TryCreateBlock(data, out BlockController controller));
            Assert.IsTrue(_blockManager.TryGetBlockView(1, out BlockView view));

            Assert.IsTrue(_inputController.ProcessPointerDown(GridCellToScreen(new Vector2Int(0, 0))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridCellToScreen(new Vector2Int(2, 3))));
            _inputController.ProcessPointerUp();

            Assert.AreEqual(new Vector2Int(2, 3), controller.GridOrigin);
            Assert.AreEqual(1, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(2, 3)));
            Assert.IsFalse(_boardView.Occupancy.IsCellOccupied(new Vector2Int(0, 0)));
            Assert.AreEqual(_boardView.Grid.GridToWorld(new Vector2Int(2, 3)), view.transform.position);
        }

        [Test]
        public void Drag_HorizontalBlock_MovesHorizontally_AndRejectsVerticalMovement()
        {
            var data = new BlockData(2, new Vector2Int(1, 1), ShapeHorizontal2, Color.blue, 1f, 2f, MovementAxis.Horizontal);
            Assert.IsTrue(_blockManager.TryCreateBlock(data, out BlockController controller));

            // Touch right cell (2, 1), drag diagonally to (3, 4) -> should only move to origin (2, 1)
            Assert.IsTrue(_inputController.ProcessPointerDown(GridCellToScreen(new Vector2Int(2, 1))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridCellToScreen(new Vector2Int(3, 4))));

            Assert.AreEqual(new Vector2Int(2, 1), controller.GridOrigin);
            Assert.AreEqual(2, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(2, 1)));
            Assert.AreEqual(2, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(3, 1)));
            Assert.IsFalse(_boardView.Occupancy.IsCellOccupied(new Vector2Int(2, 4)));
        }

        [Test]
        public void Drag_VerticalBlock_MovesVertically_AndRejectsHorizontalMovement()
        {
            var data = new BlockData(3, new Vector2Int(2, 1), ShapeVertical2, Color.green, 1f, 2f, MovementAxis.Vertical);
            Assert.IsTrue(_blockManager.TryCreateBlock(data, out BlockController controller));

            // Touch top cell (2, 2), drag diagonally to (4, 5) -> should only move vertically to origin (2, 4)
            Assert.IsTrue(_inputController.ProcessPointerDown(GridCellToScreen(new Vector2Int(2, 2))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridCellToScreen(new Vector2Int(4, 5))));

            Assert.AreEqual(new Vector2Int(2, 4), controller.GridOrigin);
            Assert.AreEqual(3, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(2, 4)));
            Assert.AreEqual(3, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(2, 5)));
        }

        [Test]
        public void Drag_LShapedBlock_PreservesTouchedOffset()
        {
            var data = new BlockData(4, new Vector2Int(0, 0), ShapeL, Color.yellow, 1f, 3f, MovementAxis.Both);
            Assert.IsTrue(_blockManager.TryCreateBlock(data, out BlockController controller));

            // Touch (0, 1) which is offset (0, 1) from origin (0, 0), drag to (2, 3) -> new origin = (2, 2)
            Assert.IsTrue(_inputController.ProcessPointerDown(GridCellToScreen(new Vector2Int(0, 1))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridCellToScreen(new Vector2Int(2, 3))));

            Assert.AreEqual(new Vector2Int(2, 2), controller.GridOrigin);
            Assert.AreEqual(4, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(2, 2)));
            Assert.AreEqual(4, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(2, 3)));
            Assert.AreEqual(4, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(3, 2)));
        }

        [Test]
        public void Movement_CannotLeaveBoard_AndPreservesOriginalOccupancy()
        {
            var data = new BlockData(1, new Vector2Int(3, 6), ShapeHorizontal2, Color.cyan, 1f, 2f, MovementAxis.Both);
            Assert.IsTrue(_blockManager.TryCreateBlock(data, out BlockController controller));

            var service = new BlockMovementService(_boardView.Occupancy, _blockManager);
            Assert.IsFalse(service.TryMoveByDelta(1, new Vector2Int(1, 0))); // x=4,5 -> 5 is out of 5x8 board
            Assert.IsFalse(service.TryMoveByDelta(1, new Vector2Int(0, 2))); // y=8 -> out of 5x8 board

            Assert.AreEqual(new Vector2Int(3, 6), controller.GridOrigin);
            Assert.AreEqual(1, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(3, 6)));
            Assert.AreEqual(1, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(4, 6)));
        }

        [Test]
        public void Movement_CannotOverlapOtherBlock_AndPreservesOriginalOccupancy()
        {
            var mover = new BlockData(1, new Vector2Int(0, 0), ShapeL, Color.cyan, 1f, 3f, MovementAxis.Both);
            var blocker = new BlockData(2, new Vector2Int(2, 0), Shape1x1, Color.red, 1f, 1f, MovementAxis.None);
            Assert.IsTrue(_blockManager.TryCreateBlock(mover, out BlockController moverCtrl));
            Assert.IsTrue(_blockManager.TryCreateBlock(blocker, out _));

            var service = new BlockMovementService(_boardView.Occupancy, _blockManager);
            Assert.IsFalse(service.TryMoveByDelta(1, new Vector2Int(1, 0))); // (1,0)+(1,0) hits (2,0)

            Assert.AreEqual(new Vector2Int(0, 0), moverCtrl.GridOrigin);
            Assert.AreEqual(1, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(0, 0)));
            Assert.AreEqual(1, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(0, 1)));
            Assert.AreEqual(1, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(1, 0)));
            Assert.AreEqual(2, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(2, 0)));
        }

        [Test]
        public void Block_CanMoveRepeatedly_ToValidPositions()
        {
            var data = new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 1f, 2f, MovementAxis.Both);
            Assert.IsTrue(_blockManager.TryCreateBlock(data, out BlockController controller));

            Assert.IsTrue(_inputController.ProcessPointerDown(GridCellToScreen(new Vector2Int(0, 0))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridCellToScreen(new Vector2Int(1, 0))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridCellToScreen(new Vector2Int(1, 2))));
            Assert.IsTrue(_inputController.ProcessPointerMove(GridCellToScreen(new Vector2Int(3, 2))));
            _inputController.ProcessPointerUp();

            Assert.AreEqual(new Vector2Int(3, 2), controller.GridOrigin);
            Assert.AreEqual(1, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(3, 2)));
            Assert.AreEqual(1, _boardView.Occupancy.OccupiedCellCount);
        }

        [Test]
        public void PointerDownOverUI_DoesNotSelectBlock()
        {
            var data = new BlockData(1, new Vector2Int(1, 1), Shape1x1, Color.cyan, 1f, 2f, MovementAxis.Both);
            Assert.IsTrue(_blockManager.TryCreateBlock(data, out _));

            _inputController.IsPointerOverUiOverride = () => true;
            bool selected = _inputController.ProcessPointerDown(GridCellToScreen(new Vector2Int(1, 1)));

            Assert.IsFalse(selected);
            Assert.IsNull(_inputController.SelectedBlock);
        }

        [Test]
        public void Drag_TransferringBlock_RemainsMovableDuringTransfer_AndReleasesWhenRemoving()
        {
            var receiver = new BlockData(1, new Vector2Int(2, 1), Shape1x1, Color.blue, 0f, 2f, MovementAxis.None, WaterTankType.Receiver);
            var storage = new BlockData(2, new Vector2Int(1, 1), Shape1x1, Color.blue, 1f, 1f, MovementAxis.Both, WaterTankType.Storage);
            Assert.IsTrue(_blockManager.TryCreateBlock(receiver, out _));
            Assert.IsTrue(_blockManager.TryCreateBlock(storage, out BlockController storageCtrl));
            Assert.IsTrue(_blockManager.TryGetBlockView(2, out BlockView storageView));

            var runnerGo = new GameObject("TestRunner");
            WaterTransferRunner runner = runnerGo.AddComponent<WaterTransferRunner>();
            runner.Configure(_blockManager, animationDuration: 0f, enableDiagnostics: false);
            _inputController.ConfigureReferences(_camera, _boardView, _blockManager, runner);

            try
            {
                IEnumerator flow = runner.CreateSequentialChainEnumerator();
                Assert.IsTrue(flow.MoveNext());
                Assert.IsTrue(runner.IsResolvingChain);

                // Player can select and move the transferring block while transfer is in progress
                Assert.IsTrue(_inputController.ProcessPointerDown(GridCellToScreen(new Vector2Int(1, 1))));
                Assert.IsTrue(_inputController.ProcessPointerMove(GridCellToScreen(new Vector2Int(1, 2))));
                Assert.AreEqual(new Vector2Int(1, 2), storageCtrl.GridOrigin);
                Assert.AreEqual(2, _boardView.Occupancy.GetBlockAtCell(new Vector2Int(1, 2)));
                Assert.IsFalse(_boardView.Occupancy.IsCellOccupied(new Vector2Int(1, 1)));

                // Entering removal clears selection and prevents further movement or re-selection
                storageView.BeginRemovalVisual();
                Assert.IsTrue(storageView.IsRemoving);
                Assert.IsFalse(_inputController.ProcessPointerMove(GridCellToScreen(new Vector2Int(1, 3))));
                Assert.IsNull(_inputController.SelectedBlock);
                Assert.IsFalse(_inputController.ProcessPointerDown(GridCellToScreen(new Vector2Int(1, 2))));

                // Completing removal releases the block's updated cell (1, 2)
                Assert.IsFalse(flow.MoveNext());
                Assert.IsFalse(runner.IsResolvingChain);
                Assert.IsFalse(_blockManager.TryGetBlock(2, out _));
                Assert.IsFalse(_boardView.Occupancy.IsCellOccupied(new Vector2Int(1, 2)));
            }
            finally
            {
                Object.DestroyImmediate(runnerGo);
            }
        }

        private Vector2 GridCellToScreen(Vector2Int cell)
        {
            Vector3 world = _boardView.Grid.GridToWorld(cell);
            Vector3 screen = _camera.WorldToScreenPoint(world);
            return new Vector2(screen.x, screen.y);
        }
    }
}
