using System;
using System.Collections.Generic;
using UnityEngine;
using WaterBlocks.Blocks;

namespace WaterBlocks.Puzzle
{
    /// <summary>
    /// Enforces the rule that each water color has at most one unique Receiver tank per level,
    /// and validates total Receiver capacity against all same-color Storage tanks.
    /// </summary>
    public sealed class WaterReceiverRegistry
    {
        private readonly Dictionary<Color32, BlockController> _receiversByColor = new Dictionary<Color32, BlockController>();

        public int ReceiverCount => _receiversByColor.Count;

        /// <summary>
        /// Registers a Receiver block for its water color.
        /// Rejects non-Receiver blocks and duplicate Receivers of the same color.
        /// </summary>
        public bool TryRegisterReceiver(BlockController block)
        {
            if (block == null || block.TankType != WaterTankType.Receiver)
            {
                return false;
            }

            Color32 key = ToColorKey(block.BlockColor);
            if (_receiversByColor.ContainsKey(key))
            {
                return false;
            }

            _receiversByColor[key] = block;
            return true;
        }

        /// <summary>
        /// Clears and registers all Receiver blocks from a collection.
        /// Returns false if any color has more than one Receiver.
        /// </summary>
        public bool TryRegisterAllFromBlocks(IEnumerable<BlockController> blocks)
        {
            Clear();
            if (blocks == null)
            {
                return true;
            }

            foreach (BlockController block in blocks)
            {
                if (block == null || block.TankType != WaterTankType.Receiver)
                {
                    continue;
                }

                if (!TryRegisterReceiver(block))
                {
                    Clear();
                    return false;
                }
            }

            return true;
        }

        public bool TryGetReceiver(Color color, out BlockController receiver)
        {
            return _receiversByColor.TryGetValue(ToColorKey(color), out receiver);
        }

        public bool HasReceiverForColor(Color color)
        {
            return _receiversByColor.ContainsKey(ToColorKey(color));
        }

        public bool UnregisterReceiver(Color color)
        {
            return _receiversByColor.Remove(ToColorKey(color));
        }

        public void Clear()
        {
            _receiversByColor.Clear();
        }

        /// <summary>
        /// Validates that the unique Receiver for the given color has enough capacity
        /// to hold its current water plus all same-color Storage tanks in the level.
        /// </summary>
        public bool ValidateLevelCapacityForColor(
            IEnumerable<BlockController> allBlocks,
            Color color,
            out float totalWater,
            out float receiverCapacity)
        {
            totalWater = 0f;
            receiverCapacity = 0f;

            if (allBlocks == null || !TryGetReceiver(color, out BlockController receiver))
            {
                return false;
            }

            receiverCapacity = receiver.MaxWaterCapacity;
            totalWater = receiver.CurrentWaterAmount;

            Color32 targetKey = ToColorKey(color);
            foreach (BlockController block in allBlocks)
            {
                if (block == null || block.TankType != WaterTankType.Storage)
                {
                    continue;
                }

                if (ToColorKey(block.BlockColor).Equals(targetKey))
                {
                    totalWater += block.CurrentWaterAmount;
                }
            }

            return totalWater <= receiverCapacity;
        }

        public static Color32 ToColorKey(Color color)
        {
            return (Color32)color;
        }
    }
}
