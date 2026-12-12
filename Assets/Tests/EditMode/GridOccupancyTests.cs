using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using WaterBlocks.Board;

namespace WaterBlocks.Tests.EditMode
{
    [TestFixture]
    public sealed class GridOccupancyTests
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

        [SetUp]
        public void SetUp()
        {
            _grid = new BoardGrid(6, 6);
            _occupancy = new GridOccupancy(_grid);
        }

        [Test]
        public void Register_1x1Block_OccupiesSingleCell()
        {
            bool registered = _occupancy.TryRegisterBlock(1, new Vector2Int(2, 3), Shape1x1);

            Assert.IsTrue(registered);
            Assert.IsTrue(_occupancy.IsCellOccupied(new Vector2Int(2, 3)));
            Assert.AreEqual(1, _occupancy.GetBlockAtCell(new Vector2Int(2, 3)));
            Assert.AreEqual(1, _occupancy.OccupiedCellCount);
        }

        [Test]
        public void Register_Horizontal2CellBlock_OccupiesBothCells()
        {
            bool registered = _occupancy.TryRegisterBlock(2, new Vector2Int(1, 1), ShapeHorizontal2);

            Assert.IsTrue(registered);
            Assert.AreEqual(2, _occupancy.GetBlockAtCell(new Vector2Int(1, 1)));
            Assert.AreEqual(2, _occupancy.GetBlockAtCell(new Vector2Int(2, 1)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(3, 1)));
        }

        [Test]
        public void Register_LShapedBlock_OccupiesAllThreeCells()
        {
            bool registered = _occupancy.TryRegisterBlock(3, new Vector2Int(2, 2), ShapeL);

            Assert.IsTrue(registered);
            Assert.AreEqual(3, _occupancy.GetBlockAtCell(new Vector2Int(2, 2)));
            Assert.AreEqual(3, _occupancy.GetBlockAtCell(new Vector2Int(2, 3)));
            Assert.AreEqual(3, _occupancy.GetBlockAtCell(new Vector2Int(3, 2)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(3, 3)));
        }

