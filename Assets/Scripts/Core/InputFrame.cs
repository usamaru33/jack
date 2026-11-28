namespace BlockClimber.Core
{
    /// <summary>1ステップぶんの入力。Coreには「このステップでタップされたか」だけを渡す。</summary>
    public readonly struct InputFrame
    {
        public readonly bool Tapped;

        public InputFrame(bool tapped)
        {
            Tapped = tapped;
        }
    }
}
