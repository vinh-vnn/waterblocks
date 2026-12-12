using System;
using System.Collections.Generic;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Board;

namespace WaterBlocks.Puzzle
{
    /// <summary>
    /// Executes validated, atomic water transfers between blocks and emits change notifications.
    /// Enforces Storage-to-Receiver transfer, BlockColor matching, direct orthogonal grid-edge adjacency,
    /// full-amount transfers, and safe removal of emptied Storage tanks.
    /// </summary>
    public sealed class WaterSystem
    {
        private readonly BlockManager _blockManager;
        private readonly Func<int, BlockController> _blockLookup;
        private readonly Func<GridOccupancy> _occupancyProvider;
        private readonly WaterValidator _validator;
        private readonly Func<WaterData, WaterData, float> _transferAmountRule;
        private readonly bool _enableDiagnostics;

        public event Action<WaterChangedEventArgs> OnWaterChanged;

        public WaterSystem(
            BlockManager blockManager,
            WaterValidator validator = null,
            Func<WaterData, WaterData, float> transferAmountRule = null,
            bool enableDiagnostics = true)
        {
            _blockManager = blockManager ?? throw new ArgumentNullException(nameof(blockManager));
            _blockLookup = id => _blockManager.TryGetBlock(id, out BlockController c) ? c : null;
            _occupancyProvider = () => _blockManager.Occupancy;
            _validator = validator ?? new WaterValidator();
            _transferAmountRule = transferAmountRule;
            _enableDiagnostics = enableDiagnostics;
        }

        public WaterSystem(
            Func<int, BlockController> blockLookup,
            WaterValidator validator = null,
            Func<WaterData, WaterData, float> transferAmountRule = null,
            bool enableDiagnostics = true,
            Func<IEnumerable<BlockController>> allBlocksProvider = null,
            Func<GridOccupancy> occupancyProvider = null)
        {
            _blockManager = null;
            _blockLookup = blockLookup ?? throw new ArgumentNullException(nameof(blockLookup));
            _occupancyProvider = occupancyProvider;
            _validator = validator ?? new WaterValidator();
            _transferAmountRule = transferAmountRule;
            _enableDiagnostics = enableDiagnostics;
        }

        /// <summary>
        /// Validates direct grid-edge adjacency to the unique same-color Receiver, transfers the full water
        /// amount of sourceBlockId, emits OnWaterChanged, and optionally removes the emptied Storage tank immediately.
        /// </summary>
        public bool TryTransferStorageToReceiver(
            int sourceBlockId,
            WaterReceiverRegistry registry,
            out WaterTransferResult result,
            bool removeSourceImmediately = true)
        {
            if (!TryResolveSourceAndReceiver(sourceBlockId, registry, out BlockController source, out BlockController receiver, out result))
            {
                LogDiagnostic(result);
                return false;
            }

            return ValidateAndCommitFullTransfer(source, receiver, removeSourceImmediately, out result);
        }

        /// <summary>
        /// Re-validates full transfer preconditions including direct grid-edge adjacency and Receiver capacity,
        /// then commits the atomic transfer for a Storage-to-Receiver step.
        /// </summary>
        internal bool TryCommitValidatedChainStep(
            int sourceBlockId,
            WaterReceiverRegistry registry,
            out WaterTransferResult result,
            bool removeSourceImmediately = false)
        {
            if (!TryResolveSourceAndReceiver(sourceBlockId, registry, out BlockController source, out BlockController receiver, out result))
            {
                LogDiagnostic(result);
                return false;
            }

            return ValidateAndCommitFullTransfer(source, receiver, removeSourceImmediately, out result);
        }

        /// <summary>
        /// Attempts a transfer using the configured transferAmountRule.
        /// Fails with UnconfirmedTransferRule if no rule has been confirmed/configured.
        /// </summary>
        public bool TryTransfer(int sourceBlockId, int targetBlockId, out WaterTransferResult result)
        {
            if (_transferAmountRule == null)
            {
                result = WaterTransferResult.Failed(
                    WaterTransferFailureReason.UnconfirmedTransferRule,
                    sourceBlockId,
                    targetBlockId,
                    "Water transfer aborted: transfer amount rule is not confirmed.");
                LogDiagnostic(result);
                return false;
            }

            BlockController source = _blockLookup(sourceBlockId);
            BlockController target = _blockLookup(targetBlockId);
            if (source == null || target == null)
            {
                result = _validator.ValidateTransfer(source, target, 1f);
                LogDiagnostic(result);
                return false;
            }

            float computedAmount = _transferAmountRule(source.Water, target.Water);
            return TryTransfer(sourceBlockId, targetBlockId, computedAmount, out result);
        }

