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
    /// Mock.unity＝HTMLモックの再現、MockSketch.unity＝手描きの最低限の見た目（ルールは同じ）。
    /// バッチモード: -executeMethod BlockClimber.EditorTools.MockSceneBuilder.Build
    /// </summary>
    public static class MockSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Mock.unity";
        public const string SketchScenePath = "Assets/Scenes/MockSketch.unity";
        public const string ConfigPath = "Assets/Config/mock_config.json";

        [MenuItem("BlockClimber/Rebuild Mock Scenes")]
        public static void Build()
        {
            BuildScene(ScenePath, MockStyle.Polished);
            BuildScene(SketchScenePath, MockStyle.Sketch);
        }

        static void BuildScene(string path, MockStyle style)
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
            serialized.FindProperty("style").enumValueIndex = (int)style;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"MockSceneBuilder: saved {path}");
        }
    }
}
