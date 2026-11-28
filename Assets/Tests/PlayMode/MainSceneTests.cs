using System.Collections;
using BlockClimber.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace BlockClimber.Tests.PlayMode
{
    public class MainSceneTests
    {
        const string MainScenePath = "Assets/Scenes/Main.unity";

        static IEnumerator LoadMainScene()
        {
#if UNITY_EDITOR
            // Build Settings に登録しなくても読めるようにエディタのAPIで読む
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MainScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator MKP03_MainSceneIsOrthographicAndSpritesAreUnlit()
        {
            yield return LoadMainScene();

            var camera = Camera.main;
            Assert.IsNotNull(camera, "メインシーンに MainCamera タグのカメラがない");
            Assert.IsTrue(camera.orthographic, "メインカメラが Orthographic ではない");

            var sprites = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.IsNotEmpty(sprites, "メインシーンにスプライトがない");
            foreach (var sprite in sprites)
            {
                Assert.IsNotNull(sprite.sharedMaterial, $"{sprite.name} にマテリアルがない");
                Assert.AreEqual(UnlitSprite.ShaderName, sprite.sharedMaterial.shader.name,
                    $"{sprite.name} のマテリアルが照明を使わないものではない");
            }
        }
    }
}
