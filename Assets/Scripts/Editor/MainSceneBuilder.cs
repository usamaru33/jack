using BlockClimber.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BlockClimber.EditorTools
{
    /// <summary>
    /// メインシーン（2D）を作り直す。3Dテンプレートの照明・Volume・Skyboxは置かない。
    /// バッチモード: -executeMethod BlockClimber.EditorTools.MainSceneBuilder.Build
    /// </summary>
    public static class MainSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";

        // 画面幅＝10ユニット。表示まわりの仮値で、カメラの引きは C-01 で Core の計算に置き換える
        const float StageWidth = 10f;
        const float ReferenceAspect = 1125f / 2436f; // iPhone X 縦
        static readonly Color SkyColor = new Color(0.62f, 0.82f, 0.95f);

        [MenuItem("BlockClimber/Rebuild Main Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = StageWidth / ReferenceAspect / 2f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SkyColor;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 20f;
            // カメラだけは z=0 の平面を映すため手前に置く。ゲームの物はすべて z=0
            cameraObject.transform.position = new Vector3(StageWidth / 2f, camera.orthographicSize, -10f);
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = false;

            // 表示層ができるまでの仮のスプライト（M4で差し替える）
            var placeholder = new GameObject("Placeholder Ground");
            placeholder.transform.position = new Vector3(StageWidth / 2f, 0.5f, 0f);
            var spriteRenderer = placeholder.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var spriteSize = spriteRenderer.sprite.bounds.size;
            placeholder.transform.localScale = new Vector3(StageWidth / spriteSize.x, 1f / spriteSize.y, 1f);
            spriteRenderer.color = new Color(0.36f, 0.62f, 0.27f);
            spriteRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(UnlitSprite.MaterialAssetPath);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"MainSceneBuilder: saved {ScenePath}");
        }
    }
}
