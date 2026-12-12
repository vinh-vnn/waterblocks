using System.Collections.Generic;
using UnityEngine;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Puzzle;

namespace WaterBlocks.Level
{
    /// <summary>
    /// Data-driven ScriptableObject defining a single Water Blocks level.
    /// Reuses BlockData and WaterTankType without duplicating block or tank models.
    /// </summary>
    [CreateAssetMenu(fileName = "Level_01", menuName = "Water Blocks/Level Config")]
    public sealed class LevelConfig : ScriptableObject
    {
        [Header("Level Settings")]
        [SerializeField, Min(1)] private int levelId = 1;
        [SerializeField] private string levelTitle = "Level 1";
        [SerializeField] private string tutorialText = "Drag to move the blocks.";
        [SerializeField, Min(1)] private int boardWidth = 5;
        [SerializeField, Min(1)] private int boardHeight = 8;
        [SerializeField, Min(0.01f)] private float cellSize = 1f;

        [Header("Blocks")]
        [SerializeField] private List<BlockData> blocks = new List<BlockData>();

        public int LevelId => levelId;
        public string LevelTitle => string.IsNullOrWhiteSpace(levelTitle) ? $"Level {levelId}" : levelTitle;
        public string TutorialText => tutorialText;
        public int BoardWidth => boardWidth;
        public int BoardHeight => boardHeight;
        public float CellSize => cellSize;
        public IReadOnlyList<BlockData> Blocks => blocks;

        /// <summary>
        /// Programmatic configuration helper for tests and level builders.
        /// </summary>
        public void Configure(
            int id,
            string title,
            string tutorial,
            int width,
            int height,
            float size,
            IEnumerable<BlockData> blockList)
        {
            levelId = id;
            levelTitle = title;
            tutorialText = tutorial;
            boardWidth = width;
            boardHeight = height;
            cellSize = size;
            blocks = blockList != null ? new List<BlockData>(blockList) : new List<BlockData>();
        }

        /// <summary>
        /// Validates board dimensions, block IDs, shapes, bounds, overlaps, unique Receivers per color,
        /// and total Receiver capacity before loading.
        /// </summary>
        public bool Validate(out List<string> errors)
        {
            errors = new List<string>();

            if (boardWidth <= 0)
            {
                errors.Add($"Level {levelId}: boardWidth ({boardWidth}) must be positive.");
            }

            if (boardHeight <= 0)
            {
                errors.Add($"Level {levelId}: boardHeight ({boardHeight}) must be positive.");
            }

            if (float.IsNaN(cellSize) || float.IsInfinity(cellSize) || cellSize <= 0f)
            {
                errors.Add($"Level {levelId}: cellSize ({cellSize}) must be positive and finite.");
            }

            if (blocks == null || blocks.Count == 0)
            {
                errors.Add($"Level {levelId}: blocks list must not be empty.");
                return false;
            }

            if (errors.Count > 0)
            {
                return false;
            }

            var grid = new BoardGrid(boardWidth, boardHeight, cellSize);
            var occupancy = new GridOccupancy(grid);
            var receiverRegistry = new WaterReceiverRegistry();
            var controllers = new List<BlockController>(blocks.Count);
            var seenIds = new HashSet<int>();
            var colorsWithBlocks = new HashSet<Color32>();
            var colorLookup = new Dictionary<Color32, Color>();

            for (int i = 0; i < blocks.Count; i++)
            {
                BlockData data = blocks[i];
                if (data == null)
                {
                    errors.Add($"Level {levelId}: block entry at index {i} is null.");
                    continue;
                }

                if (!seenIds.Add(data.Id))
                {
                    errors.Add($"Level {levelId}: duplicate Block ID {data.Id}.");
                    continue;
                }

                if (!data.IsValid(out string blockError))
                {
                    errors.Add($"Level {levelId}: {blockError}");
                    continue;
                }

                // Check bounds explicitly for clearer diagnostics
                bool anyOutOfBounds = false;
                for (int c = 0; c < data.CellOffsets.Count; c++)
                {
                    Vector2Int cell = data.GridOrigin + data.CellOffsets[c];
                    if (!grid.IsInsideBoard(cell))
                    {
                        errors.Add($"Level {levelId}: Block {data.Id} cell {cell} is outside board bounds ({boardWidth}x{boardHeight}).");
                        anyOutOfBounds = true;
                    }
                }

                if (anyOutOfBounds)
                {
                    continue;
                }

                if (!occupancy.TryRegisterBlock(data.Id, data.GridOrigin, data.CellOffsets))
                {
                    errors.Add($"Level {levelId}: Block {data.Id} overlaps an existing block.");
                    continue;
                }

                var controller = new BlockController(data);
                controllers.Add(controller);

                Color32 colorKey = WaterReceiverRegistry.ToColorKey(controller.BlockColor);
                colorsWithBlocks.Add(colorKey);
                colorLookup[colorKey] = controller.BlockColor;

                if (controller.TankType == WaterTankType.Receiver)
                {
                    if (!receiverRegistry.TryRegisterReceiver(controller))
                    {
                        errors.Add($"Level {levelId}: duplicate Receiver found for block color {controller.BlockColor} (Block {controller.Id}).");
                    }
                }
            }

            if (errors.Count > 0)
            {
                return false;
            }

            foreach (Color32 colorKey in colorsWithBlocks)
            {
                Color color = colorLookup[colorKey];
                if (!receiverRegistry.HasReceiverForColor(color))
                {
                    errors.Add($"Level {levelId}: no Receiver configured for block color {color}.");
                    continue;
                }

                if (!receiverRegistry.ValidateLevelCapacityForColor(controllers, color, out float totalWater, out float receiverCapacity))
                {
                    errors.Add($"Level {levelId}: Receiver capacity ({receiverCapacity:0.##}) is insufficient for total water ({totalWater:0.##}) of block color {color}.");
                }
            }

            return errors.Count == 0;
        }
    }
}
