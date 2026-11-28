using System;
using BlockClimber.Core.Mock;
using UnityEngine;
using UnityEngine.UI;
using static BlockClimber.Game.Mock.SketchShapes;
using static BlockClimber.Game.Mock.UiKit;

namespace BlockClimber.Game.Mock
{
    /// <summary>
    /// 手描き版の UI。紙のカードに手書き文字と手描きの枠だけ。HUD は文字のみ。
    /// </summary>
    public sealed class SketchUI : MonoBehaviour, IMockUI
    {
        static readonly Color PaperCard = new Color(0.985f, 0.972f, 0.93f, 0.97f);
        static readonly Color Faint = new Color(0.17f, 0.17f, 0.19f, 0.6f);

        CanvasScaler _scaler;
        RectTransform _container;
        RectTransform _startButton;

        Text _hud;
        RectTransform _marker;
        CanvasGroup _hint;
        Text _soundLabel;
        Image[] _stageMarks;
        Text _clearStats;
        Text _overStats;

        public MockTapArea TapArea { get; private set; }
        public GameObject StartScreen { get; private set; }
        public GameObject ClearScreen { get; private set; }
        public GameObject GameOverScreen { get; private set; }

        public event Action StartPressed;
        public event Action RetryPressed;
        public event Action NextPressed;
        public event Action SoundPressed;
        public event Action<int> StagePressed;

        public void Build(MockConfig config)
        {
            _container = NewCanvas(transform, out _scaler);

            var tap = NewRect("TapArea", _container).gameObject.AddComponent<Image>();
            tap.color = Color.clear;
            Stretch(tap.rectTransform);
            TapArea = tap.gameObject.AddComponent<MockTapArea>();

            BuildHud();
            StartScreen = BuildStart(config);
            ClearScreen = BuildClear();
            GameOverScreen = BuildGameOver();
        }

        public void Layout(UnityEngine.Rect viewport, bool matchHeight) => FitContainer(_container, _scaler, viewport, matchHeight);

