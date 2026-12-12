using System.Collections.Generic;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Board;

namespace WaterBlocks.Puzzle
{
    /// <summary>
    /// Collects same-color Storage tanks directly edge-adjacent to a Receiver
    /// using GridOccupancy and occupied Grid cells.
    /// </summary>
    public sealed class WaterChainResolver
    {
        private readonly HashSet<int> _visitedBuffer = new HashSet<int>();

        /// <summary>
        /// Collects only same-color Storage tanks that are DIRECTLY edge-adjacent to the Receiver
        /// in GridOccupancy (orthogonal edges only, no indirect chaining through other Storage tanks).
        /// </summary>
        public List<BlockController> GetDirectlyAdjacentStorageTanks(
            BlockController receiver,
            IReadOnlyDictionary<int, BlockController> activeBlocks,
            GridOccupancy occupancy = null)
        {
            var adjacent = new List<BlockController>();
            if (receiver == null || receiver.TankType != WaterTankType.Receiver || activeBlocks == null)
            {
                return adjacent;
            }

            _visitedBuffer.Clear();
            _visitedBuffer.Add(receiver.Id);

            if (occupancy != null)
            {
                IReadOnlyList<Vector2Int> cells = receiver.OccupiedCells;
                for (int i = 0; i < cells.Count; i++)
                {
                    Vector2Int cell = cells[i];
                    for (int d = 0; d < WaterValidator.OrthogonalDirections.Length; d++)
                    {
                        Vector2Int neighborCell = cell + WaterValidator.OrthogonalDirections[d];
                        if (!occupancy.TryGetBlockAtCell(neighborCell, out int neighborId) || !_visitedBuffer.Add(neighborId))
                        {
                            continue;
                        }

                        if (!activeBlocks.TryGetValue(neighborId, out BlockController candidate) ||
                            candidate == null ||
                            candidate.TankType != WaterTankType.Storage ||
                            !WaterValidator.AreColorsEqual(candidate.BlockColor, receiver.BlockColor))
                        {
                            continue;
                        }

                        adjacent.Add(candidate);
                    }
                }
            }
            else
            {
                foreach (BlockController candidate in activeBlocks.Values)
                {
                    if (candidate == null ||
                        !_visitedBuffer.Add(candidate.Id) ||
                        candidate.TankType != WaterTankType.Storage ||
                        !WaterValidator.AreColorsEqual(candidate.BlockColor, receiver.BlockColor))
                    {
                        continue;
                    }

                    if (WaterValidator.AreBlocksEdgeAdjacent(receiver, candidate))
                    {
                        adjacent.Add(candidate);
                    }
                }
            }

            return adjacent;
        }
    }
}
