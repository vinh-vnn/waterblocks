using System;
using System.Collections.Generic;
using WaterBlocks.Blocks;

namespace WaterBlocks.Puzzle
{
    /// <summary>
    /// Evaluates level completion strictly from logical WaterData of all Receiver blocks,
    /// including Receivers that were removed after reaching full capacity.
    /// Guarantees completion fires at most once per level and never while transfer resolution is active.
    /// </summary>
    public sealed class PuzzleCompletionChecker
    {
        private const float FillEpsilon = 0.0001f;

        private readonly HashSet<int> _completedReceiverIds = new HashSet<int>();

        public bool IsLevelCompleted { get; private set; }

        public event Action OnLevelCompleted;

        public void Reset()
        {
            IsLevelCompleted = false;
            _completedReceiverIds.Clear();
        }

        /// <summary>
        /// Records a Receiver ID that reached full capacity (used when full Receivers are removed from the board).
        /// </summary>
        public void MarkReceiverCompleted(int receiverBlockId)
        {
            _completedReceiverIds.Add(receiverBlockId);
        }

        /// <summary>
        /// Returns true if at least one Receiver was completed (either still active & full, or already removed)
        /// and no incomplete Receiver remains active.
        /// </summary>
        public bool AreAllReceiversComplete(IEnumerable<BlockController> activeBlocks)
        {
            if (activeBlocks == null)
            {
                return false;
            }

            int completedCount = _completedReceiverIds.Count;
            foreach (BlockController block in activeBlocks)
            {
                if (block == null || block.TankType != WaterTankType.Receiver)
                {
                    continue;
                }

                if (block.Water.CurrentAmount + FillEpsilon < block.Water.Capacity)
                {
                    return false;
                }

                if (!_completedReceiverIds.Contains(block.Id))
                {
                    completedCount++;
                }
            }

            return completedCount > 0;
        }

        /// <summary>
        /// Evaluates completion after transfer resolution ends. Fires OnLevelCompleted at most once.
        /// </summary>
        public bool EvaluateCompletion(IEnumerable<BlockController> activeBlocks, bool isTransferResolving)
        {
            if (IsLevelCompleted || isTransferResolving)
            {
                return false;
            }

            if (!AreAllReceiversComplete(activeBlocks))
            {
                return false;
            }

            IsLevelCompleted = true;
            OnLevelCompleted?.Invoke();
            return true;
        }
    }
}
