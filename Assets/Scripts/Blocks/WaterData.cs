using System;
using UnityEngine;

namespace WaterBlocks.Blocks
{
    public enum WaterTankType
    {
        Storage = 0,
        Receiver = 1
    }

    /// <summary>
    /// Mutable runtime water state for a Block, initialized from BlockData configuration.
    /// Water itself uses one single shared color across the game; color matching is owned by BlockData/BlockController.
    /// </summary>
    [Serializable]
    public sealed class WaterData
    {
        public static readonly Color SharedWaterColor = new Color(0.24f, 0.78f, 1f, 0.62f);

        public WaterTankType TankType { get; }
        public float Capacity { get; }
        public float CurrentAmount { get; private set; }
        public float RemainingCapacity => Mathf.Max(0f, Capacity - CurrentAmount);
        public float NormalizedFill => Capacity > 0f ? Mathf.Clamp01(CurrentAmount / Capacity) : 0f;
        public bool IsEmpty => CurrentAmount <= 0f;
        public bool IsFull => CurrentAmount >= Capacity;

        public WaterData(
            float initialAmount,
            float capacity,
            WaterTankType tankType = WaterTankType.Storage)
        {
            if (!Enum.IsDefined(typeof(WaterTankType), tankType))
            {
                throw new ArgumentOutOfRangeException(nameof(tankType), $"Invalid WaterTankType value: {tankType}.");
            }

            if (float.IsNaN(capacity) || float.IsInfinity(capacity) || capacity <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), $"Water capacity ({capacity}) must be positive and finite.");
            }

            if (float.IsNaN(initialAmount) || float.IsInfinity(initialAmount) || initialAmount < 0f || initialAmount > capacity)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(initialAmount),
                    $"Initial water amount ({initialAmount}) must be finite and between 0 and capacity ({capacity}).");
            }

            TankType = tankType;
            Capacity = capacity;
            CurrentAmount = initialAmount;
        }

        /// <summary>
        /// Sets CurrentAmount if finite and within [0, Capacity]. Returns false without modifying state otherwise.
        /// </summary>
        public bool TrySetAmount(float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount < 0f || amount > Capacity)
            {
                return false;
            }

            CurrentAmount = amount;
            return true;
        }

        /// <summary>
        /// Sets CurrentAmount clamped to [0, Capacity], ignoring NaN/Infinity values.
        /// </summary>
        public void SetAmount(float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount))
            {
                return;
            }

            CurrentAmount = Mathf.Clamp(amount, 0f, Capacity);
        }
    }
}
