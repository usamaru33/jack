using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlockClimber.Core;

namespace BlockClimber.Tests.EditMode
{
    /// <summary>テスト用の設定・ステージの読み込みと、シミュレーションを進める補助。</summary>
    static class TestWorld
    {
        public static string ProjectFile(string relativePath) =>
            Path.Combine(Directory.GetCurrentDirectory(), relativePath);

        /// <summary>本番の設定（Assets/Config/game_config.json）を毎回新しく読む。テストで書き換えてよい。</summary>
        public static GameConfig LoadConfig() =>
            GameConfig.FromJson(File.ReadAllText(ProjectFile("Assets/Config/game_config.json")));

        public static IEnumerable<string> LevelFiles() =>
            Directory.GetFiles(ProjectFile("Assets/Levels"), "*.json").OrderBy(path => path);

        public static LevelData LoadLevel(string fileName) =>
            LevelData.FromJson(File.ReadAllText(ProjectFile(Path.Combine("Assets/Levels", fileName))));

        public static LeafData Leaf(string id, float x, float y, int segments, string type) =>
            new LeafData { Id = id, X = x, Y = y, Segments = segments, Type = type };

        public static LevelData Level(params LeafData[] leaves) =>
            new LevelData { Phase = 1, Name = "test", Height = 20f, Leaves = leaves.ToList() };

        public static Simulation Start(GameConfig config, LevelData level)
        {
            var sim = new Simulation(config, new LevelSet(new[] { level }), 0);
            sim.DrainEvents(); // 開始時の着地は捨てる
            return sim;
        }

        /// <summary>1ステップ進めて、そのステップのイベントを返す。</summary>
        public static IReadOnlyList<GameEvent> Step(Simulation sim, bool tap = false)
        {
            sim.Step(new InputFrame(tap));
            return sim.DrainEvents();
        }

        /// <summary>条件を満たすイベントが出るまで進め、そのイベントを返す。出なければ例外。</summary>
        public static GameEvent StepUntil(Simulation sim, Func<GameEvent, bool> match, int maxSteps = 10000)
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

        /// <summary>条件を満たすまで進め、満たしたステップのイベントを返す。満たさなければ例外。</summary>
        public static IReadOnlyList<GameEvent> StepUntilState(Simulation sim, Func<GameSnapshot, bool> condition, int maxSteps = 10000)
        {
            for (var i = 0; i < maxSteps; i++)
            {
                var events = Step(sim);
                if (condition(sim.Snapshot)) return events;
            }
            throw new InvalidOperationException($"{maxSteps} ステップ以内に条件を満たさなかった");
        }

        public static List<GameEvent> Run(Simulation sim, int steps, Func<int, GameSnapshot, bool> tapWhen = null)
        {
            var events = new List<GameEvent>();
            for (var i = 0; i < steps; i++)
            {
                var tap = tapWhen != null && tapWhen(sim.StepCount + 1, sim.Snapshot);
                events.AddRange(Step(sim, tap));
            }
            return events;
        }
    }
}
