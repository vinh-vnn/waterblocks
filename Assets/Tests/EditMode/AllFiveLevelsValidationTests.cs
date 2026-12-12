using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using WaterBlocks.Blocks;
using WaterBlocks.Level;

namespace WaterBlocks.Tests.EditMode
{
    [TestFixture]
    public sealed class AllFiveLevelsValidationTests
    {
        private static readonly (string Path, int Id, int Width, int Height, int BlockCount)[] ExpectedLevels =
        {
            ("Assets/ScriptableObjects/Levels/Level_01.asset", 1, 4, 5, 3),
            ("Assets/ScriptableObjects/Levels/Level_02.asset", 2, 4, 5, 6),
            ("Assets/ScriptableObjects/Levels/Level_03.asset", 3, 6, 6, 8),
            ("Assets/ScriptableObjects/Levels/Level_04.asset", 4, 6, 8, 8),
            ("Assets/ScriptableObjects/Levels/Level_05.asset", 5, 6, 8, 11)
        };

        [Test]
        public void AllFiveLevelAssets_ExistAndPassValidation()
        {
            for (int i = 0; i < ExpectedLevels.Length; i++)
            {
                var expected = ExpectedLevels[i];
                LevelConfig config = AssetDatabase.LoadAssetAtPath<LevelConfig>(expected.Path);

                Assert.IsNotNull(config, $"Missing LevelConfig asset at '{expected.Path}'.");
                Assert.AreEqual(expected.Id, config.LevelId);
                Assert.AreEqual(expected.Width, config.BoardWidth);
                Assert.AreEqual(expected.Height, config.BoardHeight);
                Assert.AreEqual(expected.BlockCount, config.Blocks.Count);

                bool valid = config.Validate(out List<string> errors);
                Assert.IsTrue(valid, $"{expected.Path} failed validation: {string.Join("; ", errors)}");
            }
        }

        [Test]
        public void Level1AndLevel2_HaveExpectedTutorialText()
        {
            LevelConfig lvl1 = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/ScriptableObjects/Levels/Level_01.asset");
            LevelConfig lvl2 = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/ScriptableObjects/Levels/Level_02.asset");

            Assert.IsNotNull(lvl1);
            Assert.IsNotNull(lvl2);
            Assert.AreEqual("Drag to move the blocks.", lvl1.TutorialText);
            Assert.AreEqual("Fill each colored block with matching water.", lvl2.TutorialText);
        }

        [Test]
        public void Level5_HasExpectedAxisRestrictedBlocks()
        {
            LevelConfig lvl5 = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/ScriptableObjects/Levels/Level_05.asset");
            Assert.IsNotNull(lvl5);

            int horizontalCount = 0;
            int verticalCount = 0;
            foreach (BlockData block in lvl5.Blocks)
            {
                if (block.AllowedMovementAxis == MovementAxis.Horizontal) horizontalCount++;
                if (block.AllowedMovementAxis == MovementAxis.Vertical) verticalCount++;
            }

            Assert.AreEqual(3, horizontalCount);
            Assert.AreEqual(4, verticalCount);
        }
    }
}