        /// <summary>はじめるボタンを少しゆらゆらさせる。</summary>
        public void AnimateStart(float time) => _startButton.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 2.4f) * 2f);

        // ---- 部品 ----

        static Text Write(Transform parent, string content, int size, Color color, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var text = NewRect("Text", parent).gameObject.AddComponent<Text>();
            text.font = SketchShapes.Font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static Image Box(string name, Transform parent, Sprite sprite)
        {
            var image = NewRect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 3f;
            return image;
        }

        static Button SketchButton(Transform parent, string label, bool primary, Action onClick, int fontSize = 18)
        {
            var image = Box("Button", parent, primary ? UiBox("primary", Highlighter, Pencil, 2f) : UiBox("button", PaperCard, Pencil));
            var button = image.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => onClick());
            image.gameObject.AddComponent<MockPressScale>();
            var text = Write(image.transform, label, fontSize, Pencil);
            Stretch(text.rectTransform);
            return button;
        }

        GameObject Overlay(string name, out RectTransform column, float width = 380f)
        {
            var overlay = NewRect(name, _container).gameObject.AddComponent<Image>();
            overlay.color = new Color(0.965f, 0.945f, 0.898f, 0.55f);
            Stretch(overlay.rectTransform);

            var card = Box("Card", overlay.transform, UiBox("card", PaperCard, Pencil, 1.8f));
            Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 0f));
            card.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -0.8f);
            Group<VerticalLayoutGroup>(card, 12f, new RectOffset(24, 24, 22, 22), TextAnchor.MiddleCenter);
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            column = card.rectTransform;
            return overlay.gameObject;
        }

        // ---- HUD ----

        void BuildHud()
        {
            _hud = Write(_container, "", 15, Pencil, TextAnchor.UpperLeft);
            Place(_hud.rectTransform, new Vector2(0f, 1f), new Vector2(14f, -12f), new Vector2(240f, 80f));
            _hud.lineSpacing = 1.1f;

            var sound = SketchButton(_container, "♪ オン", false, () => SoundPressed?.Invoke(), 14);
            Place((RectTransform)sound.transform, new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(72f, 36f));
            _soundLabel = sound.GetComponentInChildren<Text>();
            var retry = SketchButton(_container, "やりなおす", false, () => RetryPressed?.Invoke(), 14);
            Place((RectTransform)retry.transform, new Vector2(1f, 1f), new Vector2(-92f, -12f), new Vector2(92f, 36f));

            // 右はしの高さメモリ：鉛筆の線と、いまの位置の●
            var bar = NewRect("Progress", _container);
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(1f, 0.5f);
            bar.offsetMin = new Vector2(-12f, 110f);
            bar.offsetMax = new Vector2(-10f, -96f);
            bar.gameObject.AddComponent<Image>().color = Faint;
            bar.GetComponent<Image>().raycastTarget = false;
            var top = Write(bar, "ゴール", 10, Faint);
            Place(top.rectTransform, new Vector2(0.5f, 1f), new Vector2(-6f, 16f), new Vector2(50f, 14f));
            _marker = Write(bar, "●", 14, RedPencil).rectTransform;
            _marker.anchorMin = _marker.anchorMax = new Vector2(0.5f, 0f);
            _marker.sizeDelta = new Vector2(20f, 20f);

            var hint = Write(_container, "タップでジャンプ ／ 空中でもう1回", 14, Faint);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(420f, 24f));
            _hint = hint.gameObject.AddComponent<CanvasGroup>();
            _hint.blocksRaycasts = false;
        }

        public void UpdateHud(MockSnapshot snapshot, bool hintHidden)
        {
            var second = snapshot.Ball.CanDoubleJump ? "○" : "<color=#d1383a>×</color>";
            _hud.text = $"たかさ {snapshot.Altitude}m / {snapshot.GoalMeters}m\nだん {snapshot.CurrentLayer} / {snapshot.LayerCount}\n2だんジャンプ {second}";
            _marker.anchoredPosition = new Vector2(0f, 0f);
            _marker.anchorMin = _marker.anchorMax = new Vector2(0.5f, snapshot.Progress);
            _hint.alpha = hintHidden ? 0f : 1f;
        }

        public void SetSound(bool on) => _soundLabel.text = on ? "♪ オン" : "♪ オフ";

        // ---- スタート ----

        GameObject BuildStart(MockConfig config)
        {
            var overlay = Overlay("StartScreen", out var column);

            Write(column, "BLOCK CLIMBER", 34, Pencil);
            Write(column, "（てがき版）", 13, Faint);
            Write(column,
                "・地面でタップ → 1だんめ。下からブロックをこわせる\n" +
                "・空中でタップ → 2だんめ。こわせない（1回だけ）\n" +
                "・ふむたびに足場がけずれる。下に落ちたらアウト",
                14, Pencil, TextAnchor.UpperLeft);

            var row = NewRect("Stages", column);
            Group<HorizontalLayoutGroup>(row, 16f, new RectOffset(), TextAnchor.MiddleCenter).childForceExpandWidth = true;
            Size(row, 46f);
            _stageMarks = new Image[config.Stages.Count];
            for (var i = 0; i < config.Stages.Count; i++)
            {
                var index = i;
                var stage = config.Stages[i];
                var option = NewRect("Stage", row);
                Size(option, 46f, 140f);
                var button = option.gameObject.AddComponent<Image>();
                button.color = Color.clear;
                option.gameObject.AddComponent<Button>().onClick.AddListener(() => StagePressed?.Invoke(index));
                var label = Write(option, $"{stage.Name}（{stage.Layers}だん）", 16, Pencil);
                Stretch(label.rectTransform);
                var mark = NewRect("Circle", option).gameObject.AddComponent<Image>();
                mark.sprite = UiCircle;
                mark.raycastTarget = false;
                Stretch(mark.rectTransform);
                mark.rectTransform.offsetMin = new Vector2(-6f, -4f);
                mark.rectTransform.offsetMax = new Vector2(6f, 4f);
                _stageMarks[i] = mark;
            }

            var start = SketchButton(column, "はじめる ▶", true, () => StartPressed?.Invoke(), 22);
            Size(start, 54f);
            _startButton = (RectTransform)start.transform;
            return overlay;
        }

        public void SetSelectedStage(int index)
        {
            for (var i = 0; i < _stageMarks.Length; i++) _stageMarks[i].enabled = i == index;
        }

        // ---- クリア・ゲームオーバー ----

        GameObject BuildClear()
        {
            var overlay = Overlay("ClearScreen", out var column, 320f);
            Write(column, "クリア！", 40, RedPencil);
            _clearStats = Write(column, "", 17, Pencil);
            var next = SketchButton(column, "つぎのステージ ▶", true, () => NextPressed?.Invoke());
            Size(next, 50f);
            var again = SketchButton(column, "もう一回", false, () => RetryPressed?.Invoke(), 16);
            Size(again, 44f);
            overlay.SetActive(false);
            return overlay;
        }

        GameObject BuildGameOver()
        {
            var overlay = Overlay("GameOverScreen", out var column, 320f);
            Write(column, "ゲームオーバー", 34, Pencil);
            Write(column, "奈落に落ちちゃった…", 14, Faint);
            _overStats = Write(column, "", 17, Pencil);
            var retry = SketchButton(column, "もう一回", true, () => RetryPressed?.Invoke());
            Size(retry, 50f);
            overlay.SetActive(false);
            return overlay;
        }

        public void ShowClear(MockSnapshot snapshot)
        {
            _clearStats.text = $"タイム  {MockHud.FormatTime(snapshot.ElapsedSeconds)}\nジャンプ  {snapshot.Jumps}回";
            ClearScreen.SetActive(true);
        }

        public void ShowGameOver(MockSnapshot snapshot, MockStageConfig stage)
        {
            var progress = MockHud.Progress(snapshot.MaxHeight, snapshot.GoalY);
            _overStats.text = $"とどいた高さ  {MockHud.Altitude(progress, snapshot.GoalMeters)}m（{MockHud.Layer(snapshot.MaxHeight, stage)}だん）\n" +
                              $"こわした数  {snapshot.BlocksBroken}こ";
            GameOverScreen.SetActive(true);
        }
    }
}
