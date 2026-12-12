using System;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Board;

namespace WaterBlocks.Puzzle
{
    /// <summary>
    /// Coordinates logical block movement validation and execution against GridOccupancy,
    /// MovementAxis constraints, and BlockController state.
    /// </summary>
    public sealed class BlockMovementService
    {
        private readonly GridOccupancy _occupancy;
        private readonly Func<int, BlockController> _blockLookup;

        public BlockMovementService(GridOccupancy occupancy, BlockManager blockManager)
            : this(occupancy, id => blockManager != null && blockManager.TryGetBlock(id, out BlockController c) ? c : null)
        {
            if (blockManager == null)
            {
                throw new ArgumentNullException(nameof(blockManager));
            }
        }

        public BlockMovementService(GridOccupancy occupancy, Func<int, BlockController> blockLookup)
        {
            _occupancy = occupancy ?? throw new ArgumentNullException(nameof(occupancy));
            _blockLookup = blockLookup ?? throw new ArgumentNullException(nameof(blockLookup));
        }

        /// <summary>
        /// Attempts to move a block by a single grid delta, enforcing MovementAxis and GridOccupancy.
        /// </summary>
        public bool TryMoveByDelta(int blockId, Vector2Int delta)
        {
            if (delta == Vector2Int.zero)
            {
                return false;
            }

            BlockController block = _blockLookup(blockId);
            if (block == null || !IsDeltaAllowedForAxis(delta, block.AllowedMovementAxis))
            {
                return false;
            }

            Vector2Int targetOrigin = block.GridOrigin + delta;
            if (!_occupancy.TryMoveBlock(blockId, targetOrigin, block.CellOffsets))
            {
                return false;
            }

            block.SetGridOrigin(targetOrigin);
            return true;
        }

        /// <summary>
        /// Attempts to move a block toward desiredOrigin while respecting MovementAxis.
        /// When stepByStep is true, slides 1 grid cell at a time to prevent tunneling through obstacles.
        /// </summary>
        public bool TryMoveToOrigin(
            int blockId,
            Vector2Int desiredOrigin,
            out Vector2Int finalOrigin,
            bool stepByStep = true)
        {
            BlockController block = _blockLookup(blockId);
            if (block == null)
            {
                finalOrigin = default;
                return false;
            }

            Vector2Int startOrigin = block.GridOrigin;
            Vector2Int filteredTarget = FilterOriginByAxis(startOrigin, desiredOrigin, block.AllowedMovementAxis);
            if (filteredTarget == startOrigin)
            {
                finalOrigin = startOrigin;
                return false;
            }

            if (!stepByStep)
            {
                if (_occupancy.TryMoveBlock(blockId, filteredTarget, block.CellOffsets))
                {
                    block.SetGridOrigin(filteredTarget);
                    finalOrigin = filteredTarget;
                    return true;
                }

                finalOrigin = startOrigin;
                return false;
            }

            bool movedAnyStep = false;
            Vector2Int current = startOrigin;

            while (current != filteredTarget)
            {
                Vector2Int remaining = filteredTarget - current;
                bool stepped = false;

                if (remaining.x != 0)
                {
                    var stepX = new Vector2Int(Math.Sign(remaining.x), 0);
                    if (TryStep(block, stepX, ref current))
                    {
                        movedAnyStep = true;
                        stepped = true;
                        continue;
                    }
                }

                if (remaining.y != 0)
                {
                    var stepY = new Vector2Int(0, Math.Sign(remaining.y));
                    if (TryStep(block, stepY, ref current))
                    {
                        movedAnyStep = true;
                        stepped = true;
                    }
                }

                if (!stepped)
                {
                    break;
                }
            }

            finalOrigin = current;
            return movedAnyStep;
        }

        private bool TryStep(BlockController block, Vector2Int step, ref Vector2Int currentOrigin)
        {
            Vector2Int nextOrigin = currentOrigin + step;
            if (!_occupancy.TryMoveBlock(block.Id, nextOrigin, block.CellOffsets))
            {
                return false;
            }

            currentOrigin = nextOrigin;
            block.SetGridOrigin(currentOrigin);
            return true;
        }

        public static Vector2Int FilterOriginByAxis(
            Vector2Int currentOrigin,
            Vector2Int desiredOrigin,
            MovementAxis axis)
        {
            return axis switch
            {
                MovementAxis.None => currentOrigin,
                MovementAxis.Horizontal => new Vector2Int(desiredOrigin.x, currentOrigin.y),
                MovementAxis.Vertical => new Vector2Int(currentOrigin.x, desiredOrigin.y),
                MovementAxis.Both => desiredOrigin,
                _ => currentOrigin
            };
        }

        public static bool IsDeltaAllowedForAxis(Vector2Int delta, MovementAxis axis)
        {
            return axis switch
            {
                MovementAxis.None => false,
                MovementAxis.Horizontal => delta.y == 0 && delta.x != 0,
                MovementAxis.Vertical => delta.x == 0 && delta.y != 0,
                MovementAxis.Both => delta != Vector2Int.zero,
                _ => false
            };
        }
    }
}
