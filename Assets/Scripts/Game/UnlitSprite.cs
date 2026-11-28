namespace BlockClimber.Game
{
    /// <summary>
    /// スプライトは照明の影響を受けないマテリアルで描く（シーンに照明を置かないため）。
    /// URP の Universal Renderer では Sprite-Unlit-Default を明示的に割り当てる。
    /// </summary>
    public static class UnlitSprite
    {
        public const string ShaderName = "Universal Render Pipeline/2D/Sprite-Unlit-Default";
        public const string MaterialAssetPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
    }
}