        /// <summary>
        /// Attempts to transfer an explicit amount of water from sourceBlockId to targetBlockId.
        /// Validates all preconditions before mutating either block.
        /// </summary>
        public bool TryTransfer(
            int sourceBlockId,
            int targetBlockId,
            float requestedAmount,
            out WaterTransferResult result)
        {
            BlockController source = _blockLookup(sourceBlockId);
            BlockController target = _blockLookup(targetBlockId);
            GridOccupancy occupancy = _occupancyProvider?.Invoke();

            WaterTransferResult validation = _validator.ValidateTransfer(
                source,
                target,
                requestedAmount,
                occupancy,
                requireDirectAdjacency: true,
                requireFullTransfer: true);
            if (!validation.Success)
            {
                result = validation;
                LogDiagnostic(result);
                return false;
            }

            return CommitAtomicTransfer(source, target, requestedAmount, out result);
        }

        private bool TryResolveSourceAndReceiver(
            int sourceBlockId,
            WaterReceiverRegistry registry,
            out BlockController source,
            out BlockController receiver,
            out WaterTransferResult errorResult)
        {
            receiver = null;
            source = _blockLookup(sourceBlockId);

            if (source == null)
            {
                errorResult = WaterTransferResult.Failed(
                    WaterTransferFailureReason.SourceNotFound,
                    sourceBlockId,
                    -1,
                    $"Water transfer rejected: source Block {sourceBlockId} does not exist.");
                return false;
            }

            if (source.TankType != WaterTankType.Storage)
            {
                errorResult = WaterTransferResult.Failed(
                    WaterTransferFailureReason.ReceiverCannotBeSource,
                    source.Id,
                    -1,
                    $"Water transfer rejected: Block {source.Id} is a Receiver and cannot transfer water out.");
                return false;
            }

            if (registry == null || !registry.TryGetReceiver(source.BlockColor, out receiver) || receiver == null)
            {
                errorResult = WaterTransferResult.Failed(
                    WaterTransferFailureReason.NoReceiverForColor,
                    source.Id,
                    -1,
                    $"Water transfer rejected: no unique Receiver registered for Block {source.Id}'s block color.");
                return false;
            }

            errorResult = default;
            return true;
        }

        private bool ValidateAndCommitFullTransfer(
            BlockController source,
            BlockController receiver,
            bool removeSourceImmediately,
            out WaterTransferResult result)
        {
            float fullAmount = source.CurrentWaterAmount;
            GridOccupancy occupancy = _occupancyProvider?.Invoke();
            WaterTransferResult validation = _validator.ValidateTransfer(
                source,
                receiver,
                fullAmount,
                occupancy,
                requireDirectAdjacency: true,
                requireFullTransfer: true);
            if (!validation.Success)
            {
                result = validation;
                LogDiagnostic(result);
                return false;
            }

            if (!CommitAtomicTransfer(source, receiver, fullAmount, out result))
            {
                return false;
            }

            if (removeSourceImmediately)
            {
                _blockManager?.RemoveBlock(source.Id);
            }

            return true;
        }

        private bool CommitAtomicTransfer(
            BlockController source,
            BlockController target,
            float amount,
            out WaterTransferResult result)
        {
            float originalSourceAmount = source.Water.CurrentAmount;
            float newSourceAmount = Mathf.Max(0f, originalSourceAmount - amount);
            float newTargetAmount = Mathf.Min(target.Water.Capacity, target.Water.CurrentAmount + amount);

            if (!source.Water.TrySetAmount(newSourceAmount) || !target.Water.TrySetAmount(newTargetAmount))
            {
                source.Water.TrySetAmount(originalSourceAmount);
                result = WaterTransferResult.Failed(
                    WaterTransferFailureReason.InvalidAmount,
                    source.Id,
                    target.Id,
                    "Water transfer failed during state update; no changes committed.");
                LogDiagnostic(result);
                return false;
            }

            result = WaterTransferResult.Succeeded(
                source.Id,
                target.Id,
                amount,
                source.Water.CurrentAmount,
                target.Water.CurrentAmount);

            LogDiagnostic(result);
            EmitWaterChanged(source);
            EmitWaterChanged(target);
            return true;
        }

        private void EmitWaterChanged(BlockController block)
        {
            OnWaterChanged?.Invoke(new WaterChangedEventArgs(
                block.Id,
                block.Water.CurrentAmount,
                block.Water.Capacity,
                block.BlockColor));
        }

        private void LogDiagnostic(WaterTransferResult result)
        {
            if (!_enableDiagnostics)
            {
                return;
            }

            if (result.Success)
            {
                Debug.Log($"[WaterSystem] {result.DiagnosticMessage}");
            }
            else
            {
                Debug.LogWarning($"[WaterSystem] {result.DiagnosticMessage}");
            }
        }
    }
}