        [Test]
        public void Register_OutsideBoardBoundaries_IsRejectedWithoutPartialOccupancy()
        {
            bool registered = _occupancy.TryRegisterBlock(4, new Vector2Int(5, 5), ShapeHorizontal2);

            Assert.IsFalse(registered);
            Assert.IsFalse(_occupancy.HasBlock(4));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(5, 5)));
            Assert.AreEqual(0, _occupancy.OccupiedCellCount);
        }

        [Test]
        public void Register_OverlappingAnotherBlock_IsRejected()
        {
            Assert.IsTrue(_occupancy.TryRegisterBlock(1, new Vector2Int(2, 2), ShapeVertical2));

            // L-shape at (1,2) would occupy (1,2), (1,3), and (2,2) -> (2,2) overlaps block 1
            bool registered = _occupancy.TryRegisterBlock(2, new Vector2Int(1, 2), ShapeL);

            Assert.IsFalse(registered);
            Assert.IsFalse(_occupancy.HasBlock(2));
            Assert.AreEqual(1, _occupancy.GetBlockAtCell(new Vector2Int(2, 2)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(1, 2)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(1, 3)));
        }

        [Test]
        public void MoveBlock_ToEmptyLocation_UpdatesOccupancyAtomically()
        {
            Assert.IsTrue(_occupancy.TryRegisterBlock(1, new Vector2Int(0, 0), ShapeL));

            bool moved = _occupancy.TryMoveBlock(1, new Vector2Int(3, 3), ShapeL);

            Assert.IsTrue(moved);
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(0, 0)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(0, 1)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(1, 0)));

            Assert.AreEqual(1, _occupancy.GetBlockAtCell(new Vector2Int(3, 3)));
            Assert.AreEqual(1, _occupancy.GetBlockAtCell(new Vector2Int(3, 4)));
            Assert.AreEqual(1, _occupancy.GetBlockAtCell(new Vector2Int(4, 3)));
            Assert.AreEqual(3, _occupancy.OccupiedCellCount);
        }

        [Test]
        public void MoveBlock_OverlappingOwnCurrentCells_IsAllowed()
        {
            // Horizontal 2-cell block at (1, 1) and (2, 1)
            Assert.IsTrue(_occupancy.TryRegisterBlock(1, new Vector2Int(1, 1), ShapeHorizontal2));

            // Move 1 cell right -> target is (2, 1) and (3, 1); (2, 1) is owned by block 1 itself
            bool moved = _occupancy.TryMoveBlock(1, new Vector2Int(1, 0));

            Assert.IsTrue(moved);
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(1, 1)));
            Assert.AreEqual(1, _occupancy.GetBlockAtCell(new Vector2Int(2, 1)));
            Assert.AreEqual(1, _occupancy.GetBlockAtCell(new Vector2Int(3, 1)));
            Assert.AreEqual(2, _occupancy.OccupiedCellCount);
        }

        [Test]
        public void MoveBlock_InvalidMove_RejectsWithoutCorruptingOriginalOccupancy()
        {
            Assert.IsTrue(_occupancy.TryRegisterBlock(1, new Vector2Int(1, 1), ShapeL));
            Assert.IsTrue(_occupancy.TryRegisterBlock(2, new Vector2Int(3, 1), Shape1x1));

            // Moving block 1 right by (1, 0) puts (2,1), (2,2), (3,1) -> (3,1) hits block 2
            bool moved = _occupancy.TryMoveBlock(1, new Vector2Int(2, 1), ShapeL);

            Assert.IsFalse(moved);
            // Original cells of block 1 must remain intact
            Assert.AreEqual(1, _occupancy.GetBlockAtCell(new Vector2Int(1, 1)));
            Assert.AreEqual(1, _occupancy.GetBlockAtCell(new Vector2Int(1, 2)));
            Assert.AreEqual(1, _occupancy.GetBlockAtCell(new Vector2Int(2, 1)));
            // Block 2 must remain intact
            Assert.AreEqual(2, _occupancy.GetBlockAtCell(new Vector2Int(3, 1)));
            // Unclaimed cell must stay empty
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(2, 2)));
            Assert.AreEqual(4, _occupancy.OccupiedCellCount);
        }

        [Test]
        public void RemoveBlock_ReleasesAllOccupiedCells()
        {
            Assert.IsTrue(_occupancy.TryRegisterBlock(1, new Vector2Int(2, 2), ShapeL));

            bool removed = _occupancy.RemoveBlock(1);

            Assert.IsTrue(removed);
            Assert.IsFalse(_occupancy.HasBlock(1));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(2, 2)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(2, 3)));
            Assert.IsFalse(_occupancy.IsCellOccupied(new Vector2Int(3, 2)));
            Assert.AreEqual(0, _occupancy.OccupiedCellCount);
        }

        [Test]
        public void TwoBlocks_CannotOwnSameCell()
        {
            Assert.IsTrue(_occupancy.TryRegisterBlock(10, new Vector2Int(0, 0), Shape1x1));
            Assert.IsTrue(_occupancy.TryRegisterBlock(20, new Vector2Int(1, 0), Shape1x1));

            bool secondRegisterOnSameCell = _occupancy.TryRegisterBlock(30, new Vector2Int(0, 0), Shape1x1);
            bool moveOntoOtherBlock = _occupancy.TryMoveBlock(20, new Vector2Int(0, 0), Shape1x1);

            Assert.IsFalse(secondRegisterOnSameCell);
            Assert.IsFalse(moveOntoOtherBlock);
            Assert.AreEqual(10, _occupancy.GetBlockAtCell(new Vector2Int(0, 0)));
            Assert.AreEqual(20, _occupancy.GetBlockAtCell(new Vector2Int(1, 0)));
        }
    }
}
