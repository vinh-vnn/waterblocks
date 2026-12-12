using System.Collections.Generic;
using UnityEngine;
using WaterBlocks.Board;

namespace WaterBlocks.Blocks
{
    /// <summary>
    /// Temporary scene setup on a 5x8 board demonstrating Receivers, Storage tanks,
    /// multiple BlockColors, 1x1/horizontal/vertical/L-shaped blocks, and movement axes.
    /// </summary>
    public sealed class BlockTestSetup : MonoBehaviour
    {
        [SerializeField] private BoardView boardView;
        [SerializeField] private BlockManager blockManager;
        [SerializeField] private bool spawnOnStart = true;
        [SerializeField] private List<BlockData> testBlocks = new List<BlockData>();

        private void Reset()
        {
            PopulateDefaultTestBlocks();
        }

        private void Start()
        {
            if (spawnOnStart)
            {
                SpawnTestBlocks();
            }
        }

        [ContextMenu("Populate Default Test Blocks")]
        public void PopulateDefaultTestBlocks()
        {
            var cyan = new Color(0.15f, 0.78f, 0.95f, 1f);
            var magenta = new Color(0.88f, 0.28f, 0.72f, 1f);

            testBlocks = new List<BlockData>
            {
                // 1. Unique Receiver Cyan (non-empty: 1/6, locked) at (0, 0)
                new BlockData(
                    id: 1,
                    gridOrigin: new Vector2Int(0, 0),
                    cellOffsets: new[] { new Vector2Int(0, 0) },
                    blockColor: cyan,
                    initialWaterAmount: 1f,
                    maxWaterCapacity: 6f,
                    allowedMovementAxis: MovementAxis.None,
                    tankType: WaterTankType.Receiver),

                // 2. Horizontal 2-cell Storage Cyan (2/2) at (2, 0) -> slide left to (1, 0) to touch Receiver
                new BlockData(
                    id: 2,
                    gridOrigin: new Vector2Int(2, 0),
                    cellOffsets: new[] { new Vector2Int(0, 0), new Vector2Int(1, 0) },
                    blockColor: cyan,
                    initialWaterAmount: 2f,
                    maxWaterCapacity: 2f,
                    allowedMovementAxis: MovementAxis.Horizontal,
                    tankType: WaterTankType.Storage),

                // 3. L-shaped Storage Cyan (3/3) at (3, 2) -> connect to ID 2 or Receiver for chain/transfer
                new BlockData(
                    id: 3,
                    gridOrigin: new Vector2Int(3, 2),
                    cellOffsets: new[] { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 0) },
                    blockColor: cyan,
                    initialWaterAmount: 3f,
                    maxWaterCapacity: 3f,
                    allowedMovementAxis: MovementAxis.Both,
                    tankType: WaterTankType.Storage),

                // 4. Unique Receiver Magenta (empty: 0/2, locked) at (0, 7)
                new BlockData(
                    id: 4,
                    gridOrigin: new Vector2Int(0, 7),
                    cellOffsets: new[] { new Vector2Int(0, 0) },
                    blockColor: magenta,
                    initialWaterAmount: 0f,
                    maxWaterCapacity: 2f,
                    allowedMovementAxis: MovementAxis.None,
                    tankType: WaterTankType.Receiver),

                // 5. Vertical 2-cell Storage Magenta (2/2) at (0, 4) -> slide up to (0, 5) to touch Receiver Magenta,
                // or down to (0, 1) to test color mismatch against Receiver Cyan
                new BlockData(
                    id: 5,
                    gridOrigin: new Vector2Int(0, 4),
                    cellOffsets: new[] { new Vector2Int(0, 0), new Vector2Int(0, 1) },
                    blockColor: magenta,
                    initialWaterAmount: 2f,
                    maxWaterCapacity: 2f,
                    allowedMovementAxis: MovementAxis.Vertical,
                    tankType: WaterTankType.Storage)
            };
        }

        [ContextMenu("Spawn Test Blocks")]
        public void SpawnTestBlocks()
        {
            if (boardView == null || blockManager == null)
            {
                Debug.LogWarning("[BlockTestSetup] Assign BoardView and BlockManager before spawning.");
                return;
            }

            if (testBlocks == null || testBlocks.Count == 0)
            {
                PopulateDefaultTestBlocks();
            }

            blockManager.Initialize(boardView.Grid, boardView.Occupancy);
            blockManager.ClearAllBlocks();

            for (int i = 0; i < testBlocks.Count; i++)
            {
                if (blockManager.TryCreateBlock(testBlocks[i], out BlockController controller) &&
                    blockManager.TryGetBlockView(controller.Id, out BlockView view) &&
                    view != null)
                {
                    WaterView waterView = view.GetComponentInChildren<WaterView>();
                    if (waterView != null)
                    {
                        waterView.UpdateVisual(controller.Water);
                    }
                }
                else
                {
                    Debug.LogWarning($"[BlockTestSetup] Failed to spawn test block at index {i} (ID {testBlocks[i]?.Id}).");
                }
            }
        }

        [ContextMenu("Clear Test Blocks")]
        public void ClearTestBlocks()
        {
            if (blockManager != null)
            {
                blockManager.ClearAllBlocks();
            }
        }
    }
}
