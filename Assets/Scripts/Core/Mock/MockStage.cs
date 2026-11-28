using System;
using System.Collections.Generic;

namespace BlockClimber.Core.Mock
{
    public enum MockBlockType
    {
        Base,
        Normal,
        Hard,
    }

    /// <summary>ステージ上のブロック1つの配置。x は左端、Top は上面（y 上向き）。</summary>
    public sealed class MockBlockData
    {
        public int Id { get; set; }
        public float X { get; set; }
        public float Top { get; set; }
        public float Width { get; set; }
        public float Height { get; set; }
        public int MaxHp { get; set; }
        public int Layer { get; set; }
        public int Column { get; set; }
        public MockBlockType Type { get; set; }

        public float Right => X + Width;
        public float Bottom => Top - Height;
    }

    /// <summary>1回ぶんのステージ。ブロックは生成順（最下層 → 上の層、各層は左の列から）。</summary>
    public sealed class MockStageData
    {
        public MockStageConfig Config { get; set; }
        public List<MockBlockData> Blocks { get; set; } = new List<MockBlockData>();
        /// <summary>ボールの上端がこの高さに届いたらクリア。</summary>
        public float GoalY { get; set; }
        /// <summary>HUD の目標高度（m）。</summary>
        public int GoalMeters { get; set; }
    }

    /// <summary>
    /// 環境に依存しない乱数（xorshift32）。同じ seed なら必ず同じステージになる。
    /// </summary>
    public sealed class MockRandom
    {
        uint _state;

        public MockRandom(uint seed)
        {
            // 小さい seed でも最初から散らばるよう、かき混ぜてから使う（xorshift は 0 を避ける）
            unchecked
            {
                var z = seed + 0x9E3779B9u;
                z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
                z = (z ^ (z >> 13)) * 0xC2B2AE35u;
                z ^= z >> 16;
                _state = z == 0 ? 0x9E3779B9u : z;
            }
        }

        public uint NextUInt()
        {
            var x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>[0, 1) の乱数（24ビット精度）。</summary>
        public float NextFloat() => (NextUInt() >> 8) / 16777216f;

        /// <summary>0 以上 count 未満の整数。</summary>
        public int NextInt(int count) => (int)(NextFloat() * count);
    }

    public static class MockStageGenerator
    {
        public static float BlockWidth(MockConfig config, int columns) =>
            (config.WorldWidth - 2f * config.Blocks.SideMargin - config.Blocks.Gap * (columns - 1)) / columns;

        public static float ColumnX(MockConfig config, int columns, int column) =>
            config.Blocks.SideMargin + column * (BlockWidth(config, columns) + config.Blocks.Gap);

        /// <summary>モック仕様「ステージ生成」の手順どおりにランダム生成する。</summary>
        public static MockStageData Generate(MockConfig config, int stageIndex, uint seed)
        {
            var stage = config.Stages[stageIndex];
            var random = new MockRandom(seed);
            var data = NewStage(config, stage);

            for (var c = 0; c < stage.Columns; c++) AddBlock(config, data, 0, c, MockBlockType.Base);

            for (var layer = 1; layer <= stage.Layers; layer++)
            {
                var guaranteed = random.NextInt(stage.Columns);
                var holeColumn = -1;
                if (layer > 1 && random.NextFloat() < config.Generation.HoleCandidateChance)
                {
                    holeColumn = (guaranteed + 2 + random.NextInt(3)) % stage.Columns;
                }

                for (var c = 0; c < stage.Columns; c++)
                {
                    if (c == holeColumn && random.NextFloat() < stage.HoleChance * config.Generation.HoleChanceMultiplier) continue;
                    var type = MockBlockType.Normal;
                    if (c != guaranteed && random.NextFloat() < stage.HardRate * (0.5f + (float)layer / stage.Layers))
                    {
                        type = MockBlockType.Hard;
                    }
                    AddBlock(config, data, layer, c, type);
                }
            }
            return data;
        }

        /// <summary>テスト・手置き用：ブロックのない（ゴールだけ決めた）ステージ。</summary>
        public static MockStageData NewStage(MockConfig config, MockStageConfig stage) =>
            new MockStageData
            {
                Config = stage,
                GoalY = (stage.Layers + 1) * stage.LayerSpacing - config.Generation.GoalOffset,
                GoalMeters = stage.Layers * config.Generation.MetersPerLayer,
            };

        public static MockBlockData AddBlock(MockConfig config, MockStageData data, int layer, int column, MockBlockType type)
        {
            var stage = data.Config;
            var block = new MockBlockData
            {
                Id = data.Blocks.Count,
                X = ColumnX(config, stage.Columns, column),
                Top = layer * stage.LayerSpacing,
                Width = BlockWidth(config, stage.Columns),
                Height = config.Blocks.Height,
                MaxHp = MaxHp(config, type),
                Layer = layer,
                Column = column,
                Type = type,
            };
            data.Blocks.Add(block);
            return block;
        }

        public static int MaxHp(MockConfig config, MockBlockType type)
        {
            switch (type)
            {
                case MockBlockType.Base: return config.Blocks.BaseHp;
                case MockBlockType.Hard: return config.Blocks.HardHp;
                case MockBlockType.Normal: return config.Blocks.NormalHp;
                default: throw new ArgumentOutOfRangeException(nameof(type));
            }
        }
    }
}
