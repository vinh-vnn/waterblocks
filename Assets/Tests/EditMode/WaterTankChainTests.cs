using System.Collections;
using NUnit.Framework;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Puzzle;

namespace WaterBlocks.Tests.EditMode
{
    [TestFixture]
    public sealed class WaterTankChainTests
    {
        private static readonly Vector2Int[] Shape1x1 = { Vector2Int.zero };
        private static readonly Vector2Int[] ShapeHorizontal2 = { Vector2Int.zero, new Vector2Int(1, 0) };

        private BoardGrid _grid;
        private GridOccupancy _occupancy;
        private GameObject _managerGo;
        private BlockManager _manager;
        private WaterReceiverRegistry _registry;
        private WaterSystem _waterSystem;

        [SetUp]
        public void SetUp()
        {
            _grid = new BoardGrid(5, 8);
            _occupancy = new GridOccupancy(_grid);

            _managerGo = new GameObject("TestBlockManager");
            _manager = _managerGo.AddComponent<BlockManager>();
            _manager.Initialize(_grid, _occupancy);

            _registry = new WaterReceiverRegistry();
            _waterSystem = new WaterSystem(_manager, new WaterValidator(), enableDiagnostics: false);
        }

        [TearDown]
        public void TearDown()
        {
            if (_manager != null)
            {
                _manager.ClearAllBlocks();
            }

            Object.DestroyImmediate(_managerGo);
        }

        // Cases 1 & 3: Exactly one Receiver per color allowed; duplicate Receivers rejected
        [Test]
        public void ReceiverRegistry_AllowsOneReceiverPerColor_AndRejectsDuplicateReceiverOfSameColor()
        {
            var r1 = CreateBlock(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 0f, 5f, WaterTankType.Receiver);
            var r2 = CreateBlock(2, new Vector2Int(4, 0), Shape1x1, Color.cyan, 0f, 5f, WaterTankType.Receiver);
            var rBlue = CreateBlock(3, new Vector2Int(0, 7), Shape1x1, Color.blue, 0f, 5f, WaterTankType.Receiver);

            Assert.IsTrue(_registry.TryRegisterReceiver(r1));
            Assert.IsFalse(_registry.TryRegisterReceiver(r2));
            Assert.IsTrue(_registry.TryRegisterReceiver(rBlue));
            Assert.AreEqual(2, _registry.ReceiverCount);
        }

        // Cases 2 & 12: Multiple Storage Tanks of same color allowed; Receiver capacity validated before transfer
        [Test]
        public void MultipleStorageTanksOfSameColor_AreAllowed_AndReceiverCapacityValidatesTotal()
        {
            var receiver = CreateBlock(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 0f, 5f, WaterTankType.Receiver);
            CreateBlock(2, new Vector2Int(1, 0), Shape1x1, Color.cyan, 2f, 2f, WaterTankType.Storage);
            CreateBlock(3, new Vector2Int(2, 0), Shape1x1, Color.cyan, 3f, 3f, WaterTankType.Storage);

            Assert.IsTrue(_registry.TryRegisterReceiver(receiver));
            Assert.IsTrue(_registry.ValidateLevelCapacityForColor(_manager.ActiveBlocks.Values, Color.cyan, out float total, out float cap));
            Assert.AreEqual(5f, total, 0.0001f);
            Assert.AreEqual(5f, cap, 0.0001f);
        }

        // Case 4: Different colors cannot transfer
        [Test]
        public void DifferentColors_CannotTransfer()
        {
            var receiver = CreateBlock(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 0f, 5f, WaterTankType.Receiver);
            var wrongColorStorage = CreateBlock(2, new Vector2Int(1, 0), Shape1x1, Color.magenta, 2f, 2f, WaterTankType.Storage);
            Assert.IsTrue(_registry.TryRegisterReceiver(receiver));

            var validator = new WaterValidator();
            WaterTransferResult validation = validator.ValidateFullTransfer(wrongColorStorage, receiver);

            Assert.IsFalse(validation.Success);
            Assert.AreEqual(WaterTransferFailureReason.ColorMismatch, validation.FailureReason);
        }

