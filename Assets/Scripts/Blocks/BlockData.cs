using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace WaterBlocks.Blocks
{
    public enum MovementAxis
    {
        None = 0,
        Horizontal = 1,
        Vertical = 2,
        Both = 3
    }

    /// <summary>
    /// Editable configuration data for a single puzzle block.
    /// Separates static/serialized block definition from mutable runtime state.
    /// </summary>
    [Serializable]
    public sealed class BlockData
    {
        [SerializeField] private int id = 1;
        [SerializeField] private Vector2Int gridOrigin = Vector2Int.zero;
        [SerializeField] private List<Vector2Int> cellOffsets = new List<Vector2Int> { Vector2Int.zero };
        [SerializeField] private WaterTankType tankType = WaterTankType.Storage;
        [FormerlySerializedAs("waterColor")]
        [SerializeField] private Color blockColor = Color.cyan;
        [SerializeField, Min(0f)] private float initialWaterAmount = 0f;
        [SerializeField, Min(0.01f)] private float maxWaterCapacity = 1f;
        [SerializeField] private MovementAxis allowedMovementAxis = MovementAxis.Both;

        public int Id => id;
        public Vector2Int GridOrigin => gridOrigin;
        public IReadOnlyList<Vector2Int> CellOffsets => cellOffsets;
        public WaterTankType TankType => tankType;
        public Color BlockColor => blockColor;
        public float InitialWaterAmount => initialWaterAmount;
        public float MaxWaterCapacity => maxWaterCapacity;
        public MovementAxis AllowedMovementAxis => allowedMovementAxis;

        public BlockData()
        {
        }

        public BlockData(
            int id,
            Vector2Int gridOrigin,
            IReadOnlyList<Vector2Int> cellOffsets,
            Color blockColor,
            float initialWaterAmount,
            float maxWaterCapacity,
            MovementAxis allowedMovementAxis = MovementAxis.Both,
            WaterTankType tankType = WaterTankType.Storage)
        {
            this.id = id;
            this.gridOrigin = gridOrigin;
            this.cellOffsets = cellOffsets != null ? new List<Vector2Int>(cellOffsets) : new List<Vector2Int>();
            this.tankType = tankType;
            this.blockColor = blockColor;
            this.initialWaterAmount = initialWaterAmount;
            this.maxWaterCapacity = maxWaterCapacity;
            this.allowedMovementAxis = allowedMovementAxis;

            if (!IsValid(out string error))
            {
                throw new ArgumentException(error);
            }
        }

        /// <summary>
        /// Validates enum values, shape integrity (non-empty, no duplicate offsets),
        /// and finite positive/non-negative water capacity constraints.
        /// </summary>
        public bool IsValid(out string error)
        {
            if (!Enum.IsDefined(typeof(WaterTankType), tankType))
            {
                error = $"Block {id}: invalid WaterTankType ({tankType}).";
                return false;
            }

            if (!Enum.IsDefined(typeof(MovementAxis), allowedMovementAxis))
            {
                error = $"Block {id}: invalid MovementAxis ({allowedMovementAxis}).";
                return false;
            }

            if (cellOffsets == null || cellOffsets.Count == 0)
            {
                error = $"Block {id}: cellOffsets must contain at least one cell offset.";
                return false;
            }

            var seen = new HashSet<Vector2Int>();
            for (int i = 0; i < cellOffsets.Count; i++)
            {
                if (!seen.Add(cellOffsets[i]))
                {
                    error = $"Block {id}: cellOffsets contains duplicate offset {cellOffsets[i]}.";
                    return false;
                }
            }

            if (float.IsNaN(maxWaterCapacity) || float.IsInfinity(maxWaterCapacity) || maxWaterCapacity <= 0f)
            {
                error = $"Block {id}: maxWaterCapacity ({maxWaterCapacity}) must be positive and finite.";
                return false;
            }

            if (float.IsNaN(initialWaterAmount) || float.IsInfinity(initialWaterAmount) || initialWaterAmount < 0f || initialWaterAmount > maxWaterCapacity)
            {
                error = $"Block {id}: initialWaterAmount ({initialWaterAmount}) must be finite and between 0 and maxWaterCapacity ({maxWaterCapacity}).";
                return false;
            }

            error = null;
            return true;
        }
    }
}
