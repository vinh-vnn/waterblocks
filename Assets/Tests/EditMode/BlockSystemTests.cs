using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using Object = UnityEngine.Object;

namespace WaterBlocks.Tests.EditMode
{
    [TestFixture]
    public sealed class BlockSystemTests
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

        private BoardGrid _grid;
        private GridOccupancy _occupancy;
        private GameObject _managerGo;
        private BlockManager _manager;

        [SetUp]
        public void SetUp()
        {
            _grid = new BoardGrid(6, 6, cellSize: 1.5f, worldOrigin: new Vector2(-3f, -3f));
            _occupancy = new GridOccupancy(_grid);

            _managerGo = new GameObject("TestBlockManager");
            _manager = _managerGo.AddComponent<BlockManager>();
            _manager.Initialize(_grid, _occupancy);
        }

        [TearDown]
        public void TearDown()
        {
            if (_manager != null)
            {
                _manager.ClearAllBlocks();
            }

            if (_managerGo != null)
            {
                Object.DestroyImmediate(_managerGo);
            }
        }

        [Test]
        public void AllFourShapes_RenderCorrectly_AndMatchOccupancy()
        {
            var data1x1 = new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 1f, 2f);
            var dataH2 = new BlockData(2, new Vector2Int(2, 0), ShapeHorizontal2, Color.blue, 2f, 4f);
            var dataV2 = new BlockData(3, new Vector2Int(5, 0), ShapeVertical2, Color.green, 1f, 4f);
            var dataL = new BlockData(4, new Vector2Int(0, 2), ShapeL, Color.yellow, 3f, 6f);

            Assert.IsTrue(_manager.TryCreateBlock(data1x1, out BlockController c1));
            Assert.IsTrue(_manager.TryCreateBlock(dataH2, out BlockController c2));
            Assert.IsTrue(_manager.TryCreateBlock(dataV2, out BlockController c3));
            Assert.IsTrue(_manager.TryCreateBlock(dataL, out BlockController c4));

