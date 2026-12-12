using System;
using System.Collections.Generic;
using UnityEngine;

namespace WaterBlocks.Board
{
    /// <summary>
    /// Manages bidirectional occupancy between grid cells and block IDs.
    /// Supports irregular multi-cell blocks and atomic movement validation.
    /// </summary>
    public sealed class GridOccupancy
    {
        private readonly BoardGrid _grid;
        private readonly Dictionary<Vector2Int, int> _cellToBlockId = new Dictionary<Vector2Int, int>();
        private readonly Dictionary<int, List<Vector2Int>> _blockToCells = new Dictionary<int, List<Vector2Int>>();
        private readonly List<Vector2Int> _targetCellsBuffer = new List<Vector2Int>();
        private readonly HashSet<Vector2Int> _duplicateCheckBuffer = new HashSet<Vector2Int>();

        public GridOccupancy(BoardGrid grid)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        }

        public int RegisteredBlockCount => _blockToCells.Count;
        public int OccupiedCellCount => _cellToBlockId.Count;

        /// <summary>
        /// Checks whether a block with the given local cell offsets can be placed at anchorCell.
        /// Optionally ignores cells currently owned by ignoreBlockId (used during movement validation).
        /// </summary>
        public bool CanPlaceBlock(
            Vector2Int anchorCell,
            IReadOnlyList<Vector2Int> shapeOffsets,
            int? ignoreBlockId = null)
        {
            if (shapeOffsets == null || shapeOffsets.Count == 0)
            {
                return false;
            }

            _duplicateCheckBuffer.Clear();

            for (int i = 0; i < shapeOffsets.Count; i++)
            {
                Vector2Int targetCell = anchorCell + shapeOffsets[i];
                if (!_duplicateCheckBuffer.Add(targetCell))
                {
                    return false;
                }

                if (!IsTargetCellAvailable(targetCell, ignoreBlockId))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Registers a new block and claims all its occupied cells atomically.
        /// Returns false if the blockId is already registered or any target cell is invalid.
        /// </summary>
        public bool TryRegisterBlock(
            int blockId,
            Vector2Int anchorCell,
            IReadOnlyList<Vector2Int> shapeOffsets)
        {
            if (_blockToCells.ContainsKey(blockId))
            {
                return false;
            }

            if (!CanPlaceBlock(anchorCell, shapeOffsets))
            {
                return false;
            }

            var occupiedCells = new List<Vector2Int>(shapeOffsets.Count);
            for (int i = 0; i < shapeOffsets.Count; i++)
            {
                Vector2Int cell = anchorCell + shapeOffsets[i];
                occupiedCells.Add(cell);
                _cellToBlockId[cell] = blockId;
            }

            _blockToCells[blockId] = occupiedCells;
            return true;
        }

        /// <summary>
        /// Moves an existing block to newAnchorCell using its shapeOffsets.
        /// Rejects the entire move without modifying occupancy if any target cell is invalid.
        /// </summary>
        public bool TryMoveBlock(
            int blockId,
            Vector2Int newAnchorCell,
            IReadOnlyList<Vector2Int> shapeOffsets)
        {
            if (!_blockToCells.TryGetValue(blockId, out List<Vector2Int> currentCells))
            {
                return false;
            }

            if (!CanPlaceBlock(newAnchorCell, shapeOffsets, blockId))
            {
                return false;
            }

            _targetCellsBuffer.Clear();
            for (int i = 0; i < shapeOffsets.Count; i++)
            {
                _targetCellsBuffer.Add(newAnchorCell + shapeOffsets[i]);
            }

            CommitMove(blockId, currentCells, _targetCellsBuffer);
            return true;
        }

        /// <summary>
        /// Moves an existing block by a grid delta from its currently occupied cells.
        /// Rejects the entire move without modifying occupancy if any target cell is invalid.
        /// </summary>
        public bool TryMoveBlock(int blockId, Vector2Int delta)
        {
            if (!_blockToCells.TryGetValue(blockId, out List<Vector2Int> currentCells))
            {
                return false;
            }

            _targetCellsBuffer.Clear();
            for (int i = 0; i < currentCells.Count; i++)
            {
                Vector2Int targetCell = currentCells[i] + delta;
                if (!IsTargetCellAvailable(targetCell, blockId))
                {
                    return false;
                }

                _targetCellsBuffer.Add(targetCell);
            }

            CommitMove(blockId, currentCells, _targetCellsBuffer);
            return true;
        }

        /// <summary>
        /// Removes a registered block and releases all of its occupied cells.
        /// </summary>
        public bool RemoveBlock(int blockId)
        {
            if (!_blockToCells.TryGetValue(blockId, out List<Vector2Int> cells))
            {
                return false;
            }

            for (int i = 0; i < cells.Count; i++)
            {
                _cellToBlockId.Remove(cells[i]);
            }

            _blockToCells.Remove(blockId);
            return true;
        }

        /// <summary>
        /// Returns true if the specified cell is currently occupied by any block.
        /// </summary>
        public bool IsCellOccupied(Vector2Int cell)
        {
            return _cellToBlockId.ContainsKey(cell);
        }

        /// <summary>
        /// Returns the ID of the block occupying the cell, or null if the cell is empty.
        /// </summary>
        public int? GetBlockAtCell(Vector2Int cell)
        {
            return _cellToBlockId.TryGetValue(cell, out int blockId) ? blockId : (int?)null;
        }

        /// <summary>
        /// Tries to get the ID of the block occupying the cell.
        /// </summary>
        public bool TryGetBlockAtCell(Vector2Int cell, out int blockId)
        {
            return _cellToBlockId.TryGetValue(cell, out blockId);
        }

        /// <summary>
        /// Returns true if the block is currently registered.
        /// </summary>
        public bool HasBlock(int blockId)
        {
            return _blockToCells.ContainsKey(blockId);
        }

        /// <summary>
        /// Tries to get the read-only list of cells currently occupied by blockId.
        /// </summary>
        public bool TryGetBlockCells(int blockId, out IReadOnlyList<Vector2Int> cells)
        {
            if (_blockToCells.TryGetValue(blockId, out List<Vector2Int> list))
            {
                cells = list;
                return true;
            }

            cells = null;
            return false;
        }

        /// <summary>
        /// Clears all registered blocks and cell occupancy data.
        /// </summary>
        public void Clear()
        {
            _cellToBlockId.Clear();
            _blockToCells.Clear();
        }

        private bool IsTargetCellAvailable(Vector2Int targetCell, int? ignoreBlockId)
        {
            if (!_grid.IsInsideBoard(targetCell))
            {
                return false;
            }

            if (_cellToBlockId.TryGetValue(targetCell, out int occupantId))
            {
                if (!ignoreBlockId.HasValue || occupantId != ignoreBlockId.Value)
                {
                    return false;
                }
            }

            return true;
        }

        private void CommitMove(int blockId, List<Vector2Int> currentCells, List<Vector2Int> newCells)
        {
            for (int i = 0; i < currentCells.Count; i++)
            {
                _cellToBlockId.Remove(currentCells[i]);
            }

            currentCells.Clear();
            for (int i = 0; i < newCells.Count; i++)
            {
                Vector2Int cell = newCells[i];
                currentCells.Add(cell);
                _cellToBlockId[cell] = blockId;
            }
        }
    }
}
