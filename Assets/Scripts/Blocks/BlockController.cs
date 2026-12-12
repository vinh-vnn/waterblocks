using System;
using System.Collections.Generic;
using UnityEngine;

namespace WaterBlocks.Blocks
{
    /// <summary>
    /// Pure C# runtime controller holding a block's mutable logical state.
    /// Independent of Unity Transform and visual GameObjects.
    /// </summary>
    public sealed class BlockController
    {
        private readonly List<Vector2Int> _cellOffsets;
        private readonly List<Vector2Int> _occupiedCells;

        public int Id { get; }
        public Vector2Int GridOrigin { get; private set; }
        public IReadOnlyList<Vector2Int> CellOffsets => _cellOffsets;
        public IReadOnlyList<Vector2Int> OccupiedCells => _occupiedCells;
        public WaterData Water { get; }
        public WaterTankType TankType => Water.TankType;
        public Color BlockColor { get; }
        public float InitialWaterAmount { get; }
        public float CurrentWaterAmount => Water.CurrentAmount;
        public float MaxWaterCapacity => Water.Capacity;
        public MovementAxis AllowedMovementAxis { get; }

        public BlockController(BlockData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (!data.IsValid(out string error))
            {
                throw new ArgumentException(error, nameof(data));
            }

            Id = data.Id;
            GridOrigin = data.GridOrigin;
            _cellOffsets = new List<Vector2Int>(data.CellOffsets);
            _occupiedCells = new List<Vector2Int>(_cellOffsets.Count);
            BlockColor = data.BlockColor;
            InitialWaterAmount = data.InitialWaterAmount;
            Water = new WaterData(data.InitialWaterAmount, data.MaxWaterCapacity, data.TankType);
            AllowedMovementAxis = data.AllowedMovementAxis;

            RebuildOccupiedCells();
        }

        /// <summary>
        /// Updates the logical grid origin and refreshes the cached occupied cells.
        /// Intended for future movement systems after occupancy validation succeeds.
        /// </summary>
        public void SetGridOrigin(Vector2Int newOrigin)
        {
            GridOrigin = newOrigin;
            RebuildOccupiedCells();
        }

        /// <summary>
        /// Updates the current water amount, clamped within [0, MaxWaterCapacity].
        /// </summary>
        public void SetWaterAmount(float amount)
        {
            Water.SetAmount(amount);
        }

        /// <summary>
        /// Populates results with the world-grid cells this block would occupy at candidateOrigin.
        /// </summary>
        public void GetCellsAtOrigin(Vector2Int candidateOrigin, List<Vector2Int> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();
            for (int i = 0; i < _cellOffsets.Count; i++)
            {
                results.Add(candidateOrigin + _cellOffsets[i]);
            }
        }

        private void RebuildOccupiedCells()
        {
            _occupiedCells.Clear();
            for (int i = 0; i < _cellOffsets.Count; i++)
            {
                _occupiedCells.Add(GridOrigin + _cellOffsets[i]);
            }
        }
    }
}
