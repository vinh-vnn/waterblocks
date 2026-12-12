using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Level;
using WaterBlocks.Puzzle;
using Object = UnityEngine.Object;

namespace WaterBlocks.Tests.EditMode
{
    [TestFixture]
    public sealed class WaterSystemTests
    {
        private static readonly Vector2Int[] Shape1x1 = { Vector2Int.zero };

        [Test]
        public void WaterData_ValidInitialization_SetsPropertiesCorrectly()
        {
            var water = new WaterData(initialAmount: 1.5f, capacity: 4f);

            Assert.AreEqual(1.5f, water.CurrentAmount, 0.0001f);
            Assert.AreEqual(4f, water.Capacity, 0.0001f);
            Assert.AreEqual(2.5f, water.RemainingCapacity, 0.0001f);
            Assert.AreEqual(0.375f, water.NormalizedFill, 0.0001f);
            Assert.IsFalse(water.IsEmpty);
            Assert.IsFalse(water.IsFull);
        }

        [Test]
        public void WaterData_NonPositiveCapacity_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaterData(0f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaterData(0f, -2f));
        }

        [Test]
        public void WaterData_NegativeAmount_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaterData(-0.1f, 2f));
        }

        [Test]
        public void WaterData_AmountExceedingCapacity_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaterData(2.5f, 2f));
        }

        [Test]
        public void Transfer_ToSelf_IsRejected()
        {
            BlockController block = CreateBlock(1, Color.cyan, 2f, 4f);
            WaterSystem system = CreateSystem(new[] { block });

            bool ok = system.TryTransfer(1, 1, 1f, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.SameBlock, result.FailureReason);
            Assert.AreEqual(2f, block.CurrentWaterAmount, 0.0001f);
        }

        [Test]
        public void Transfer_FromEmptySource_IsRejected()
        {
            BlockController source = CreateBlock(1, Color.cyan, 0f, 4f, Vector2Int.zero, WaterTankType.Storage);
            BlockController target = CreateBlock(2, Color.cyan, 1f, 4f, Vector2Int.right, WaterTankType.Receiver);
            WaterSystem system = CreateSystem(new[] { source, target });

            bool ok = system.TryTransfer(1, 2, 1f, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.EmptySource, result.FailureReason);
            Assert.AreEqual(0f, source.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(1f, target.CurrentWaterAmount, 0.0001f);
        }

        [Test]
        public void Transfer_ToFullTarget_IsRejected()
        {
            BlockController source = CreateBlock(1, Color.cyan, 2f, 4f, Vector2Int.zero, WaterTankType.Storage);
            BlockController target = CreateBlock(2, Color.cyan, 4f, 4f, Vector2Int.right, WaterTankType.Receiver);
            WaterSystem system = CreateSystem(new[] { source, target });

            bool ok = system.TryTransfer(1, 2, 2f, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.FullTarget, result.FailureReason);
            Assert.AreEqual(2f, source.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(4f, target.CurrentWaterAmount, 0.0001f);
        }

        [Test]
        public void Transfer_IncompatibleColors_WhenRuleConfigured_IsRejected()
        {
            BlockController source = CreateBlock(1, Color.cyan, 2f, 4f, Vector2Int.zero, WaterTankType.Storage);
            BlockController target = CreateBlock(2, Color.magenta, 1f, 4f, Vector2Int.right, WaterTankType.Receiver);

            var validator = new WaterValidator((s, t) => WaterValidator.AreColorsEqual(s.BlockColor, t.BlockColor));
            WaterSystem system = CreateSystem(new[] { source, target }, validator);

            bool ok = system.TryTransfer(1, 2, 2f, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.ColorMismatch, result.FailureReason);
            Assert.AreEqual(2f, source.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(1f, target.CurrentWaterAmount, 0.0001f);
        }

        [Test]
        public void Transfer_WithoutConfirmedAmountRule_RejectsInsteadOfAssuming()
        {
            BlockController source = CreateBlock(1, Color.cyan, 3f, 4f, Vector2Int.zero, WaterTankType.Storage);
            BlockController target = CreateBlock(2, Color.cyan, 1f, 4f, Vector2Int.right, WaterTankType.Receiver);
            WaterSystem system = CreateSystem(new[] { source, target });

            bool ok = system.TryTransfer(1, 2, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.UnconfirmedTransferRule, result.FailureReason);
            Assert.AreEqual(3f, source.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(1f, target.CurrentWaterAmount, 0.0001f);
        }

        [Test]
        public void Transfer_ValidRequest_UpdatesSourceTargetAndEmitsEvents()
        {
            BlockController source = CreateBlock(1, Color.cyan, 1.5f, 4f, Vector2Int.zero, WaterTankType.Storage);
            BlockController target = CreateBlock(2, Color.cyan, 1f, 4f, Vector2Int.right, WaterTankType.Receiver);
            WaterSystem system = CreateSystem(new[] { source, target });

            var events = new List<WaterChangedEventArgs>();
            system.OnWaterChanged += args => events.Add(args);

            bool ok = system.TryTransfer(1, 2, 1.5f, out WaterTransferResult result);

            Assert.IsTrue(ok);
            Assert.AreEqual(WaterTransferFailureReason.None, result.FailureReason);
            Assert.AreEqual(1.5f, result.TransferredAmount, 0.0001f);
            Assert.AreEqual(0f, result.SourceRemainingAmount, 0.0001f);
            Assert.AreEqual(2.5f, result.TargetNewAmount, 0.0001f);

            Assert.AreEqual(0f, source.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(2.5f, target.CurrentWaterAmount, 0.0001f);

            Assert.AreEqual(2, events.Count);
            Assert.AreEqual(1, events[0].BlockId);
            Assert.AreEqual(0f, events[0].CurrentAmount, 0.0001f);
            Assert.AreEqual(2, events[1].BlockId);
            Assert.AreEqual(2.5f, events[1].CurrentAmount, 0.0001f);
        }

        [Test]
        public void Transfer_FailedRequest_LeavesBothBlocksUnchanged()
        {
            BlockController source = CreateBlock(1, Color.cyan, 1f, 4f, Vector2Int.zero, WaterTankType.Storage);
            BlockController target = CreateBlock(2, Color.cyan, 3.5f, 4f, Vector2Int.right, WaterTankType.Receiver);
            WaterSystem system = CreateSystem(new[] { source, target });

            // Full transfer of 1f exceeds target remaining capacity (0.5f)
            bool ok = system.TryTransfer(1, 2, 1f, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.InsufficientTargetCapacity, result.FailureReason);
            Assert.AreEqual(1f, source.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(3.5f, target.CurrentWaterAmount, 0.0001f);
        }

        [Test]
        public void WaterView_DisplaysCorrectFillPercentage_AndUpdatesAfterTransfer()
        {
            BlockController source = CreateBlock(1, Color.blue, 3f, 3f, Vector2Int.zero, WaterTankType.Storage);
            BlockController target = CreateBlock(2, Color.blue, 1f, 4f, Vector2Int.right, WaterTankType.Receiver);
            WaterSystem system = CreateSystem(new[] { source, target });

            var viewGo = new GameObject("TestWaterView");
            WaterView targetView = viewGo.AddComponent<WaterView>();

            try
            {
                targetView.UpdateVisual(target.Water);
                Assert.AreEqual(0.25f, targetView.DisplayedFill, 0.0001f);
                Assert.AreEqual(WaterData.SharedWaterColor, targetView.DisplayedColor);

                system.OnWaterChanged += args =>
                {
                    if (args.BlockId == target.Id)
                    {
                        targetView.UpdateVisual(args.NormalizedFill);
                    }
                };

                Assert.IsTrue(system.TryTransfer(1, 2, 3f, out _));
                Assert.AreEqual(1f, targetView.DisplayedFill, 0.0001f);
                Assert.IsTrue(targetView.IsFullVisual);
            }
            finally
            {
                Object.DestroyImmediate(viewGo);
            }
        }

        [Test]
        public void Transfer_ToStorageTarget_IsRejected()
        {
            BlockController source = CreateBlock(1, Color.cyan, 1f, 2f, Vector2Int.zero, WaterTankType.Storage);
            BlockController targetStorage = CreateBlock(2, Color.cyan, 0f, 3f, Vector2Int.right, WaterTankType.Storage);
            WaterSystem system = CreateSystem(new[] { source, targetStorage });

            bool ok = system.TryTransfer(1, 2, 1f, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.TargetMustBeReceiver, result.FailureReason);
            Assert.AreEqual(1f, source.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(0f, targetStorage.CurrentWaterAmount, 0.0001f);
        }

        [Test]
        public void Transfer_NonAdjacentBlocks_IsRejected()
        {
            BlockController source = CreateBlock(1, Color.cyan, 1f, 2f, Vector2Int.zero, WaterTankType.Storage);
            BlockController diagonalReceiver = CreateBlock(2, Color.cyan, 0f, 3f, new Vector2Int(1, 1), WaterTankType.Receiver);
            WaterSystem system = CreateSystem(new[] { source, diagonalReceiver });

            bool ok = system.TryTransfer(1, 2, 1f, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.NotAdjacent, result.FailureReason);
            Assert.AreEqual(1f, source.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(0f, diagonalReceiver.CurrentWaterAmount, 0.0001f);
        }

        [Test]
        public void Transfer_PartialAmount_IsRejected()
        {
            BlockController source = CreateBlock(1, Color.cyan, 3f, 4f, Vector2Int.zero, WaterTankType.Storage);
            BlockController receiver = CreateBlock(2, Color.cyan, 0f, 4f, Vector2Int.right, WaterTankType.Receiver);
            WaterSystem system = CreateSystem(new[] { source, receiver });

            bool ok = system.TryTransfer(1, 2, 1.5f, out WaterTransferResult result);

            Assert.IsFalse(ok);
            Assert.AreEqual(WaterTransferFailureReason.PartialTransferNotAllowed, result.FailureReason);
            Assert.AreEqual(3f, source.CurrentWaterAmount, 0.0001f);
            Assert.AreEqual(0f, receiver.CurrentWaterAmount, 0.0001f);
        }

        [Test]
        public void WaterData_AndBlockData_RejectNaNInfinityAndInvalidEnums()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaterData(float.NaN, 2f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaterData(0f, float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaterData(0f, 2f, (WaterTankType)99));

            var water = new WaterData(1f, 2f);
            Assert.IsFalse(water.TrySetAmount(float.NaN));
            Assert.IsFalse(water.TrySetAmount(float.PositiveInfinity));
            water.SetAmount(float.NaN);
            water.SetAmount(float.NegativeInfinity);
            Assert.AreEqual(1f, water.CurrentAmount, 0.0001f);

            var badCap = new BlockData(1, Vector2Int.zero, Shape1x1, Color.blue, 0f, 1f);
            typeof(BlockData).GetField("maxWaterCapacity", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.SetValue(badCap, float.NaN);
            Assert.IsFalse(badCap.IsValid(out _));

            var badAxis = new BlockData(2, Vector2Int.zero, Shape1x1, Color.blue, 0f, 1f);
            typeof(BlockData).GetField("allowedMovementAxis", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.SetValue(badAxis, (MovementAxis)42);
            Assert.IsFalse(badAxis.IsValid(out _));

            Assert.Throws<ArgumentOutOfRangeException>(() => new BoardGrid(4, 5, float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BoardGrid(4, 5, float.PositiveInfinity));

            var badLevel = ScriptableObject.CreateInstance<LevelConfig>();
            try
            {
                badLevel.Configure(1, "Level 1", "", 4, 5, float.PositiveInfinity, new[]
                {
                    new BlockData(1, Vector2Int.zero, Shape1x1, Color.blue, 0f, 1f, MovementAxis.Both, WaterTankType.Receiver)
                });
                Assert.IsFalse(badLevel.Validate(out _));
            }
            finally
            {
                Object.DestroyImmediate(badLevel);
            }
        }

        private static BlockController CreateBlock(
            int id,
            Color color,
            float initialWater,
            float capacity,
            Vector2Int gridOrigin = default,
            WaterTankType tankType = WaterTankType.Storage)
        {
            var data = new BlockData(id, gridOrigin, Shape1x1, color, initialWater, capacity, MovementAxis.Both, tankType);
            return new BlockController(data);
        }

        private static WaterSystem CreateSystem(IEnumerable<BlockController> blocks, WaterValidator validator = null)
        {
            var map = new Dictionary<int, BlockController>();
            foreach (BlockController b in blocks)
            {
                map[b.Id] = b;
            }

            return new WaterSystem(
                id => map.TryGetValue(id, out BlockController c) ? c : null,
                validator,
                transferAmountRule: null,
                enableDiagnostics: false);
        }
    }
}
