using UnityEngine;

namespace BlockClimber.Game.Mock
{
    /// <summary>
    /// 動的フォントのテクスチャが作り直されたとき、配下の TextMesh の文字を作り直す。
    /// （UI の文字が新しい字を要求するとフォントの絵が並べ替わり、TextMesh は古い位置を指したまま崩れるため）
    /// </summary>
    public sealed class TextMeshRefresher : MonoBehaviour
    {
        void OnEnable() => Font.textureRebuilt += OnFontRebuilt;

        void OnDisable() => Font.textureRebuilt -= OnFontRebuilt;

        void OnFontRebuilt(Font font)
        {
            foreach (var mesh in GetComponentsInChildren<TextMesh>(true))
            {
                if (mesh.font != font) continue;
                var text = mesh.text;
                mesh.text = string.Empty;
                mesh.text = text;
            }
        }
    }
}
