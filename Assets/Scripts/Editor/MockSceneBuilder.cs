using BlockClimber.Game;
using BlockClimber.Game.Mock;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BlockClimber.EditorTools
{
    /// <summary>
    /// モック版（ブロック崩し）を遊ぶシーンを作り直す。画面の中身は実行時に MockGame が組み立てる。
    /// バッチモード: -executeMethod BlockClimber.EditorTools.MockSceneBuilder.Build
    /// </summary>
    public static class MockSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Mock.unity";
        public const string ConfigPath = "Assets/Config/mock_config.json";

        [MenuItem("BlockClimber/Rebuild Mock Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 9f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.09f, 0.16f);
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 20f;
            cameraObject.transform.position = new Vector3(5f, 0f, -10f);
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = false;

            var gameObject = new GameObject("MockGame");
            var game = gameObject.AddComponent<MockGame>();
            var serialized = new SerializedObject(game);
            serialized.FindProperty("configJson").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigPath);
            serialized.FindProperty("spriteMaterial").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Material>(UnlitSprite.MaterialAssetPath);
            serialized.FindProperty("gameCamera").objectReferenceValue = camera;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"MockSceneBuilder: saved {ScenePath}");
        }
    }
}
