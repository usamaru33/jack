using System.Collections.Generic;
using Newtonsoft.Json;

namespace BlockClimber.Core
{
    /// <summary>
    /// ステージ配置（Levels/*.json）。座標はワールド単位で y が上向き。
    /// 葉の x は中心、y は上面。幅は segments × 区画の幅、厚みは設定の leaf.thickness。
    /// 茂みの y は下面で、rows 段ぶん上に積む。茎は背景で、走っているときだけ壁になる。
    /// </summary>
    public sealed class LevelData
    {
        public int Phase { get; set; }
        public string Name { get; set; }
        public float Height { get; set; }
        /// <summary>開始時に乗っている葉。省略時は一番低い葉。</summary>
        public string StartLeafId { get; set; }
        /// <summary>開始時の x。省略時は開始の葉の中心。</summary>
        public float? StartX { get; set; }
        public List<LeafData> Leaves { get; set; } = new List<LeafData>();
        public List<ThicketData> Thickets { get; set; } = new List<ThicketData>();
        public List<StalkData> Stalks { get; set; } = new List<StalkData>();

        public static LevelData FromJson(string json) => JsonConvert.DeserializeObject<LevelData>(json);
    }

    public sealed class LeafData
    {
        public string Id { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public int Segments { get; set; }
        public string Type { get; set; }
    }

    public sealed class ThicketData
    {
        public float Y { get; set; }
        public int Rows { get; set; }
        public List<string> FloorLeafIds { get; set; } = new List<string>();
    }

    public sealed class StalkData
    {
        public float X { get; set; }
        public float YFrom { get; set; }
        public float YTo { get; set; }
    }

    /// <summary>フェーズ順に並べたステージ配置。</summary>
    public sealed class LevelSet
    {
        public IReadOnlyList<LevelData> Phases { get; }

        public LevelSet(IReadOnlyList<LevelData> phases)
        {
            Phases = phases;
        }
    }

    public readonly struct Rect
    {
        public readonly float Left;
        public readonly float Right;
        public readonly float Bottom;
        public readonly float Top;

        public Rect(float left, float right, float bottom, float top)
        {
            Left = left;
            Right = right;
            Bottom = bottom;
            Top = top;
        }

        public bool Overlaps(Rect other) =>
            Left < other.Right && other.Left < Right && Bottom < other.Top && other.Bottom < Top;
    }

    public static class LevelGeometry
    {
        public static Rect LeafRect(LeafData leaf, GameConfig config)
        {
            var halfWidth = leaf.Segments * config.Leaf.SegmentWidth / 2f;
            return new Rect(leaf.X - halfWidth, leaf.X + halfWidth, leaf.Y - config.Leaf.Thickness, leaf.Y);
        }

        public static Rect ThicketRect(ThicketData thicket, GameConfig config) =>
            new Rect(0f, config.StageWidth, thicket.Y, thicket.Y + thicket.Rows * config.Thicket.RowHeight);

        /// <summary>地上からの1段目で、ジャックの中心が上がる高さ。</summary>
        public static float FirstJumpHeight(GameConfig config) =>
            config.Jack.FirstJumpSpeed * config.Jack.FirstJumpSpeed / (2f * config.Jack.Gravity);

        /// <summary>1段目の最高点で2段目を出したときに、さらに上がる高さ。</summary>
        public static float SecondJumpHeight(GameConfig config) =>
            config.Jack.SecondJumpSpeed * config.Jack.SecondJumpSpeed / (2f * config.Jack.Gravity);
    }
}
