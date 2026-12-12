using UnityEngine;

namespace WaterBlocks.Puzzle
{
    public enum WaterTransferFailureReason
    {
        None = 0,
        SourceNotFound = 1,
        TargetNotFound = 2,
        SameBlock = 3,
        EmptySource = 4,
        FullTarget = 5,
        ColorMismatch = 6,
        InvalidAmount = 7,
        InsufficientSourceWater = 8,
        InsufficientTargetCapacity = 9,
        UnconfirmedTransferRule = 10,
        NotAdjacent = 11,
        ReceiverCannotBeSource = 12,
        NoReceiverForColor = 13,
        NoValidPathToReceiver = 14,
        PartialTransferNotAllowed = 15,
        TargetMustBeReceiver = 16
    }

    /// <summary>
    /// Structured result returned by WaterValidator and WaterSystem for every transfer attempt.
    /// </summary>
    public readonly struct WaterTransferResult
    {
        public bool Success { get; }
        public WaterTransferFailureReason FailureReason { get; }
        public int SourceBlockId { get; }
        public int TargetBlockId { get; }
        public float TransferredAmount { get; }
        public float SourceRemainingAmount { get; }
        public float TargetNewAmount { get; }
        public string DiagnosticMessage { get; }

        private WaterTransferResult(
            bool success,
            WaterTransferFailureReason failureReason,
            int sourceBlockId,
            int targetBlockId,
            float transferredAmount,
            float sourceRemainingAmount,
            float targetNewAmount,
            string diagnosticMessage)
        {
            Success = success;
            FailureReason = failureReason;
            SourceBlockId = sourceBlockId;
            TargetBlockId = targetBlockId;
            TransferredAmount = transferredAmount;
            SourceRemainingAmount = sourceRemainingAmount;
            TargetNewAmount = targetNewAmount;
            DiagnosticMessage = diagnosticMessage;
        }

        public static WaterTransferResult Succeeded(
            int sourceBlockId,
            int targetBlockId,
            float transferredAmount,
            float sourceRemainingAmount,
            float targetNewAmount)
        {
            return new WaterTransferResult(
                true,
                WaterTransferFailureReason.None,
                sourceBlockId,
                targetBlockId,
                transferredAmount,
                sourceRemainingAmount,
                targetNewAmount,
                $"Transferred {transferredAmount:0.##} water from Block {sourceBlockId} to Block {targetBlockId}.");
        }

        public static WaterTransferResult Failed(
            WaterTransferFailureReason reason,
            int sourceBlockId,
            int targetBlockId,
            string diagnosticMessage)
        {
            return new WaterTransferResult(
                false,
                reason,
                sourceBlockId,
                targetBlockId,
                0f,
                0f,
                0f,
                diagnosticMessage);
        }
    }

    /// <summary>
    /// Event payload emitted when a block's water state changes.
    /// </summary>
    public readonly struct WaterChangedEventArgs
    {
        public int BlockId { get; }
        public float CurrentAmount { get; }
        public float Capacity { get; }
        public float NormalizedFill { get; }
        public Color BlockColor { get; }

        public WaterChangedEventArgs(int blockId, float currentAmount, float capacity, Color blockColor)
        {
            BlockId = blockId;
            CurrentAmount = currentAmount;
            Capacity = capacity;
            NormalizedFill = capacity > 0f ? Mathf.Clamp01(currentAmount / capacity) : 0f;
            BlockColor = blockColor;
        }
    }
}
