using System;
using UnityEngine;

namespace WaterBlocks.Board
{
    /// <summary>
    /// Pure C# representation of a 2D logical puzzle grid.
    /// WorldOrigin defines the world-space center of cell (0, 0).
    /// </summary>
    [Serializable]
    public sealed class BoardGrid
    {
        [SerializeField, Min(1)] private int width = 5;
        [SerializeField, Min(1)] private int height = 8;
        [SerializeField, Min(0.01f)] private float cellSize = 1f;
        [SerializeField] private Vector2 worldOrigin = Vector2.zero;

        public int Width => width;
        public int Height => height;
        public float CellSize => cellSize;
        public Vector2 WorldOrigin => worldOrigin;

        public BoardGrid(int width, int height, float cellSize = 1f, Vector2 worldOrigin = default)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Board width must be greater than zero.");
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), "Board height must be greater than zero.");
            }

            if (float.IsNaN(cellSize) || float.IsInfinity(cellSize) || cellSize <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(cellSize), "Cell size must be positive and finite.");
            }

            this.width = width;
            this.height = height;
            this.cellSize = cellSize;
            this.worldOrigin = worldOrigin;
        }

        /// <summary>
        /// Updates the world-space center of cell (0, 0).
        /// </summary>
        public void SetWorldOrigin(Vector2 origin)
        {
            worldOrigin = origin;
        }

        /// <summary>
        /// Returns true if the given grid coordinate lies within [0, Width) x [0, Height).
        /// </summary>
        public bool IsInsideBoard(Vector2Int cell)
        {
            return cell.x >= 0 && cell.x < width && cell.y >= 0 && cell.y < height;
        }

        /// <summary>
        /// Converts a grid coordinate to the world-space center of that cell.
        /// </summary>
        public Vector3 GridToWorld(Vector2Int cell)
        {
            return new Vector3(
                worldOrigin.x + cell.x * cellSize,
                worldOrigin.y + cell.y * cellSize,
                0f);
        }

        /// <summary>
        /// Converts a world-space position to the nearest grid coordinate.
        /// </summary>
        public Vector2Int WorldToGrid(Vector3 worldPosition)
        {
            int x = Mathf.RoundToInt((worldPosition.x - worldOrigin.x) / cellSize);
            int y = Mathf.RoundToInt((worldPosition.y - worldOrigin.y) / cellSize);
            return new Vector2Int(x, y);
        }
    }
}
