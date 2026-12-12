using NUnit.Framework;
using UnityEngine;
using WaterBlocks.Board;

namespace WaterBlocks.Tests.EditMode
{
    [TestFixture]
    public sealed class BoardGridTests
    {
        [Test]
        public void GridToWorld_OriginCellZeroZero_ReturnsWorldOrigin()
        {
            var origin = new Vector2(-2.5f, 3.0f);
            var grid = new BoardGrid(6, 6, cellSize: 1.5f, worldOrigin: origin);

            Vector3 worldPos = grid.GridToWorld(new Vector2Int(0, 0));

            Assert.AreEqual(origin.x, worldPos.x, 0.0001f);
            Assert.AreEqual(origin.y, worldPos.y, 0.0001f);
            Assert.AreEqual(0f, worldPos.z, 0.0001f);
        }

        [Test]
        public void GridToWorld_And_WorldToGrid_RoundTripsCorrectly()
        {
            var grid = new BoardGrid(8, 10, cellSize: 1.25f, worldOrigin: new Vector2(-4f, -5f));
            var cell = new Vector2Int(5, 7);

            Vector3 worldPos = grid.GridToWorld(cell);
            Vector2Int roundTrip = grid.WorldToGrid(worldPos);

            Assert.AreEqual(cell, roundTrip);
        }

        [Test]
        public void WorldToGrid_OffsetWithinCellBounds_MapsToSameCell()
        {
            var grid = new BoardGrid(5, 5, cellSize: 2f, worldOrigin: Vector2.zero);

            Assert.AreEqual(new Vector2Int(0, 0), grid.WorldToGrid(new Vector3(0.9f, -0.9f, 0f)));
            Assert.AreEqual(new Vector2Int(1, 0), grid.WorldToGrid(new Vector3(1.1f, 0.2f, 0f)));
        }

        [Test]
        public void IsInsideBoard_ValidAndInvalidCoordinates_ReturnsExpected()
        {
            var grid = new BoardGrid(4, 3);

            Assert.IsTrue(grid.IsInsideBoard(new Vector2Int(0, 0)));
            Assert.IsTrue(grid.IsInsideBoard(new Vector2Int(3, 2)));

            Assert.IsFalse(grid.IsInsideBoard(new Vector2Int(-1, 0)));
            Assert.IsFalse(grid.IsInsideBoard(new Vector2Int(0, -1)));
            Assert.IsFalse(grid.IsInsideBoard(new Vector2Int(4, 0)));
            Assert.IsFalse(grid.IsInsideBoard(new Vector2Int(0, 3)));
        }
    }
}
