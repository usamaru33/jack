using System;
using System.Collections.Generic;
using System.IO;
using BlockClimber.Core;
using BlockClimber.Core.Mock;

namespace BlockClimber.Tests.EditMode
{
    /// <summary>モック再現（ブロック崩し）のテスト用の補助。</summary>
    static class MockTestWorld
    {
        public static string ProjectFile(string relativePath) =>
            Path.Combine(Directory.GetCurrentDirectory(), relativePath);

        public static MockConfig LoadConfig() =>
            MockConfig.FromJson(File.ReadAllText(ProjectFile("Assets/Config/mock_config.json")));

        /// <summary>NORMAL ステージの設定で、ブロックを手置きする空のステージ。</summary>
        public static MockStageData EmptyStage(MockConfig config) =>
            MockStageGenerator.NewStage(config, config.Stages[0]);

        /// <summary>指定した層に、全列同じ種類のブロックを並べる。</summary>
        public static void AddRow(MockConfig config, MockStageData stage, int layer, MockBlockType type, params int[] skipColumns)
        {
            for (var c = 0; c < stage.Config.Columns; c++)
            {
                if (Array.IndexOf(skipColumns, c) >= 0) continue;
                MockStageGenerator.AddBlock(config, stage, layer, c, type);
            }
        }

        public static MockStageData BaseOnly(MockConfig config, params int[] skipColumns)
        {
            var stage = EmptyStage(config);
            AddRow(config, stage, 0, MockBlockType.Base, skipColumns);
            return stage;
        }

        public static IReadOnlyList<MockEvent> Step(MockSimulation sim, bool tap = false)
        {
            sim.Step(new InputFrame(tap));
            return sim.DrainEvents();
        }

        public static MockEvent StepUntil(MockSimulation sim, Func<MockEvent, bool> match, int maxSteps = 5000)
        {
            for (var i = 0; i < maxSteps; i++)
            {
                foreach (var e in Step(sim))
                {
                    if (match(e)) return e;
                }
            }
            throw new InvalidOperationException($"{maxSteps} ステップ以内にイベントが出なかった");
        }

        public static void StepUntilState(MockSimulation sim, Func<MockSnapshot, bool> condition, int maxSteps = 5000)
        {
            for (var i = 0; i < maxSteps; i++)
            {
                Step(sim);
                if (condition(sim.Snapshot)) return;
            }
            throw new InvalidOperationException($"{maxSteps} ステップ以内に条件を満たさなかった");
        }

        public static float CenterX(MockBlockData block) => (block.X + block.Right) / 2f;
    }
}
