using System.Collections.Generic;

namespace BlockClimber.Core
{
    public enum LeafState
    {
        /// <summary>まだ乗られていない（または復活した）。</summary>
        Idle,
        /// <summary>着地で崩壊のカウントが始まった。</summary>
        Counting,
        /// <summary>崩れる直前の予兆。</summary>
        Trembling,
        /// <summary>崩れて当たり判定がない。時間で復活する。</summary>
        Collapsed,
    }

    public sealed class JackSnapshot
    {
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public float VX { get; internal set; }
        public float VY { get; internal set; }
        public bool Grounded { get; internal set; }
        /// <summary>0＝地上・落下、1＝1段目で上昇中、2＝2段目。</summary>
        public int JumpStage { get; internal set; }
        public bool CanDoubleJump { get; internal set; }
        public string GroundLeafId { get; internal set; }
    }

    public sealed class LeafSnapshot
    {
        public string Id { get; internal set; }
        public LeafState State { get; internal set; }
        public IReadOnlyList<bool> Holes { get; internal set; }
        /// <summary>崩壊までの残り秒数。崩れない葉は null。</summary>
        public float? RemainingTime { get; internal set; }
    }

    /// <summary>ジャック・葉の現在の状態。</summary>
    public sealed class GameSnapshot
    {
        public int Step { get; internal set; }
        public JackSnapshot Jack { get; internal set; }
        public IReadOnlyList<LeafSnapshot> Leaves { get; internal set; }

        public LeafSnapshot Leaf(string id)
        {
            foreach (var leaf in Leaves)
            {
                if (leaf.Id == id) return leaf;
            }
            return null;
        }
    }
}
