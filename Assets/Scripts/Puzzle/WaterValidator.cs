using System;
using System.Collections.Generic;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Board;

namespace WaterBlocks.Puzzle
{
    /// <summary>
    /// Validates water transfer requests between blocks using confirmed rules:
    /// tank types, color matching, orthogonal grid edge adjacency, and full-transfer capacity.
    /// </summary>
    public sealed class WaterValidator
    {
        private const float AmountEpsilon = 0.0001f;

        public static readonly Vector2Int[] OrthogonalDirections =
        {
            Vector2Int.right,
            Vector2Int.left,
            Vector2Int.up,
            Vector2Int.down
        };

        private readonly Func<BlockController, BlockController, bool> _colorCompatibilityRule;

        public WaterValidator(Func<BlockController, BlockController, bool> colorCompatibilityRule = null)
        {
            _colorCompatibilityRule = colorCompatibilityRule ?? DefaultSameBlockColorRule;
        }

        public static bool DefaultSameBlockColorRule(BlockController source, BlockController target)
        {
            return source != null && target != null && AreColorsEqual(source.BlockColor, target.BlockColor);
        }

        public static bool AreColorsEqual(Color a, Color b)
        {
            return ((Color32)a).Equals((Color32)b);
        }

        /// <summary>
        /// Returns true if two blocks share at least one orthogonal grid edge in GridOccupancy.
        /// Diagonal contact returns false.
        /// </summary>
        public static bool AreBlocksEdgeAdjacent(BlockController a, BlockController b, GridOccupancy occupancy)
        {
            if (a == null || b == null || a.Id == b.Id)
            {
                return false;
            }

            if (occupancy == null)
            {
                return AreBlocksEdgeAdjacent(a, b);
            }

            IReadOnlyList<Vector2Int> cellsA = a.OccupiedCells;
            for (int i = 0; i < cellsA.Count; i++)
            {
                Vector2Int cell = cellsA[i];
                for (int d = 0; d < OrthogonalDirections.Length; d++)
                {
                    Vector2Int neighbor = cell + OrthogonalDirections[d];
                    if (occupancy.TryGetBlockAtCell(neighbor, out int neighborId) && neighborId == b.Id)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Returns true if two blocks share at least one orthogonal grid edge (Manhattan distance == 1).
        /// Diagonal contact returns false.
        /// </summary>
        public static bool AreBlocksEdgeAdjacent(BlockController a, BlockController b)
        {
            if (a == null || b == null || a.Id == b.Id)
            {
                return false;
            }

            IReadOnlyList<Vector2Int> cellsA = a.OccupiedCells;
            IReadOnlyList<Vector2Int> cellsB = b.OccupiedCells;

            for (int i = 0; i < cellsA.Count; i++)
            {
                Vector2Int ca = cellsA[i];
                for (int j = 0; j < cellsB.Count; j++)
                {
                    Vector2Int cb = cellsB[j];
                    int manhattan = Mathf.Abs(ca.x - cb.x) + Mathf.Abs(ca.y - cb.y);
                    if (manhattan == 1)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Validates transferring the full water amount of a Storage tank directly to an adjacent Receiver.
        /// </summary>
        public WaterTransferResult ValidateFullTransfer(
            BlockController source,
            BlockController target,
            GridOccupancy occupancy = null,
            bool requireAdjacency = true)
        {
            if (source == null)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.SourceNotFound,
                    -1,
                    target?.Id ?? -1,
                    "Water transfer rejected: source block does not exist.");
            }

            return ValidateTransfer(
                source,
                target,
                source.CurrentWaterAmount,
                occupancy,
                requireDirectAdjacency: requireAdjacency,
                requireFullTransfer: true);
        }

        /// <summary>
        /// Central validation entry point enforcing Storage-to-Receiver roles, block color matching,
        /// direct orthogonal grid-edge adjacency, finite full-transfer amount, and target capacity.
        /// </summary>
        public WaterTransferResult ValidateTransfer(
            BlockController source,
            BlockController target,
            float requestedAmount,
            GridOccupancy occupancy = null,
            bool requireDirectAdjacency = true,
            bool requireFullTransfer = true)
        {
            if (source == null)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.SourceNotFound,
                    -1,
                    target?.Id ?? -1,
                    "Water transfer rejected: source block does not exist.");
            }

            if (target == null)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.TargetNotFound,
                    source.Id,
                    -1,
                    $"Water transfer rejected: target block for source {source.Id} does not exist.");
            }

            if (source.Id == target.Id)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.SameBlock,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: cannot transfer water from Block {source.Id} to itself.");
            }

            if (source.TankType != WaterTankType.Storage)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.ReceiverCannotBeSource,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: Block {source.Id} is a Receiver and cannot transfer water out.");
            }

            if (target.TankType != WaterTankType.Receiver)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.TargetMustBeReceiver,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: target Block {target.Id} is not a Receiver.");
            }

            if (source.Water.IsEmpty)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.EmptySource,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: source Block {source.Id} is empty.");
            }

            if (target.Water.IsFull)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.FullTarget,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: target Block {target.Id} is full.");
            }

            if (_colorCompatibilityRule != null && !_colorCompatibilityRule(source, target))
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.ColorMismatch,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: Block {source.Id} and Block {target.Id} have incompatible block colors.");
            }

            if (requireDirectAdjacency && !AreBlocksEdgeAdjacent(source, target, occupancy))
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.NotAdjacent,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: Block {source.Id} and Block {target.Id} do not share a valid grid edge.");
            }

            if (float.IsNaN(requestedAmount) || float.IsInfinity(requestedAmount) || requestedAmount <= 0f)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.InvalidAmount,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: requested amount ({requestedAmount}) must be positive and finite.");
            }

            if (requestedAmount > source.Water.CurrentAmount + AmountEpsilon)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.InsufficientSourceWater,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: source Block {source.Id} has {source.Water.CurrentAmount:0.##}, cannot transfer {requestedAmount:0.##}.");
            }

            if (requireFullTransfer && Mathf.Abs(requestedAmount - source.Water.CurrentAmount) > AmountEpsilon)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.PartialTransferNotAllowed,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: partial transfer ({requestedAmount:0.##} of {source.Water.CurrentAmount:0.##}) is not allowed.");
            }

            if (requestedAmount > target.Water.RemainingCapacity + AmountEpsilon)
            {
                return WaterTransferResult.Failed(
                    WaterTransferFailureReason.InsufficientTargetCapacity,
                    source.Id,
                    target.Id,
                    $"Water transfer rejected: target Block {target.Id} only has {target.Water.RemainingCapacity:0.##} remaining capacity, cannot receive {requestedAmount:0.##}.");
            }

            float nextSource = Mathf.Max(0f, source.Water.CurrentAmount - requestedAmount);
            float nextTarget = Mathf.Min(target.Water.Capacity, target.Water.CurrentAmount + requestedAmount);
            return WaterTransferResult.Succeeded(
                source.Id,
                target.Id,
                requestedAmount,
                nextSource,
                nextTarget);
        }
    }
}