        // Cases 5, 6, 7: Horizontal valid, Vertical valid, Diagonal invalid
        [Test]
        public void Adjacency_HorizontalAndVerticalAreValid_DiagonalIsInvalid()
        {
            var receiver = CreateBlock(1, new Vector2Int(1, 1), Shape1x1, Color.cyan, 0f, 5f, WaterTankType.Receiver);
            var horizontalAdj = CreateBlock(2, new Vector2Int(2, 1), Shape1x1, Color.cyan, 1f, 2f, WaterTankType.Storage);
            var verticalAdj = CreateBlock(3, new Vector2Int(1, 2), Shape1x1, Color.cyan, 1f, 2f, WaterTankType.Storage);
            var diagonalOnly = CreateBlock(4, new Vector2Int(0, 0), Shape1x1, Color.cyan, 1f, 2f, WaterTankType.Storage);

            Assert.IsTrue(WaterValidator.AreBlocksEdgeAdjacent(horizontalAdj, receiver, _occupancy));
            Assert.IsTrue(WaterValidator.AreBlocksEdgeAdjacent(verticalAdj, receiver, _occupancy));
            Assert.IsFalse(WaterValidator.AreBlocksEdgeAdjacent(diagonalOnly, receiver, _occupancy));
        }

        // Case 8: Grid adjacency is determined by occupied cells / GridOccupancy, not Transform distance
        [Test]
        public void Adjacency_UsesOccupiedGridCells_NotTransformDistance()
        {
            var receiver = CreateBlock(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 0f, 5f, WaterTankType.Receiver);
            var gridAdjacent = CreateBlock(2, new Vector2Int(1, 0), Shape1x1, Color.cyan, 1f, 2f, WaterTankType.Storage);
            var gridDistant = CreateBlock(3, new Vector2Int(4, 7), Shape1x1, Color.cyan, 1f, 2f, WaterTankType.Storage);

            Assert.IsTrue(_manager.TryGetBlockView(2, out BlockView adjView));
            Assert.IsTrue(_manager.TryGetBlockView(3, out BlockView distantView));

            // Visually move grid-adjacent block far away, and move grid-distant block right on top of receiver
            adjView.transform.position = new Vector3(1000f, 1000f, 0f);
            distantView.transform.position = Vector3.zero;

            Assert.IsTrue(WaterValidator.AreBlocksEdgeAdjacent(gridAdjacent, receiver, _occupancy));
            Assert.IsFalse(WaterValidator.AreBlocksEdgeAdjacent(gridDistant, receiver, _occupancy));
        }

        // Cases 9, 10, 14, 15: Full transfer, Receiver accumulation, Storage removed, all cells released
        [Test]
        public void StorageTank_TransfersFullAmount_AccumulatesReceiver_AndRemovesSourceAndCells()
        {
            var receiver = CreateBlock(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 0f, 5f, WaterTankType.Receiver);
            var storage = CreateBlock(2, new Vector2Int(1, 0), ShapeHorizontal2, Color.cyan, 2.5f, 3f, WaterTankType.Storage);
            Assert.IsTrue(_registry.TryRegisterReceiver(receiver));
            Assert.IsTrue(_manager.TryGetBlockView(2, out BlockView storageView));

            bool ok = _waterSystem.TryTransferStorageToReceiver(2, _registry, out WaterTransferResult result);

            Assert.IsTrue(ok);
            Assert.AreEqual(2.5f, result.TransferredAmount, 0.0001f);
            Assert.AreEqual(2.5f, receiver.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(0f, storage.CurrentWaterAmount, 0.0001f);

            // Source disappears from BlockManager, GridOccupancy, and Scene
            Assert.IsFalse(_manager.TryGetBlock(2, out _));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(1, 0)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(2, 0)));
            Assert.IsTrue(storageView == null);
            Assert.AreEqual(1, _occupancy.OccupiedCellCount);
        }

