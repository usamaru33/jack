using UnityEngine;
using UnityEngine.UI;

namespace BlockClimber.Game.MockBasic
{
    /// <summary>
    /// 画面の UI（Canvas）。シーンに置いた Text とパネルを参照するだけで、ボタンの処理は Inspector の OnClick で BasicGame を呼ぶ。
    /// </summary>
    public sealed class BasicHud : MonoBehaviour
    {
        [SerializeField] Text status;
        [SerializeField] Text eventLog;
        [SerializeField] GameObject startPanel;
        [SerializeField] GameObject clearPanel;
        [SerializeField] GameObject gameOverPanel;
        [SerializeField] Text clearResult;
        [SerializeField] Text gameOverResult;
        [SerializeField] Image normalButton;
        [SerializeField] Image hardButton;
        [SerializeField] Color selectedColor = new Color(0.45f, 0.7f, 1f);
        [SerializeField] Color unselectedColor = Color.white;

        public GameObject StartPanel => startPanel;
        public GameObject ClearPanel => clearPanel;
        public GameObject GameOverPanel => gameOverPanel;

        public void ShowPanels(bool start, bool clear, bool gameOver)
        {
            startPanel.SetActive(start);
            clearPanel.SetActive(clear);
            gameOverPanel.SetActive(gameOver);
        }

        public void SetStatus(string text) => status.text = text;

        public void SetEventLog(string text) => eventLog.text = text;

        public void SetClearResult(string text) => clearResult.text = text;

        public void SetGameOverResult(string text) => gameOverResult.text = text;

        public void SetSelectedStage(int index)
        {
            normalButton.color = index == 0 ? selectedColor : unselectedColor;
            hardButton.color = index == 1 ? selectedColor : unselectedColor;
        }
    }
}
