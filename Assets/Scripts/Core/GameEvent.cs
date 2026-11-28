namespace BlockClimber.Core
{
    public enum GameEventKind
    {
        Jumped,
        Landed,
        HoleOpened,
        LeafTrembled,
        LeafCollapsed,
        LeafRegrown,
    }

    /// <summary>このステップで起きたこと。表示層は演出に、テストは順番と中身の確認に使う。</summary>
    public sealed class GameEvent
    {
        public GameEventKind Kind { get; }
        /// <summary>起きたステップ（1始まり。開始時のものは0）。</summary>
        public int Step { get; }
        /// <summary>Jumped の段数（1 or 2）。</summary>
        public int Stage { get; }
        public string LeafId { get; }
        /// <summary>HoleOpened の区画番号（左から0始まり）。</summary>
        public int Segment { get; }

        GameEvent(GameEventKind kind, int step, int stage = 0, string leafId = null, int segment = -1)
        {
            Kind = kind;
            Step = step;
            Stage = stage;
            LeafId = leafId;
            Segment = segment;
        }

        public static GameEvent Jumped(int step, int stage) => new GameEvent(GameEventKind.Jumped, step, stage: stage);
        public static GameEvent Landed(int step, string leafId) => new GameEvent(GameEventKind.Landed, step, leafId: leafId);
        public static GameEvent HoleOpened(int step, string leafId, int segment) => new GameEvent(GameEventKind.HoleOpened, step, leafId: leafId, segment: segment);
        public static GameEvent LeafTrembled(int step, string leafId) => new GameEvent(GameEventKind.LeafTrembled, step, leafId: leafId);
        public static GameEvent LeafCollapsed(int step, string leafId) => new GameEvent(GameEventKind.LeafCollapsed, step, leafId: leafId);
        public static GameEvent LeafRegrown(int step, string leafId) => new GameEvent(GameEventKind.LeafRegrown, step, leafId: leafId);

        public override string ToString() => $"{Kind}(step={Step}, stage={Stage}, leaf={LeafId}, segment={Segment})";
    }
}