            AssertBlockVisualAndOccupancy(c1, Shape1x1.Length, Color.cyan);
            AssertBlockVisualAndOccupancy(c2, ShapeHorizontal2.Length, Color.blue);
            AssertBlockVisualAndOccupancy(c3, ShapeVertical2.Length, Color.green);
            AssertBlockVisualAndOccupancy(c4, ShapeL.Length, Color.yellow);
            Assert.AreEqual(8, _occupancy.OccupiedCellCount);
        }

        [Test]
        public void TwoInstances_SameShapeDifferentIdsAndColors_BothSpawn()
        {
            var first = new BlockData(10, new Vector2Int(0, 0), Shape1x1, Color.cyan, 1f, 2f);
            var second = new BlockData(11, new Vector2Int(1, 0), Shape1x1, Color.magenta, 2f, 2f);

            Assert.IsTrue(_manager.TryCreateBlock(first, out _));
            Assert.IsTrue(_manager.TryCreateBlock(second, out _));

            Assert.AreEqual(2, _manager.ActiveBlockCount);
            Assert.AreEqual(10, _occupancy.GetBlockAtCell(new Vector2Int(0, 0)));
            Assert.AreEqual(11, _occupancy.GetBlockAtCell(new Vector2Int(1, 0)));
        }

        [Test]
        public void OverlappingBlock_IsRejected_AndDoesNotSpawn()
        {
            var first = new BlockData(1, new Vector2Int(1, 1), ShapeL, Color.cyan, 1f, 3f);
            var overlapping = new BlockData(2, new Vector2Int(1, 2), ShapeHorizontal2, Color.red, 1f, 2f);

            Assert.IsTrue(_manager.TryCreateBlock(first, out _));
            Assert.IsFalse(_manager.TryCreateBlock(overlapping, out BlockController rejected));

            Assert.IsNull(rejected);
            Assert.IsFalse(_manager.TryGetBlock(2, out _));
            Assert.AreEqual(1, _manager.ActiveBlockCount);
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(2, 2)));
        }

        [Test]
        public void DuplicateBlockId_IsRejected()
        {
            LogAssert.Expect(LogType.Warning, "[BlockManager] Duplicate Block ID 1 rejected.");

            var first = new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 1f, 2f);
            var duplicate = new BlockData(1, new Vector2Int(3, 3), Shape1x1, Color.red, 1f, 2f);

            Assert.IsTrue(_manager.TryCreateBlock(first, out _));
            Assert.IsFalse(_manager.TryCreateBlock(duplicate, out _));

            Assert.AreEqual(1, _manager.ActiveBlockCount);
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(3, 3)));
        }

        [Test]
        public void OutOfBoundsBlock_DoesNotSpawn()
        {
            var outOfBounds = new BlockData(1, new Vector2Int(5, 5), ShapeHorizontal2, Color.cyan, 0f, 1f);

            Assert.IsFalse(_manager.TryCreateBlock(outOfBounds, out BlockController controller));
            Assert.IsNull(controller);
            Assert.AreEqual(0, _manager.ActiveBlockCount);
            Assert.AreEqual(0, _occupancy.OccupiedCellCount);
        }

        [Test]
        public void BlockData_Validation_RejectsInvalidShapesAndWaterValues()
        {
            Assert.Throws<ArgumentException>(() =>
                new BlockData(1, Vector2Int.zero, new Vector2Int[0], Color.cyan, 0f, 1f));

            Assert.Throws<ArgumentException>(() =>
                new BlockData(1, Vector2Int.zero, new[] { Vector2Int.zero, Vector2Int.zero }, Color.cyan, 0f, 1f));

            Assert.Throws<ArgumentException>(() =>
                new BlockData(1, Vector2Int.zero, Shape1x1, Color.cyan, -0.5f, 1f));

            Assert.Throws<ArgumentException>(() =>
                new BlockData(1, Vector2Int.zero, Shape1x1, Color.cyan, 2f, 1f));

            Assert.Throws<ArgumentException>(() =>
                new BlockData(1, Vector2Int.zero, Shape1x1, Color.cyan, 0f, 0f));
        }

        [Test]
        public void BlockController_InitializesAndUpdatesWaterValuesSafely()
        {
            var data = new BlockData(7, new Vector2Int(2, 2), Shape1x1, Color.blue, 1.5f, 3f);
            Assert.IsTrue(_manager.TryCreateBlock(data, out BlockController controller));

            Assert.AreEqual(1.5f, controller.InitialWaterAmount, 0.0001f);
            Assert.AreEqual(1.5f, controller.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(3f, controller.MaxWaterCapacity, 0.0001f);

            controller.SetWaterAmount(10f);
            Assert.AreEqual(3f, controller.CurrentWaterAmount, 0.0001f);

            controller.SetWaterAmount(-5f);
            Assert.AreEqual(0f, controller.CurrentWaterAmount, 0.0001f);
        }

        [Test]
        public void RemoveBlock_ReleasesAllOccupiedCells_AndDestroysView()
        {
            var data = new BlockData(4, new Vector2Int(1, 1), ShapeL, Color.yellow, 1f, 3f);
            Assert.IsTrue(_manager.TryCreateBlock(data, out _));
            Assert.IsTrue(_manager.TryGetBlockView(4, out BlockView view));

            bool removed = _manager.RemoveBlock(4);

            Assert.IsTrue(removed);
            Assert.AreEqual(0, _manager.ActiveBlockCount);
            Assert.AreEqual(0, _occupancy.OccupiedCellCount);
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(1, 1)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(1, 2)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(2, 1)));
            Assert.IsTrue(view == null);
        }

        [Test]
        public void ClearAllBlocks_ResetsOccupancyAndActiveBlocks()
        {
            Assert.IsTrue(_manager.TryCreateBlock(new BlockData(1, new Vector2Int(0, 0), Shape1x1, Color.cyan, 1f, 1f), out _));
            Assert.IsTrue(_manager.TryCreateBlock(new BlockData(2, new Vector2Int(2, 2), ShapeL, Color.green, 2f, 3f), out _));

            _manager.ClearAllBlocks();

            Assert.AreEqual(0, _manager.ActiveBlockCount);
            Assert.AreEqual(0, _occupancy.OccupiedCellCount);
            Assert.AreEqual(0, _occupancy.RegisteredBlockCount);
        }

        [Test]
        public void FailedViewCreation_RollsBackOccupancyRegistration()
        {
            LogAssert.Expect(LogType.Error, "[BlockManager] Block 99 creation failed; rolling back occupancy. Failed to create BlockView for Block 99.");

            var data = new BlockData(99, new Vector2Int(2, 2), ShapeL, Color.cyan, 1f, 3f);
            bool created = _manager.TryCreateBlockInternal(data, _ => null, out BlockController controller);

            Assert.IsFalse(created);
            Assert.IsNull(controller);
            Assert.AreEqual(0, _manager.ActiveBlockCount);
            Assert.AreEqual(0, _occupancy.OccupiedCellCount);
            Assert.IsFalse(_occupancy.HasBlock(99));
        }

        [Test]
        public void VisualTransformMutation_DoesNotAffectLogicalPositionOrOccupancy()
        {
            var origin = new Vector2Int(2, 3);
            var data = new BlockData(5, origin, ShapeHorizontal2, Color.blue, 1f, 2f);
            Assert.IsTrue(_manager.TryCreateBlock(data, out BlockController controller));
            Assert.IsTrue(_manager.TryGetBlockView(5, out BlockView view));

            view.transform.position = new Vector3(999f, -999f, 0f);

            Assert.AreEqual(origin, controller.GridOrigin);
            Assert.AreEqual(5, _occupancy.GetBlockAtCell(new Vector2Int(2, 3)));
            Assert.AreEqual(5, _occupancy.GetBlockAtCell(new Vector2Int(3, 3)));
        }

        private void AssertBlockVisualAndOccupancy(BlockController controller, int expectedCellCount, Color expectedColor)
        {
            Assert.IsTrue(_manager.TryGetBlockView(controller.Id, out BlockView view));
            Assert.AreEqual(expectedCellCount, controller.OccupiedCells.Count);

            SpriteRenderer[] renderers = view.GetComponentsInChildren<SpriteRenderer>();
            Assert.AreEqual(expectedCellCount, renderers.Length);

            for (int i = 0; i < controller.OccupiedCells.Count; i++)
            {
                Vector2Int cell = controller.OccupiedCells[i];
                Assert.AreEqual(controller.Id, _occupancy.GetBlockAtCell(cell));

                Vector3 expectedWorld = _grid.GridToWorld(cell);
                Vector3 actualWorld = renderers[i].transform.position;
                Assert.AreEqual(expectedWorld.x, actualWorld.x, 0.0001f);
                Assert.AreEqual(expectedWorld.y, actualWorld.y, 0.0001f);
                Assert.AreEqual(expectedColor, renderers[i].color);
            }
        }
    }
}
