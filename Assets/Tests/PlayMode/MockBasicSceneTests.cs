using System.Collections;
using System.Linq;
using BlockClimber.Core.Mock;
using BlockClimber.Game;
using BlockClimber.Game.MockBasic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace BlockClimber.Tests.PlayMode
{
    /// <summary>ロジック確認用シーン（MockBasic）：シーン上の GameObject と Core がつながって動く。</summary>
    public class MockBasicSceneTests
    {
        const string ScenePath = "Assets/Scenes/MockBasic.unity";

        static IEnumerator LoadScene()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MockBasic", LoadSceneMode.Single);
#endif
            yield return null;
        }

        /// <summary>条件を満たすまで（最長 seconds 秒の実時間）フレームを進める。</summary>
        static IEnumerator Until(System.Func<bool> condition, float seconds = 5f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator MKB01_SceneHasObjectsAndStartsOnStartPanel()
        {
            yield return LoadScene();

            var game = Object.FindAnyObjectByType<BasicGame>();
            Assert.IsNotNull(game, "GameController（BasicGame）がない");
            Assert.AreEqual(BasicScreen.Start, game.Screen);
            Assert.IsTrue(game.Hud.StartPanel.activeSelf, "スタートパネルが出ていない");
            Assert.IsFalse(game.Hud.ClearPanel.activeSelf);
            Assert.IsFalse(game.Hud.GameOverPanel.activeSelf);
            Assert.IsTrue(Camera.main.orthographic);

            Assert.AreEqual(game.Simulation.Stage.Blocks.Count, game.Blocks.Count, "生成したステージとブロックの数が違う");
            Assert.IsNotNull(GameObject.Find("Ball"));
            Assert.IsNotNull(GameObject.Find("AbyssLine"));
            Assert.IsNotNull(GameObject.Find("GoalLine"));

            var sprites = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.Greater(sprites.Length, 70);
            foreach (var sprite in sprites)
            {
                Assert.AreEqual(UnlitSprite.ShaderName, sprite.sharedMaterial.shader.name, $"{sprite.name} が照明を使わないマテリアルではない");
            }
        }

        [UnityTest]
        public IEnumerator MKB02_StartButtonJumpAndBlocksFollowCore()
        {
            yield return LoadScene();
            var game = Object.FindAnyObjectByType<BasicGame>();

            // スタートボタンは Inspector の OnClick で BasicGame.StartGame を呼ぶ
            var startButton = game.Hud.StartPanel.GetComponentsInChildren<Button>().Single(b => b.name == "StartButton");
            startButton.onClick.Invoke();
            Assert.AreEqual(BasicScreen.Playing, game.Screen);
            Assert.IsFalse(game.Hud.StartPanel.activeSelf);
            yield return Until(() => game.Simulation.StepCount > 10);
            Assert.Greater(game.Simulation.StepCount, 10, "プレイ中は Core が進む");

            game.Jump();
            yield return Until(() => game.Simulation.Snapshot.Jumps > 0);
            yield return null;
            var snapshot = game.Simulation.Snapshot;
            Assert.AreEqual(1, snapshot.Jumps);
            Assert.IsFalse(snapshot.Ball.Grounded);

            var ball = GameObject.Find("Ball").transform;
            Assert.AreEqual(snapshot.Ball.Y / BasicGame.PixelsPerUnit, ball.localPosition.y, 0.05f, "ボールの位置が Core と合っていない");

            // 1段目で真上のブロック（1層）に当たる。壊れたら非表示、壊れなければ残りHPが減る（ステージはランダム）
            bool Hit() => game.Simulation.Snapshot.Blocks.Any(b => b.Data.Layer == 1 && b.Hp < b.Data.MaxHp);
            yield return Until(Hit);
            Assert.IsTrue(Hit(), "1段目で真上のブロックに当たっていない");
            yield return null;
            foreach (var block in game.Simulation.Snapshot.Blocks.Where(b => b.Data.Layer == 1))
            {
                Assert.AreEqual(!block.Broken, game.Blocks[block.Data.Id].gameObject.activeSelf, $"ブロック#{block.Data.Id} の表示が Core と合っていない");
            }
        }

        [UnityTest]
        public IEnumerator MKB03_StageSelectAndRetryRebuild()
        {
            yield return LoadScene();
            var game = Object.FindAnyObjectByType<BasicGame>();

            game.SelectHard();
            Assert.AreEqual("HARD", game.Simulation.Stage.Config.Name);
            Assert.AreEqual(game.Simulation.Stage.Blocks.Count, game.Blocks.Count);
            yield return null;

            game.StartGame();
            var before = game.Simulation;
            game.Retry();
            Assert.AreNotSame(before, game.Simulation);
            game.NextStage();
            Assert.AreEqual(0, game.StageIndex, "HARD の次は NORMAL に戻る");
            Assert.AreEqual(MockGameState.Playing, game.Simulation.State);
        }
    }
}
