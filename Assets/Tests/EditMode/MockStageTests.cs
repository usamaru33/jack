using System.Linq;
using BlockClimber.Core.Mock;
using NUnit.Framework;
using static BlockClimber.Tests.EditMode.MockTestWorld;

namespace BlockClimber.Tests.EditMode
{
    /// <summary>モック再現：ステージのランダム生成（docs/mock-html-spec.md「ステージ生成」）。</summary>
    public class MockStageTests
    {
        [Test]
        public void MS01_BlockSizeAndPosition()
        {
            var config = LoadConfig();
            var width = MockStageGenerator.BlockWidth(config, 7);
            Assert.That(width, Is.EqualTo((420f - 28f - 24f) / 7f).Within(1e-4f));
            Assert.That(MockStageGenerator.ColumnX(config, 7, 0), Is.EqualTo(14f));
            Assert.That(MockStageGenerator.ColumnX(config, 7, 6) + width, Is.EqualTo(420f - 14f).Within(1e-3f));
        }

        [Test]
        public void MS02_GeneratedStagesFollowTheRules([Values(0, 1)] int stageIndex)
        {
            var config = LoadConfig();
            var stageConfig = config.Stages[stageIndex];
            for (uint seed = 1; seed <= 300; seed++)
            {
                var stage = MockStageGenerator.Generate(config, stageIndex, seed);
                var byLayer = stage.Blocks.ToLookup(b => b.Layer);

                var baseRow = byLayer[0].ToList();
                Assert.That(baseRow.Count, Is.EqualTo(stageConfig.Columns), $"seed {seed}");
                Assert.That(baseRow.All(b => b.Type == MockBlockType.Base && b.MaxHp == config.Blocks.BaseHp && b.Top == 0f));

                for (var layer = 1; layer <= stageConfig.Layers; layer++)
                {
                    var row = byLayer[layer].ToList();
                    Assert.That(row.Any(b => b.Type == MockBlockType.Normal), $"seed {seed} layer {layer}：一撃で壊せる道がある");
                    Assert.That(row.Count, Is.GreaterThanOrEqualTo(stageConfig.Columns - 1), "穴は1層に1つまで");
                    if (layer == 1) Assert.That(row.Count, Is.EqualTo(stageConfig.Columns), "layer 1 に穴はない");
                    Assert.That(row.All(b => b.Top == layer * stageConfig.LayerSpacing));
                    Assert.That(row.All(b => b.MaxHp == MockStageGenerator.MaxHp(config, b.Type)));
                }
                Assert.That(byLayer.Count, Is.EqualTo(stageConfig.Layers + 1));
                Assert.That(stage.GoalY, Is.EqualTo((stageConfig.Layers + 1) * stageConfig.LayerSpacing - 20f));
                Assert.That(stage.GoalMeters, Is.EqualTo(stageConfig.Layers * 10));
                Assert.That(stage.Blocks.Select((b, i) => b.Id == i).All(ok => ok), "Id は配列の位置");
            }
        }

        [Test]
        public void MS03_HolesAndHardBlocksActuallyAppear()
        {
            var config = LoadConfig();
            var stages = Enumerable.Range(1, 100).Select(seed => MockStageGenerator.Generate(config, 1, (uint)seed)).ToList();
            Assert.That(stages.Any(s => s.Blocks.Count < 7 * 16), "穴がある");
            Assert.That(stages.SelectMany(s => s.Blocks).Any(b => b.Type == MockBlockType.Hard), "硬質がある");
        }

        [Test]
        public void MS04_SameSeedSameStage()
        {
            var config = LoadConfig();
            string Layout(uint seed) => string.Join(",",
                MockStageGenerator.Generate(config, 0, seed).Blocks.Select(b => $"{b.Layer}:{b.Column}:{b.Type}"));
            Assert.That(Layout(7), Is.EqualTo(Layout(7)));
            Assert.That(Layout(7), Is.Not.EqualTo(Layout(8)));
        }
    }
}
