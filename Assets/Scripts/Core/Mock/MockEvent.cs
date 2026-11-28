using System.Collections.Generic;

namespace BlockClimber.Core.Mock
{
    public enum MockEventKind
    {
        /// <summary>Stage＝1 or 2。</summary>
        Jumped,
        /// <summary>左右の壁で反射。Side＝−1（左）／+1（右）。</summary>
        WallBounced,
        /// <summary>ブロックに当たってHPが減った（壊れていない）。</summary>
        BlockDamaged,
        /// <summary>ブロックが壊れた。</summary>
        BlockBroken,
        /// <summary>下から当たったがダメージ0（2段目や落下中）。</summary>
        NoBreak,
        Cleared,
        GameOver,
    }

    public enum MockHitDirection
    {
        None,
        /// <summary>上から着地。</summary>
        Top,
        /// <summary>下から突き上げ。</summary>
        Bottom,
        Side,
    }

    /// <summary>このステップで起きたこと。表示層は演出・音に、テストは確認に使う。</summary>
    public sealed class MockEvent
    {
        public MockEventKind Kind { get; }
        public int Step { get; }
        public int Stage { get; }
        public int Side { get; }
        /// <summary>当たったブロックのID。ブロックに関係なければ −1。</summary>
        public int BlockId { get; }
        public MockHitDirection Direction { get; }
        public int Damage { get; }
        /// <summary>当たった後の残りHP。</summary>
        public int RemainingHp { get; }

        MockEvent(MockEventKind kind, int step, int stage = 0, int side = 0, int blockId = -1,
            MockHitDirection direction = MockHitDirection.None, int damage = 0, int remainingHp = 0)
        {
            Kind = kind;
            Step = step;
            Stage = stage;
            Side = side;
            BlockId = blockId;
            Direction = direction;
            Damage = damage;
            RemainingHp = remainingHp;
        }

        public static MockEvent Jumped(int step, int stage) => new MockEvent(MockEventKind.Jumped, step, stage: stage);
        public static MockEvent WallBounced(int step, int side) => new MockEvent(MockEventKind.WallBounced, step, side: side);
        public static MockEvent BlockDamaged(int step, int blockId, MockHitDirection direction, int damage, int remainingHp) =>
            new MockEvent(MockEventKind.BlockDamaged, step, blockId: blockId, direction: direction, damage: damage, remainingHp: remainingHp);
        public static MockEvent BlockBroken(int step, int blockId, MockHitDirection direction, int damage) =>
            new MockEvent(MockEventKind.BlockBroken, step, blockId: blockId, direction: direction, damage: damage);
        public static MockEvent NoBreak(int step, int blockId, int remainingHp) =>
            new MockEvent(MockEventKind.NoBreak, step, blockId: blockId, direction: MockHitDirection.Bottom, remainingHp: remainingHp);
        public static MockEvent Cleared(int step) => new MockEvent(MockEventKind.Cleared, step);
        public static MockEvent GameOver(int step) => new MockEvent(MockEventKind.GameOver, step);

        public override string ToString() =>
            $"{Kind}(step={Step}, stage={Stage}, side={Side}, block={BlockId}, dir={Direction}, dmg={Damage}, hp={RemainingHp})";
    }

    public enum MockGameState
    {
        Playing,
        Cleared,
        GameOver,
    }

    public sealed class MockBallSnapshot
    {
        public float X { get; internal set; }
        public float Y { get; internal set; }
        public float VX { get; internal set; }
        public float VY { get; internal set; }
        public bool Grounded { get; internal set; }
        /// <summary>0＝地上・落下、1＝1段目で上昇中、2＝2段目。</summary>
        public int JumpStage { get; internal set; }
        public bool CanDoubleJump { get; internal set; }
    }

    public sealed class MockBlockSnapshot
    {
        public MockBlockData Data { get; internal set; }
        public int Hp { get; internal set; }
        public bool Broken => Hp <= 0;
    }

    public sealed class MockSnapshot
    {
        public int Step { get; internal set; }
        public MockGameState State { get; internal set; }
        public MockBallSnapshot Ball { get; internal set; }
        public IReadOnlyList<MockBlockSnapshot> Blocks { get; internal set; }
        public float GoalY { get; internal set; }
        public int GoalMeters { get; internal set; }
        public int LayerCount { get; internal set; }

        // 成績
        public int Jumps { get; internal set; }
        public int BlocksBroken { get; internal set; }
        /// <summary>ボール中心の最高到達点。</summary>
        public float MaxHeight { get; internal set; }
        public float ElapsedSeconds { get; internal set; }

        // HUD（今の位置から）。ゲームオーバー画面は MaxHeight から同じ式で出す（MockHud）
        public float Progress { get; internal set; }
        public int Altitude { get; internal set; }
        public int CurrentLayer { get; internal set; }

        public MockBlockSnapshot Block(int id) => Blocks[id];
    }
}
