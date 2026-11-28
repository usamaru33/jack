using System;
using BlockClimber.Core.Mock;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BlockClimber.Game.Mock.MockShapes;

namespace BlockClimber.Game.Mock
{
    /// <summary>押している間 0.95 倍に縮める（モックのボタンの :active）。</summary>
    public sealed class MockPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public void OnPointerDown(PointerEventData eventData) => transform.localScale = Vector3.one * 0.95f;
        public void OnPointerUp(PointerEventData eventData) => transform.localScale = Vector3.one;
        public void OnPointerExit(PointerEventData eventData) => transform.localScale = Vector3.one;
    }

    /// <summary>ゲーム画面全体のタップ受け。ボタンはこれより手前にあるので、ボタン上のタップは来ない。</summary>
    public sealed class MockTapArea : MonoBehaviour, IPointerDownHandler
    {
        public event Action Tapped;
        public void OnPointerDown(PointerEventData eventData) => Tapped?.Invoke();
    }

    /// <summary>
    /// モックのHTML UI（HUD・スタート・クリア・ゲームオーバー）を uGUI で組み立てる。
    /// 基準解像度はモックのコンテナ 480×860（CSS px ≒ キャンバス単位）。
    /// </summary>
    public sealed class MockUI : MonoBehaviour
    {
        public const float ReferenceWidth = 480f;
        public const float ReferenceHeight = 860f;

        static readonly Color Sky = Hex("#38bdf8");
        static readonly Color Amber = Hex("#fbbf24");
        static readonly Color Rose = Hex("#fb7185");
        static readonly Color Slate300 = Hex("#cbd5e1");
        static readonly Color Slate400 = Hex("#94a3b8");
        static readonly Color TextMain = Hex("#f8fafc");
        static readonly Color Glass = Rgba(15, 23, 42, 0.82f);

        CanvasScaler _scaler;
        RectTransform _container;

        public MockTapArea TapArea { get; private set; }
        public GameObject StartScreen { get; private set; }
        public GameObject ClearScreen { get; private set; }
        public GameObject GameOverScreen { get; private set; }
        public RectTransform StartButton { get; private set; }

        Text _altitude;
        Text _layer;
        Image _badge;
        Text _badgeText;
        RectTransform _barFill;
        CanvasGroup _hint;
        Text _soundIcon;
        Button[] _stageButtons;
        Text[] _stageLabels;
        Text _clearTime;
        Text _clearJumps;
        Text _overAltitude;
        Text _overBroken;

        public event Action StartPressed;
        public event Action RetryPressed;
        public event Action NextPressed;
        public event Action SoundPressed;
        public event Action<int> StagePressed;

        public void Build(MockConfig config)
        {
            var canvasObject = new GameObject("Canvas");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _scaler = canvasObject.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            canvasObject.AddComponent<GraphicRaycaster>();

            _container = NewRect("Container", canvasObject.transform);
            Stretch(_container);

            var tap = NewImage("TapArea", _container, Color.clear);
            Stretch(tap.rectTransform);
            TapArea = tap.gameObject.AddComponent<MockTapArea>();

            BuildHud();
            StartScreen = BuildStartScreen(config);
            ClearScreen = BuildClearScreen();
            GameOverScreen = BuildGameOverScreen();
        }

        /// <summary>ゲーム画面の位置（画面に対する割合）に UI を合わせる。</summary>
        public void Layout(UnityEngine.Rect viewport, bool matchHeight)
        {
            _scaler.matchWidthOrHeight = matchHeight ? 1f : 0f;
            _container.anchorMin = viewport.min;
            _container.anchorMax = viewport.max;
            _container.offsetMin = _container.offsetMax = Vector2.zero;
        }

        // ---- 部品 ----

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static Image NewImage(string name, Transform parent, Color color, int radius = 0)
        {
            var image = NewRect(name, parent).gameObject.AddComponent<Image>();
            image.color = color;
            if (radius > 0)
            {
                image.sprite = UiRoundedRect(radius);
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 2f;
            }
            return image;
        }

        static Text NewText(Transform parent, string content, int size, Color color, FontStyle style = FontStyle.Bold,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            var text = NewRect("Text", parent).gameObject.AddComponent<Text>();
            text.font = MockShapes.Font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.fontStyle = style;
            text.alignment = alignment;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static LayoutElement Size(Component component, float height = -1f, float width = -1f)
        {
            var element = component.gameObject.GetComponent<LayoutElement>();
            if (element == null) element = component.gameObject.AddComponent<LayoutElement>();
            if (height >= 0f) element.preferredHeight = height;
            if (width >= 0f) element.preferredWidth = width;
            return element;
        }

        static T Layout<T>(Component component, float spacing, RectOffset padding, TextAnchor align) where T : HorizontalOrVerticalLayoutGroup
        {
            var group = component.gameObject.AddComponent<T>();
            group.spacing = spacing;
            group.padding = padding;
            group.childAlignment = align;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = typeof(T) == typeof(VerticalLayoutGroup);
            group.childForceExpandHeight = false;
            return group;
        }

        Button NewButton(Transform parent, string label, bool primary, Action onClick, int fontSize = 16)
        {
            var image = NewImage("Button", parent, primary ? Hex("#0ea5e9") : Rgba(30, 41, 59, 0.9f), 12);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => onClick());
            image.gameObject.AddComponent<MockPressScale>();
            if (!primary)
            {
                var outline = image.gameObject.AddComponent<Outline>();
                outline.effectColor = Rgba(148, 163, 184, 0.25f);
            }
            var text = NewText(image.transform, label, fontSize, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        static void Divider(Transform parent)
        {
            var line = NewImage("Divider", parent, new Color(1f, 1f, 1f, 0.12f));
            Size(line, 1f);
        }

        GameObject NewOverlay(string name, Color background)
        {
            var overlay = NewImage(name, _container, background);
            Stretch(overlay.rectTransform);
            overlay.raycastTarget = true;
            return overlay.gameObject;
        }

        /// <summary>オーバーレイ中央の縦並び。</summary>
        static RectTransform Column(GameObject overlay, float width, float spacing)
        {
            var column = NewRect("Column", overlay.transform);
            Place(column, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 0f));
            Layout<VerticalLayoutGroup>(column, spacing, new RectOffset(), TextAnchor.MiddleCenter);
            var fitter = column.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return column;
        }

        // ---- HUD ----

        void BuildHud()
        {
            var panel = NewImage("Hud", _container, Glass, 14);
            Place(panel.rectTransform, new Vector2(0f, 1f), new Vector2(12f, -12f), new Vector2(150f, 0f));
            var outline = panel.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 1f, 1f, 0.12f);
            Layout<VerticalLayoutGroup>(panel, 6f, new RectOffset(12, 12, 10, 10), TextAnchor.UpperLeft);
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            panel.raycastTarget = false;

            NewText(panel.transform, "ALTITUDE / 高度", 10, Sky, alignment: TextAnchor.MiddleLeft);
            _altitude = NewText(panel.transform, "0m / 100m", 18, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
            Divider(panel.transform);
            NewText(panel.transform, "LAYER", 10, Amber, alignment: TextAnchor.MiddleLeft);
            _layer = NewText(panel.transform, "1 / 10", 16, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
            Divider(panel.transform);

            var row = NewRect("SecondJump", panel.transform);
            Layout<HorizontalLayoutGroup>(row, 8f, new RectOffset(), TextAnchor.MiddleLeft);
            NewText(row, "2ND JUMP", 10, Slate300, alignment: TextAnchor.MiddleLeft);
            _badge = NewImage("Badge", row, Rgba(56, 189, 248, 0.2f), 9);
            Size(_badge, 18f, 56f);
            _badgeText = NewText(_badge.transform, "READY", 10, Sky);
            Stretch(_badgeText.rectTransform);

            // 右上：サウンド切替・リトライ
            var sound = NewButton(_container, "♪", false, () => SoundPressed?.Invoke(), 18);
            Place((RectTransform)sound.transform, new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(40f, 40f));
            _soundIcon = sound.GetComponentInChildren<Text>();
            var retry = NewButton(_container, "↻ リトライ", false, () => RetryPressed?.Invoke(), 13);
            Place((RectTransform)retry.transform, new Vector2(1f, 1f), new Vector2(-60f, -12f), new Vector2(92f, 40f));

            // 右端の高度バー
            var bar = NewImage("ProgressBar", _container, new Color(1f, 1f, 1f, 0.08f), 3);
            bar.rectTransform.anchorMin = new Vector2(1f, 0f);
            bar.rectTransform.anchorMax = new Vector2(1f, 1f);
            bar.rectTransform.pivot = new Vector2(1f, 0.5f);
            bar.rectTransform.offsetMin = new Vector2(-12f, 96f);
            bar.rectTransform.offsetMax = new Vector2(-6f, -96f);
            bar.raycastTarget = false;
            var fill = NewImage("Fill", bar.transform, Color.white, 3);
            fill.sprite = MockShapesUi.ProgressGradient;
            fill.type = Image.Type.Simple;
            fill.raycastTarget = false;
            _barFill = fill.rectTransform;
            _barFill.anchorMin = Vector2.zero;
            _barFill.anchorMax = new Vector2(1f, 0f);
            _barFill.offsetMin = _barFill.offsetMax = Vector2.zero;

            // 下部のヒント
            var hint = NewText(_container, "<color=#38bdf8>●</color> タップでジャンプ / 空中タップで2段ジャンプ", 13, Slate300);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(420f, 24f));
            _hint = hint.gameObject.AddComponent<CanvasGroup>();
            _hint.blocksRaycasts = false;
        }

        public void UpdateHud(MockSnapshot snapshot, bool hintHidden)
        {
            _altitude.text = $"{snapshot.Altitude}m / {snapshot.GoalMeters}m";
            _layer.text = $"{snapshot.CurrentLayer} / {snapshot.LayerCount}";
            var ready = snapshot.Ball.CanDoubleJump;
            _badge.color = ready ? Rgba(56, 189, 248, 0.2f) : Hex("#1e293b");
            _badgeText.text = ready ? "READY" : "USED";
            _badgeText.color = ready ? Sky : Hex("#64748b");
            _barFill.anchorMax = new Vector2(1f, snapshot.Progress);
            _hint.alpha = hintHidden ? 0f : 1f;
        }

        public void SetSound(bool on) => _soundIcon.text = on ? "♪" : "×";

        // ---- スタート ----

        GameObject BuildStartScreen(MockConfig config)
        {
            var overlay = NewOverlay("StartScreen", Rgba(9, 13, 22, 0.78f));
            var column = Column(overlay, 400f, 14f);

            NewText(column, "VERTICAL BLOCK BREAKER", 11, Sky);
            var title = NewText(column, "BLOCK\n<color=#38bdf8>CLIM</color><color=#fbbf24>BER</color>", 52, Color.white);
            title.lineSpacing = 1.05f;
            NewText(column, "バーは存在しない。\n足場の上を左右に転がるボールを<color=#7dd3fc>2段ジャンプ</color>で操り、頭上のブロックを砕いて頂上を目指せ！",
                13, Slate300, FontStyle.Normal);

            var rules = NewImage("Rules", column, Glass, 14);
            rules.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.12f);
            Layout<VerticalLayoutGroup>(rules, 10f, new RectOffset(14, 14, 12, 12), TextAnchor.UpperLeft);
            RuleRow(rules.transform, "1段目", Sky, "地上タップ：破壊ジャンプ（下から一撃粉砕）", "破壊オーラを纏い、頭上のブロックを突き上げて砕きます。");
            RuleRow(rules.transform, "2段目", Slate400, "空中タップ：軌道修正ジャンプ（破壊効果なし）", "空中で1回だけ再ジャンプ可能。ブロックは壊せず跳ね返ります。");
            RuleRow(rules.transform, "注意", Rose, "足場の踏みすぎ＆最下層からの落下に注意", "着地するたび足場も削れます。最下層の奈落へ落ちるとゲームオーバー！");

            var select = NewRect("StageSelect", column);
            Layout<HorizontalLayoutGroup>(select, 10f, new RectOffset(), TextAnchor.MiddleCenter).childForceExpandWidth = true;
            Size(select, 44f);
            _stageButtons = new Button[config.Stages.Count];
            _stageLabels = new Text[config.Stages.Count];
            for (var i = 0; i < config.Stages.Count; i++)
            {
                var index = i;
                var stage = config.Stages[i];
                var button = NewButton(select, $"{stage.Name} ({stage.Layers}層)", false, () => StagePressed?.Invoke(index), 13);
                Size(button, 44f, 160f);
                _stageButtons[i] = button;
                _stageLabels[i] = button.GetComponentInChildren<Text>();
            }

            var start = NewButton(column, "タップして登頂開始", true, () => StartPressed?.Invoke(), 18);
            Size(start, 54f);
            StartButton = (RectTransform)start.transform;
            return overlay;
        }

        static void RuleRow(Transform parent, string tag, Color color, string title, string description)
        {
            var row = NewRect("Rule", parent);
            Layout<HorizontalLayoutGroup>(row, 10f, new RectOffset(), TextAnchor.UpperLeft);
            var label = NewImage("Tag", row, new Color(color.r, color.g, color.b, 0.18f), 6);
            Size(label, 36f, 44f);
            var labelText = NewText(label.transform, tag, 10, color);
            Stretch(labelText.rectTransform);

            var texts = NewRect("Texts", row);
            Layout<VerticalLayoutGroup>(texts, 2f, new RectOffset(), TextAnchor.UpperLeft);
            Size(texts, -1f, 300f).flexibleWidth = 1f;
            NewText(texts, title, 12, color, FontStyle.Bold, TextAnchor.UpperLeft);
            NewText(texts, description, 11, Slate400, FontStyle.Normal, TextAnchor.UpperLeft);
        }

        public void SetSelectedStage(int index)
        {
            for (var i = 0; i < _stageButtons.Length; i++)
            {
                var selected = i == index;
                var image = _stageButtons[i].GetComponent<Image>();
                image.color = selected ? Rgba(56, 189, 248, 0.18f) : Hex("#0f172a");
                var outline = _stageButtons[i].GetComponent<Outline>();
                outline.effectColor = selected ? Sky : Rgba(148, 163, 184, 0.3f);
                outline.effectDistance = selected ? new Vector2(2f, -2f) : new Vector2(1f, -1f);
                _stageLabels[i].color = selected ? Color.white : Slate300;
            }
        }

        // ---- クリア・ゲームオーバー ----

        GameObject BuildResultScreen(string name, string icon, Color iconColor, string tag, string title, string message,
            string stat1, string stat2, out Text value1, out Text value2, out RectTransform column)
        {
            var overlay = NewOverlay(name, Rgba(9, 13, 22, 0.82f));
            column = Column(overlay, 360f, 12f);

            // 横幅いっぱいに伸びないよう、高さ64の枠の中央に64×64で置く
            var holder = NewRect("IconHolder", column);
            Size(holder, 64f);
            var iconBox = NewImage("Icon", holder, new Color(iconColor.r, iconColor.g, iconColor.b, 0.2f), 16);
            Place(iconBox.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            var iconText = NewText(iconBox.transform, icon, 30, iconColor);
            Stretch(iconText.rectTransform);

            NewText(column, tag, 12, iconColor);
            NewText(column, title, 34, Color.white);
            NewText(column, message, 13, Slate300, FontStyle.Normal);

            var stats = NewRect("Stats", column);
            Layout<HorizontalLayoutGroup>(stats, 10f, new RectOffset(), TextAnchor.MiddleCenter).childForceExpandWidth = true;
            Size(stats, 70f);
            value1 = StatCard(stats, stat1);
            value2 = StatCard(stats, stat2);
            return overlay.gameObject;
        }

        static Text StatCard(Transform parent, string label)
        {
            var card = NewImage("Stat", parent, Glass, 12);
            card.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.12f);
            Layout<VerticalLayoutGroup>(card, 4f, new RectOffset(8, 8, 10, 10), TextAnchor.MiddleCenter);
            Size(card, 70f, 160f);
            NewText(card.transform, label, 10, Slate400);
            return NewText(card.transform, "-", 20, Color.white);
        }

        GameObject BuildClearScreen()
        {
            var overlay = BuildResultScreen("ClearScreen", "♛", Amber, "SUMMIT REACHED!", "頂上制覇！", "見事すべてのブロック層を突破しました！",
                "CLEAR TIME", "TOTAL JUMPS", out _clearTime, out _clearJumps, out var column);
            var next = NewButton(column, "次のステージへ挑戦", true, () => NextPressed?.Invoke(), 16);
            Size(next, 50f);
            var again = NewButton(column, "同じステージをもう一度", false, () => RetryPressed?.Invoke(), 14);
            Size(again, 44f);
            overlay.SetActive(false);
            return overlay;
        }

        GameObject BuildGameOverScreen()
        {
            var overlay = BuildResultScreen("GameOverScreen", "✸", Rose, "FELL INTO THE ABYSS", "GAME OVER", "足場を失い、奈落の底へ落ちてしまった…",
                "MAX ALTITUDE / 到達高度", "BLOCKS BROKEN / 破壊数", out _overAltitude, out _overBroken, out var column);
            var retry = NewButton(column, "RETRY / もう一度挑戦", true, () => RetryPressed?.Invoke(), 16);
            Size(retry, 50f);
            overlay.SetActive(false);
            return overlay;
        }

        public void ShowClear(MockSnapshot snapshot)
        {
            _clearTime.text = MockHud.FormatTime(snapshot.ElapsedSeconds);
            _clearJumps.text = $"{snapshot.Jumps}回";
            ClearScreen.SetActive(true);
        }

        public void ShowGameOver(MockSnapshot snapshot, MockStageConfig stage)
        {
            var progress = MockHud.Progress(snapshot.MaxHeight, snapshot.GoalY);
            _overAltitude.text = $"{MockHud.Altitude(progress, snapshot.GoalMeters)}m ({MockHud.Layer(snapshot.MaxHeight, stage)}層)";
            _overBroken.text = $"{snapshot.BlocksBroken}個";
            GameOverScreen.SetActive(true);
        }
    }

    /// <summary>UI用の追加スプライト。</summary>
    static class MockShapesUi
    {
        static Sprite _progress;

        /// <summary>高度バーの中身：下から 水色 → シアン → 琥珀色。</summary>
        public static Sprite ProgressGradient
        {
            get
            {
                if (_progress == null)
                {
                    _progress = VerticalGradient("progress", (0f, Hex("#fbbf24")), (0.5f, Hex("#22d3ee")), (1f, Hex("#38bdf8")));
                }
                return _progress;
            }
        }
    }
}