        // Case 11: Receiver can receive water when it already contains water
        [Test]
        public void Receiver_NonEmpty_AccumulatesAdditionalWater()
        {
            var receiver = CreateBlock(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 2f, 5f, WaterTankType.Receiver);
            CreateBlock(2, new Vector2Int(1, 0), Shape1x1, Color.cyan, 3f, 3f, WaterTankType.Storage);
            Assert.IsTrue(_registry.TryRegisterReceiver(receiver));

            bool ok = _waterSystem.TryTransferStorageToReceiver(2, _registry, out _);

            Assert.IsTrue(ok);
            Assert.AreEqual(5f, receiver.CurrentWaterAmount, 0.0001f);
        }

        // Cases 12 & 13: Receiver capacity validated before transfer; Receiver never exceeds capacity (partial transfer rejected)
        [Test]
        public void Receiver_InsufficientCapacity_RejectsFullTransfer_AndNeverExceedsCapacity()
        {
            var receiver = CreateBlock(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 3f, 5f, WaterTankType.Receiver);
            var storage = CreateBlock(2, new Vector2Int(1, 0), Shape1x1, Color.cyan, 3f, 3f, WaterTankType.Storage);
            Assert.IsTrue(_registry.TryRegisterReceiver(receiver));

            bool ok = _waterSystem.TryTransferStorageToReceiver(2, _registry, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.InsufficientTargetCapacity, result.FailureReason);
            Assert.AreEqual(3f, receiver.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(3f, storage.CurrentWaterAmount, 0.0001f);
            Assert.IsTrue(_manager.TryGetBlock(2, out _));
        }

        // Case 16: Indirect Storage Tanks touching another Storage cannot bypass direct Receiver adjacency
        [Test]
        public void IndirectStorageTank_IsRejected_OnlyDirectlyAdjacentStorageCanTransfer()
        {
            var receiver = CreateBlock(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 0f, 6f, WaterTankType.Receiver);
            CreateBlock(2, new Vector2Int(1, 0), Shape1x1, Color.cyan, 2f, 2f, WaterTankType.Storage);
            CreateBlock(3, new Vector2Int(2, 0), Shape1x1, Color.cyan, 3f, 3f, WaterTankType.Storage);
            Assert.IsTrue(_registry.TryRegisterReceiver(receiver));

            // Far storage (2,0) only touches middleStorage (1,0), NOT Receiver (0,0) -> rejected
            bool farTransferred = _waterSystem.TryTransferStorageToReceiver(3, _registry, out WaterTransferResult farResult);
            Assert.IsFalse(farTransferred);
            Assert.AreEqual(WaterTransferFailureReason.NotAdjacent, farResult.FailureReason);
            Assert.AreEqual(0f, receiver.CurrentWaterAmount, 0.0001f);
            Assert.IsTrue(_manager.TryGetBlock(3, out _));

            // Middle storage (1,0) touches Receiver (0,0) directly -> transfers cleanly
            bool middleTransferred = _waterSystem.TryTransferStorageToReceiver(2, _registry, out _);
            Assert.IsTrue(middleTransferred);
            Assert.AreEqual(2f, receiver.CurrentWaterAmount, 0.0001f);
            Assert.IsFalse(_manager.TryGetBlock(2, out _));
        }

        // Case 17: Non-adjacent paths do not modify water data
        [Test]
        public void InvalidPath_DoesNotModifyWaterDataOrRemoveSource()
        {
            var receiver = CreateBlock(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 0f, 5f, WaterTankType.Receiver);
            var disconnectedStorage = CreateBlock(2, new Vector2Int(3, 3), Shape1x1, Color.cyan, 2f, 2f, WaterTankType.Storage);
            Assert.IsTrue(_registry.TryRegisterReceiver(receiver));

            bool ok = _waterSystem.TryTransferStorageToReceiver(2, _registry, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.NotAdjacent, result.FailureReason);
            Assert.AreEqual(0f, receiver.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(2f, disconnectedStorage.CurrentWaterAmount, 0.0001f);
            Assert.IsTrue(_manager.TryGetBlock(2, out _));
            Assert.IsTrue(_occupancy.IsCellOccupied(new Vector2Int(3, 3)));
        }

        // Cases 18, 19, 20, 21: Simultaneous direct-adjacent transfer, non-adjacent ignored, overlap prevention, and full Receiver removal
        [Test]
        public void WaterTransferRunner_TransfersDirectlyAdjacentSimultaneously_RemovesFullReceiver_AndIgnoresIndirectStorage()
        {
            // Receiver at (1,0), capacity 6, initial 1
            // Left storage at (0,0) [direct] = 2, Right storage at (2,0) [direct] = 3 -> total 1+2+3 = 6 (full)
            // Indirect storage at (3,0) [touches (2,0) only, NOT Receiver] = 1 (should NOT transfer)
            var receiver = CreateBlock(1, new Vector2Int(1, 0), Shape1x1, Color.cyan, 1f, 6f, WaterTankType.Receiver);
            CreateBlock(2, new Vector2Int(0, 0), Shape1x1, Color.cyan, 2f, 2f, WaterTankType.Storage);
            CreateBlock(3, new Vector2Int(2, 0), Shape1x1, Color.cyan, 3f, 3f, WaterTankType.Storage);
            CreateBlock(4, new Vector2Int(3, 0), Shape1x1, Color.cyan, 1f, 1f, WaterTankType.Storage);

            Assert.IsTrue(_manager.TryGetBlockView(1, out BlockView receiverView));
            WaterView receiverWaterView = receiverView.gameObject.AddComponent<WaterView>();
            receiverWaterView.UpdateVisual(receiver.Water);

            var runnerGo = new GameObject("TestRunner");
            WaterTransferRunner runner = runnerGo.AddComponent<WaterTransferRunner>();
            runner.Configure(_manager, animationDuration: 0f, enableDiagnostics: false);

            int completedReceiverId = -1;
            runner.OnReceiverCompleted += id => completedReceiverId = id;

            try
            {
                IEnumerator flow = runner.CreateSequentialChainEnumerator();

                // Step 1: Both directly touching Storages (2 and 3) transfer simultaneously; overlap is blocked
                Assert.IsTrue(flow.MoveNext());
                Assert.IsTrue(runner.IsResolvingChain);
                Assert.IsFalse(runner.TryTriggerConnectedTransfers());
                Assert.AreEqual(6f, receiver.CurrentWaterAmount, 0.0001f);
                Assert.AreEqual(1f, receiverWaterView.DisplayedFill, 0.0001f);

                // Completion: Emptied Storages (2, 3) AND full Receiver (1) are removed; indirect Storage (4) stays untouched
                Assert.IsFalse(flow.MoveNext());
                Assert.IsFalse(runner.IsResolvingChain);
                Assert.AreEqual(1, completedReceiverId);
                Assert.IsFalse(_manager.TryGetBlock(1, out _));
                Assert.IsFalse(_manager.TryGetBlock(2, out _));
                Assert.IsFalse(_manager.TryGetBlock(3, out _));
                Assert.IsTrue(_manager.TryGetBlock(4, out BlockController indirect));
                Assert.AreEqual(1f, indirect.CurrentWaterAmount, 0.0001f);
                Assert.AreEqual(1, _occupancy.OccupiedCellCount);
            }
            finally
            {
                Object.DestroyImmediate(runnerGo);
            }
        }

        private BlockController CreateBlock(
            int id,
            Vector2Int origin,
            Vector2Int[] shape,
            Color color,
            float initialWater,
            float capacity,
            WaterTankType tankType)
        {
            var data = new BlockData(id, origin, shape, color, initialWater, capacity, MovementAxis.Both, tankType);
            Assert.IsTrue(_manager.TryCreateBlock(data, out BlockController controller));
            return controller;
        }
    }
}
