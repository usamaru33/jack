using System.Collections;
using System.IO;
using BlockClimber.Core.Mock;
using BlockClimber.Game;
using BlockClimber.Game.Mock;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace BlockClimber.Tests.PlayMode
{
    /// <summary>モック版の表示層：シーンが立ち上がり、開始・ジャンプ・リトライが通しで動く。</summary>
    public class MockGameTests
    {
        const string MockScenePath = "Assets/Scenes/Mock.unity";

        const string SketchScenePath = "Assets/Scenes/MockSketch.unity";

        static IEnumerator LoadMockScene(string path = MockScenePath)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(Path.GetFileNameWithoutExtension(path), LoadSceneMode.Single);
#endif
            yield return null;
        }

        static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator MKP10_MockSceneStartsOnStartScreenWithUnlitSprites()
        {
            yield return LoadMockScene();

            var game = Object.FindAnyObjectByType<MockGame>();
            Assert.IsNotNull(game, "Mock シーンに MockGame がない");
            Assert.IsTrue(game.IsInitialized, "設定（mock_config.json）が割り当てられていない");
            Assert.AreEqual(MockScreen.Start, game.Screen);
            Assert.IsTrue(game.UI.StartScreen.activeSelf);
            Assert.IsTrue(Camera.main.orthographic);

            var sprites = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.Greater(sprites.Length, game.Simulation.Stage.Blocks.Count, "ブロックが描かれていない");
            foreach (var sprite in sprites)
            {
                Assert.AreEqual(UnlitSprite.ShaderName, sprite.sharedMaterial.shader.name, $"{sprite.name} が照明を使わないマテリアルではない");
            }
        }

        [UnityTest]
        public IEnumerator MKP11_StartTapJumpAndRetry()
        {
            yield return LoadMockScene();
            var game = Object.FindAnyObjectByType<MockGame>();

            game.StartGame();
            Assert.AreEqual(MockScreen.Playing, game.Screen);
            Assert.IsFalse(game.UI.StartScreen.activeSelf, "開始したらスタート画面を閉じる");
            yield return Frames(5);
            Assert.Greater(game.Simulation.StepCount, 0, "プレイ中は Core が進む");

            game.OnPointerTap();
            yield return Frames(3);
            var snapshot = game.Simulation.Snapshot;
            Assert.IsFalse(snapshot.Ball.Grounded, "タップでジャンプする");
            Assert.AreEqual(1, snapshot.Jumps);

            var before = game.Simulation;
            game.Retry();
            Assert.AreNotSame(before, game.Simulation, "リトライでステージを作り直す");
            Assert.AreEqual(MockScreen.Playing, game.Screen);
        }

        [UnityTest]
        public IEnumerator MKP12_NextStageCyclesAndStageSelectRebuilds()
        {
            yield return LoadMockScene();
            var game = Object.FindAnyObjectByType<MockGame>();
            game.StartGame();

            game.NextStage();
            Assert.AreEqual(1, game.StageIndex);
            Assert.AreEqual(MockScreen.Playing, game.Screen);
            game.NextStage();
            Assert.AreEqual(0, game.StageIndex, "最後の次は最初に戻る");

            game.SelectStage(1);
            Assert.AreEqual(game.Simulation.Stage.Config.Name, "HARD");
            yield return null;
        }

        [UnityTest]
        public IEnumerator MKP13_SketchSceneUsesSketchStyleAndPlays()
        {
            yield return LoadMockScene(SketchScenePath);
            var game = Object.FindAnyObjectByType<MockGame>();
            Assert.IsNotNull(game, "MockSketch シーンに MockGame がない");
            Assert.AreEqual(MockStyle.Sketch, game.Style);
            Assert.IsInstanceOf<SketchUI>(game.UI);
            Assert.IsNotNull(Object.FindAnyObjectByType<SketchView>(), "手描きの画面が作られていない");
            Assert.IsTrue(game.UI.StartScreen.activeSelf);

            var sprites = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var sprite in sprites)
            {
                Assert.AreEqual(UnlitSprite.ShaderName, sprite.sharedMaterial.shader.name, $"{sprite.name} が照明を使わないマテリアルではない");
            }

            game.StartGame();
            yield return Frames(5);
            game.OnPointerTap();
            yield return Frames(3);
            Assert.AreEqual(1, game.Simulation.Snapshot.Jumps);
            Assert.IsFalse(game.Simulation.Snapshot.Ball.Grounded);
        }
    }
}
