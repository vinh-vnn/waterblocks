using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using WaterBlocks.Blocks;

namespace WaterBlocks.Level.Editor
{
    /// <summary>
    /// Creates an editable Level_01 ScriptableObject asset populated with the confirmed GDD Level 1 elements
    /// (1 Blue Receiver, 2 small Blue Storage blocks, tutorial text "Drag to move the blocks.").
    /// Exact coordinates/capacities should be verified against level 1-3.mp4 in the Inspector.
    /// </summary>
    public static class Level1AssetCreator
    {
        private const string AssetPath = "Assets/ScriptableObjects/Levels/Level_01.asset";

        [MenuItem("Water Blocks/Create Level 1 Asset")]
        public static void CreateLevel1Asset()
        {
            LevelConfig existing = AssetDatabase.LoadAssetAtPath<LevelConfig>(AssetPath);
            if (existing != null)
            {
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                Debug.Log($"[Level1AssetCreator] '{AssetPath}' already exists. Selected in Project window.");
                return;
            }

            var blue = new Color(0.2f, 0.55f, 0.98f, 1f);
            var level1 = ScriptableObject.CreateInstance<LevelConfig>();
            level1.Configure(
                id: 1,
                title: "Level 1",
                tutorial: "Drag to move the blocks.",
                width: 5,
                height: 8,
                size: 1f,
                blockList: new List<BlockData>
                {
                    // Blue Receiver (placeholder coordinates; adjust to match level 1-3.mp4)
                    new BlockData(
                        id: 1,
                        gridOrigin: new Vector2Int(2, 1),
                        cellOffsets: new[] { Vector2Int.zero },
                        blockColor: blue,
                        initialWaterAmount: 0f,
                        maxWaterCapacity: 2f,
                        allowedMovementAxis: MovementAxis.None,
                        tankType: WaterTankType.Receiver),

                    // Small Blue Storage Tank 1 (placeholder coordinates)
                    new BlockData(
                        id: 2,
                        gridOrigin: new Vector2Int(0, 4),
                        cellOffsets: new[] { Vector2Int.zero },
                        blockColor: blue,
                        initialWaterAmount: 1f,
                        maxWaterCapacity: 1f,
                        allowedMovementAxis: MovementAxis.Both,
                        tankType: WaterTankType.Storage),

                    // Small Blue Storage Tank 2 (placeholder coordinates)
                    new BlockData(
                        id: 3,
                        gridOrigin: new Vector2Int(4, 4),
                        cellOffsets: new[] { Vector2Int.zero },
                        blockColor: blue,
                        initialWaterAmount: 1f,
                        maxWaterCapacity: 1f,
                        allowedMovementAxis: MovementAxis.Both,
                        tankType: WaterTankType.Storage)
                });

            AssetDatabase.CreateAsset(level1, AssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = level1;
            EditorGUIUtility.PingObject(level1);
            Debug.Log($"[Level1AssetCreator] Created '{AssetPath}'. Verify exact coordinates/capacities against level 1-3.mp4.");
        }
    }
}
