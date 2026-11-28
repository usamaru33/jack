using System.Collections.Generic;
using BlockClimber.Core.Mock;
using UnityEngine;
using static BlockClimber.Game.Mock.MockShapes;

namespace BlockClimber.Game.Mock
{
    /// <summary>
    /// モックのゲーム画面（Canvas 2D の描画部分）。Core のスナップショットとイベントを受けて描くだけ。
    /// 座標はモックの px（y 上向き）を 42px＝1ユニットに直して置く。
    /// </summary>
    public sealed class MockView : MonoBehaviour, IMockView
    {
        // 並び順（Order in Layer）
        const int OrderBackground = -100;
        const int OrderGuide = -50;
        const int OrderZone = -40;
        const int OrderBlock = 0;
        const int OrderRing = 20;
        const int OrderTrail = 21;
        const int OrderBall = 30;
        const int OrderParticle = 40;
        const int OrderPopup = 50;

        const int TrailMax = 14;

        sealed class BlockView
        {
            public MockBlockData Data;
            public GameObject Root;
            public SpriteRenderer Body;
            public SpriteRenderer Armor;
            public SpriteRenderer Weak;
            public SpriteRenderer[] Cracks;
            public TextMesh Hp;
            public float Flash;
            public float OffsetY;
        }

        sealed class Particle
        {
            public SpriteRenderer Renderer;
            public float X, Y, VX, VY, Size, Life, Decay;
        }

        sealed class AirRing
        {
            public SpriteRenderer Renderer;
            public float X, Y, R, MaxR, Alpha;
        }

        sealed class Popup
        {
            public TextMesh Text;
            public TextMesh Shadow;
            public float X, Y, Life;
        }

        Material _material;
        MockConfig _config;
        Camera _camera;

        Transform _stageRoot;
        readonly List<BlockView> _blocks = new List<BlockView>();
        SpriteRenderer _background;

        Transform _ball;
        SpriteRenderer _aura;
        SpriteRenderer _auraRing;
        SpriteRenderer _body;
        Transform _cross;
        SpriteRenderer[] _crossLines;
        SpriteRenderer _outline;
        Sprite _bodyFirst, _bodySecond, _bodyIdle;

        readonly SpriteRenderer[] _trailRenderers = new SpriteRenderer[TrailMax];
        readonly List<(float x, float y, float alpha, int stage)> _trail = new List<(float, float, float, int)>();
        readonly List<Particle> _particles = new List<Particle>();
        readonly List<AirRing> _rings = new List<AirRing>();
        readonly List<Popup> _popups = new List<Popup>();
        readonly Stack<SpriteRenderer> _freeParticles = new Stack<SpriteRenderer>();
        readonly Stack<Popup> _freePopups = new Stack<Popup>();

        float _squashX = 1f, _squashY = 1f;
        float _rollAngle;
        float _shakeTime, _shakeIntensity;
        float _viewTop;
        float _goalY;

        public float ViewHeightPx { get; private set; } = 750f;

        public void Initialize(MockConfig config, Material material, Camera targetCamera)
        {
            _config = config;
            _material = material;
            _camera = targetCamera;
            gameObject.AddComponent<TextMeshRefresher>();

            _background = NewSprite("Background", transform, VerticalGradient("bgLow", (0f, Hex("#0f172a")), (1f, Hex("#1e293b"))), OrderBackground);
            BuildBall();
            for (var i = 0; i < TrailMax; i++)
            {
                _trailRenderers[i] = NewSprite($"Trail{i}", transform, Circle, OrderTrail);
                _trailRenderers[i].enabled = false;
            }
        }

        // ---- 生成 ----

        SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = _material;
            renderer.sortingOrder = order;
            return renderer;
        }

        SpriteRenderer NewSliced(string name, Transform parent, float radiusPx, float widthPx, float heightPx, int order)
        {
            var renderer = NewSprite(name, parent, RoundedRect(radiusPx), order);
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = new Vector2(Px(widthPx), Px(heightPx));
            return renderer;
        }

        TextMesh NewText(string name, Transform parent, float sizePx, Color color, int order, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMesh>();
            text.font = MockShapes.Font;
            text.fontSize = 64;
            text.fontStyle = style;
            // TextMesh の1行の高さ ≒ fontSize × characterSize × 0.1 ユニット
            text.characterSize = Px(sizePx) / (64 * 0.1f) * 1.25f;
            text.anchor = anchor;
            text.alignment = TextAlignment.Center;
            text.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = MockShapes.Font.material;
            renderer.sortingOrder = order;
            return text;
        }

        void BuildBall()
        {
            _ball = new GameObject("Ball").transform;
            _ball.SetParent(transform, false);
            var radius = _config.Ball.Radius;

            _aura = NewSprite("Aura", _ball, Circle, OrderBall);
            _auraRing = NewSprite("AuraRing", _ball, Ring(0.115f), OrderBall + 1);
            _auraRing.transform.localScale = Vector3.one * Px((radius + 3f) * 2f);
            _auraRing.color = Hex("#7dd3fc");

            _bodyFirst = RadialBall("first", (0f, Color.white), (0.5f, Hex("#38bdf8")), (1f, Hex("#0284c7")));
            _bodySecond = RadialBall("second", (0f, Color.white), (0.6f, Hex("#cbd5e1")), (1f, Hex("#64748b")));
            _bodyIdle = RadialBall("idle", (0f, Color.white), (0.6f, Hex("#f8fafc")), (1f, Hex("#cbd5e1")));
            _body = NewSprite("Body", _ball, _bodyIdle, OrderBall + 2);
            _body.transform.localScale = Vector3.one * Px(radius * 2f);

            _cross = new GameObject("Cross").transform;
            _cross.SetParent(_ball, false);
            _crossLines = new SpriteRenderer[2];
            for (var i = 0; i < 2; i++)
            {
                _crossLines[i] = NewSprite($"Line{i}", _cross, Square, OrderBall + 3);
                _crossLines[i].transform.localScale = new Vector3(Px(radius * 1.3f), Px(1.5f), 1f);
                _crossLines[i].transform.localRotation = Quaternion.Euler(0f, 0f, i * 90f);
            }

            _outline = NewSprite("Outline", _ball, Ring(0.15f), OrderBall + 4);
            _outline.transform.localScale = Vector3.one * Px(radius * 2f + 1.5f);
        }

        /// <summary>ステージを作り直す。演出の状態も空にする。</summary>
        public void BuildStage(MockStageData stage)
        {
            if (_stageRoot != null) Destroy(_stageRoot.gameObject);
            _stageRoot = new GameObject("Stage").transform;
            _stageRoot.SetParent(transform, false);
            _blocks.Clear();
            _goalY = stage.GoalY;

            BuildGuides(stage);
            BuildAbyss();
            BuildGoal(stage.GoalY);
            foreach (var block in stage.Blocks) _blocks.Add(BuildBlock(block));

            foreach (var p in _particles) ReleaseParticle(p.Renderer);
            _particles.Clear();
            foreach (var r in _rings) Destroy(r.Renderer.gameObject);
            _rings.Clear();
            foreach (var p in _popups) ReleasePopup(p);
            _popups.Clear();
            _trail.Clear();
            _squashX = _squashY = 1f;
            _rollAngle = 0f;
            _shakeTime = _shakeIntensity = 0f;
        }

        void BuildGuides(MockStageData stage)
        {
            var lineColor = Rgba(148, 163, 184, 0.06f);
            var labelColor = Rgba(148, 163, 184, 0.22f);
            for (var layer = 0; layer <= stage.Config.Layers; layer++)
            {
                var y = layer * stage.Config.LayerSpacing - 13f;
                var line = NewSprite($"Guide{layer}", _stageRoot, Square, OrderGuide);
                line.color = lineColor;
                line.transform.localPosition = new Vector3(Px(_config.WorldWidth / 2f), Px(y), 0f);
                line.transform.localScale = new Vector3(Px(_config.WorldWidth), Px(1f), 1f);
                var label = NewText($"GuideLabel{layer}", _stageRoot, 10f, labelColor, OrderGuide, TextAnchor.LowerLeft);
                label.text = $"LAYER {layer}";
                label.transform.localPosition = new Vector3(Px(10f), Px(y + 5f), 0f);
            }
        }

        void BuildAbyss()
        {
            var abyss = -_config.AbyssDepth;
            var band = NewSprite("AbyssBand", _stageRoot, VerticalGradient("abyss",
                (0f, Rgba(244, 63, 94, 0f)), (0.4f, Rgba(244, 63, 94, 0.35f)), (1f, Rgba(159, 18, 57, 0.85f))), OrderZone);
            band.transform.localPosition = new Vector3(Px(_config.WorldWidth / 2f), Px(abyss + 24f - 42f), 0f);
            FitScale(band.transform, band.sprite, Px(_config.WorldWidth), Px(84f));
            BuildDashes("AbyssLine", abyss, 8f, 6f, 2.5f, Hex("#fb7185"));
            var label = NewText("AbyssLabel", _stageRoot, 11f, Hex("#fda4af"), OrderZone + 1);
            label.text = "▼ DANGER ZONE / 落下でゲームオーバー ▼";
            label.transform.localPosition = new Vector3(Px(_config.WorldWidth / 2f), Px(abyss - 16f), 0f);
        }

        void BuildGoal(float goalY)
        {
            var band = NewSprite("GoalBand", _stageRoot, VerticalGradient("goal",
                (0f, Rgba(251, 191, 36, 0f)), (1f, Rgba(251, 191, 36, 0.28f))), OrderZone);
            band.transform.localPosition = new Vector3(Px(_config.WorldWidth / 2f), Px(goalY + 20f), 0f);
            FitScale(band.transform, band.sprite, Px(_config.WorldWidth), Px(60f));
            BuildDashes("GoalLine", goalY, 10f, 8f, 3f, Hex("#fbbf24"));
            var label = NewText("GoalLabel", _stageRoot, 13f, Hex("#fbbf24"), OrderZone + 1);
            label.text = "▲ SUMMIT / 頂上ゴール ▲";
            label.transform.localPosition = new Vector3(Px(_config.WorldWidth / 2f), Px(goalY + 10f + 8f), 0f);
        }

        void BuildDashes(string name, float y, float dash, float gap, float thickness, Color color)
        {
            for (float x = 0f; x < _config.WorldWidth; x += dash + gap)
            {
                var w = Mathf.Min(dash, _config.WorldWidth - x);
                var segment = NewSprite(name, _stageRoot, Square, OrderZone + 1);
                segment.color = color;
                segment.transform.localPosition = new Vector3(Px(x + w / 2f), Px(y), 0f);
                segment.transform.localScale = new Vector3(Px(w), Px(thickness), 1f);
            }
        }

        BlockView BuildBlock(MockBlockData data)
        {
            var root = new GameObject($"Block{data.Id}");
            root.transform.SetParent(_stageRoot, false);
            var view = new BlockView { Data = data, Root = root };

            view.Body = NewSliced("Body", root.transform, 6f, data.Width, data.Height, OrderBlock);
            view.Body.transform.localPosition = new Vector3(Px(data.Width / 2f), Px(-data.Height / 2f), 0f);

            view.Armor = NewSliced("Armor", root.transform, 2f, data.Width - 2f, 6f, OrderBlock + 1);
            view.Armor.transform.localPosition = new Vector3(Px(data.Width / 2f), Px(-1f - 3f), 0f);

            view.Weak = NewSliced("Weak", root.transform, 1.5f, data.Width - 8f, 3f, OrderBlock + 1);
            view.Weak.transform.localPosition = new Vector3(Px(data.Width / 2f), Px(-data.Height + 4f - 1.5f), 0f);
            view.Weak.enabled = data.Type != MockBlockType.Base;

            var outline = NewSliced("Edge", root.transform, 6f, data.Width, data.Height, OrderBlock - 1);
            outline.transform.localPosition = view.Body.transform.localPosition;
            outline.size = new Vector2(Px(data.Width + 2f), Px(data.Height + 2f));
            outline.color = new Color(1f, 1f, 1f, 0.16f);

            // ヒビ：(0.35, 上から3) → (0.48, 中央) → (0.38, 下から3)、半分以下で (0.72, 上から4) → (0.58, 55%) → (0.68, 下から2)
            var w = data.Width;
            var h = data.Height;
            var points = new[]
            {
                (new Vector2(0.35f * w, -3f), new Vector2(0.48f * w, -h / 2f)),
                (new Vector2(0.48f * w, -h / 2f), new Vector2(0.38f * w, -h + 3f)),
                (new Vector2(0.72f * w, -4f), new Vector2(0.58f * w, -h * 0.55f)),
                (new Vector2(0.58f * w, -h * 0.55f), new Vector2(0.68f * w, -h + 2f)),
            };
            view.Cracks = new SpriteRenderer[points.Length];
            for (var i = 0; i < points.Length; i++)
            {
                var (a, b) = points[i];
                var crack = NewSprite($"Crack{i}", root.transform, Square, OrderBlock + 2);
                crack.color = new Color(1f, 1f, 1f, 0.75f);
                var mid = (a + b) / 2f;
                var delta = b - a;
                crack.transform.localPosition = new Vector3(Px(mid.x), Px(mid.y), 0f);
                crack.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                crack.transform.localScale = new Vector3(Px(delta.magnitude), Px(1.5f), 1f);
                crack.enabled = false;
                view.Cracks[i] = crack;
            }

            view.Hp = NewText("Hp", root.transform, 10f, new Color(1f, 1f, 1f, 0.9f), OrderBlock + 3);
            view.Hp.transform.localPosition = new Vector3(Px(w / 2f), Px(-h / 2f), 0f);
            return view;
        }

        // ---- イベント → 演出 ----

        public void OnEvents(IReadOnlyList<MockEvent> events, MockSnapshot snapshot, MockSound sound, ref bool hintHidden)
        {
            var ball = snapshot.Ball;
            var radius = _config.Ball.Radius;
            foreach (var e in events)
            {
                switch (e.Kind)
                {
                    case MockEventKind.Jumped when e.Stage == 1:
                        SetSquash(0.72f, 1.32f);
                        sound.Jump1();
                        Burst(ball.X, ball.Y - radius, Hex("#38bdf8"), 10, 140f);
                        AddPopup(ball.X, ball.Y + 16f, "1ST JUMP!", Hex("#7dd3fc"), 11f);
                        if (snapshot.Jumps >= 3) hintHidden = true;
                        break;
                    case MockEventKind.Jumped:
                        SetSquash(0.78f, 1.24f);
                        sound.Jump2();
                        AddRing(ball.X, ball.Y - radius);
                        Burst(ball.X, ball.Y - radius, Hex("#e2e8f0"), 8, 110f);
                        AddPopup(ball.X, ball.Y + 16f, "2ND JUMP (NO BREAK)", Hex("#cbd5e1"), 10f);
                        break;
                    case MockEventKind.WallBounced:
                        SetSquash(0.78f, 1.22f);
                        Burst(e.Side < 0 ? 0f : _config.WorldWidth, ball.Y, Hex("#64748b"), 5, 90f);
                        break;
                    case MockEventKind.NoBreak:
                        OnNoBreak(e, ball);
                        sound.Dull();
                        break;
                    case MockEventKind.BlockDamaged:
                    case MockEventKind.BlockBroken:
                        OnBlockHit(e, ball, sound);
                        break;
                    case MockEventKind.Cleared:
                        sound.Clear();
                        Burst(ball.X, ball.Y, Hex("#fbbf24"), 35, 320f);
                        break;
                    case MockEventKind.GameOver:
                        sound.GameOver();
                        Shake(9f, 0.25f);
                        Burst(ball.X, -_config.AbyssDepth, Hex("#f43f5e"), 30, 280f);
                        break;
                }
            }
        }

        void OnNoBreak(MockEvent e, MockBallSnapshot ball)
        {
            SetSquash(1.3f, 0.72f);
            var view = _blocks[e.BlockId];
            view.OffsetY = 3f;
            Burst(ball.X, view.Data.Bottom, Hex("#cbd5e1"), 5, 90f);
            AddPopup(ball.X, view.Data.Bottom - 14f, "NO BREAK!", Hex("#94a3b8"), 10f);
        }

        void OnBlockHit(MockEvent e, MockBallSnapshot ball, MockSound sound)
        {
            var view = _blocks[e.BlockId];
            var data = view.Data;
            var broken = e.Kind == MockEventKind.BlockBroken;
            view.Flash = 1f;
            switch (e.Direction)
            {
                case MockHitDirection.Bottom:
                    SetSquash(1.3f, 0.72f);
                    view.OffsetY = 5f;
                    break;
                case MockHitDirection.Top:
                    SetSquash(1.28f, 0.74f);
                    view.OffsetY = -3f;
                    break;
                default:
                    view.OffsetY = 0f;
                    break;
            }

            if (broken)
            {
                Debris(data);
                Shake(e.Direction == MockHitDirection.Bottom ? 6.5f : 3.5f, 0.16f);
                sound.Break(data.Layer);
                if (e.Direction == MockHitDirection.Bottom) AddPopup(ball.X, data.Top, "BREAK!", Hex("#fbbf24"), 14f);
                return;
            }

            if (e.Direction == MockHitDirection.Bottom)
            {
                sound.Armor();
                Shake(4.5f, 0.12f);
                Burst(ball.X, data.Bottom, Hex("#fbbf24"), 8, 160f);
                AddPopup(ball.X, data.Bottom - 14f, $"CRACK! ({e.RemainingHp})", Hex("#fcd34d"), 12f);
            }
            else if (e.Direction == MockHitDirection.Top)
            {
                sound.Land(data.Layer);
                Burst(ball.X, data.Top, Hex("#94a3b8"), 4, 80f);
                if (e.RemainingHp == 1) AddPopup(ball.X, data.Top + 8f, "危険！あと1回", Hex("#f87171"), 10f);
            }
        }

        void SetSquash(float x, float y)
        {
            _squashX = x;
            _squashY = y;
        }

        void Shake(float intensity, float time)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeTime = Mathf.Max(_shakeTime, time);
        }

        SpriteRenderer TakeParticle()
        {
            if (_freeParticles.Count > 0)
            {
                var r = _freeParticles.Pop();
                r.enabled = true;
                return r;
            }
            var renderer = NewSprite("Particle", transform, RoundedRect(2f), OrderParticle);
            renderer.drawMode = SpriteDrawMode.Sliced;
            return renderer;
        }

        void ReleaseParticle(SpriteRenderer renderer)
        {
            renderer.enabled = false;
            _freeParticles.Push(renderer);
        }

        void AddParticle(float x, float y, float vx, float vy, float size, float decay, Color color)
        {
            var renderer = TakeParticle();
            renderer.color = color;
            renderer.size = new Vector2(Px(size), Px(size));
            _particles.Add(new Particle { Renderer = renderer, X = x, Y = y, VX = vx, VY = vy, Size = size, Life = 1f, Decay = decay });
        }

        /// <summary>粒：角度ランダム、速さ (0.3〜1.0)×speed、上向きに60足す。</summary>
        void Burst(float x, float y, Color color, int count, float speed)
        {
            for (var i = 0; i < count; i++)
            {
                var angle = Random.value * Mathf.PI * 2f;
                var v = (0.3f + 0.7f * Random.value) * speed;
                AddParticle(x, y, Mathf.Cos(angle) * v, Mathf.Sin(angle) * v + 60f,
                    3f + Random.value * 4f, 1.8f + Random.value * 1.2f, color);
            }
        }

        /// <summary>破片：16個、ブロック内から上向きに飛ぶ。</summary>
        void Debris(MockBlockData data)
        {
            var baseColor = data.Type == MockBlockType.Hard ? Hex("#f59e0b") : data.Type == MockBlockType.Base ? Hex("#64748b") : Hex("#38bdf8");
            for (var i = 0; i < 16; i++)
            {
                var angle = Mathf.PI * (0.1f + Random.value * 0.8f); // 上向き（y 上向きなので正の角度）
                var v = 120f + Random.value * 260f;
                AddParticle(data.X + Random.value * data.Width, data.Top - Random.value * data.Height,
                    Mathf.Cos(angle) * v + (Random.value * 2f - 1f) * 70f, Mathf.Sin(angle) * v,
                    4f + Random.value * 5f, 1.5f + Random.value * 0.8f, i % 3 == 0 ? Hex("#e2e8f0") : baseColor);
            }
        }

        void AddRing(float x, float y)
        {
            var renderer = NewSprite("Ring", transform, Ring(0.1f), OrderRing);
            _rings.Add(new AirRing { Renderer = renderer, X = x, Y = y, R = 6f, MaxR = 34f, Alpha = 0.9f });
        }

        void AddPopup(float x, float y, string text, Color color, float size)
        {
            Popup popup;
            if (_freePopups.Count > 0)
            {
                popup = _freePopups.Pop();
                popup.Text.gameObject.SetActive(true);
                popup.Shadow.gameObject.SetActive(true);
            }
            else
            {
                popup = new Popup
                {
                    Text = NewText("Popup", transform, size, color, OrderPopup + 1),
                    Shadow = NewText("PopupShadow", transform, size, color, OrderPopup),
                };
            }
            var characterSize = Px(size) / (64 * 0.1f) * 1.25f;
            popup.Text.characterSize = popup.Shadow.characterSize = characterSize;
            popup.Text.fontStyle = popup.Shadow.fontStyle = FontStyle.Bold;
            popup.Text.text = popup.Shadow.text = text;
            popup.Text.color = color;
            popup.Shadow.color = Hex("#0f172a");
            popup.X = x;
            popup.Y = y;
            popup.Life = 1f;
            _popups.Add(popup);
        }

        void ReleasePopup(Popup popup)
        {
            popup.Text.gameObject.SetActive(false);
            popup.Shadow.gameObject.SetActive(false);
            _freePopups.Push(popup);
        }

        // ---- 毎フレームの描画 ----

        /// <summary>カメラをボールの初期位置に合わせる（ボールが画面の上から68%）。</summary>
        public void ResetCamera(MockSnapshot snapshot)
        {
            _viewTop = snapshot.Ball.Y + ViewHeightPx * 0.68f;
        }

        /// <summary>演出は状態に関わらず更新する（モックの「止まったまま揺れ続ける」は直す）。</summary>
        public void Render(MockSnapshot snapshot, float dt, bool simulating)
        {
            var ball = snapshot.Ball;
            ViewHeightPx = _camera.orthographicSize * 2f * PixelsPerUnit;

            // 変形を戻す・回転
            var k = Mathf.Min(1f, dt * 16f);
            _squashX += (1f - _squashX) * k;
            _squashY += (1f - _squashY) * k;
            if (simulating) _rollAngle += ball.VX * dt / _config.Ball.Radius;

            UpdateCamera(ball, dt);
            UpdateBlocks(snapshot, dt);
            UpdateBall(ball, simulating);
            UpdateEffects(dt);
        }

        void UpdateCamera(MockBallSnapshot ball, float dt)
        {
            var vh = ViewHeightPx;
            var lookAhead = ball.VY > 0f ? vh * 0.56f : vh * 0.48f;
            var target = ball.Y + lookAhead;
            // 奈落より下を映しすぎない：画面の下端は (奈落 + 45) より下にしない
            target = Mathf.Max(target, -(_config.AbyssDepth + 45f) + vh);
            _viewTop += (target - _viewTop) * Mathf.Min(1f, dt * 7.5f);

            _shakeTime = Mathf.Max(0f, _shakeTime - dt);
            var shakeX = 0f;
            var shakeY = 0f;
            if (_shakeTime > 0f)
            {
                shakeX = (Random.value * 2f - 1f) * _shakeIntensity;
                shakeY = (Random.value * 2f - 1f) * _shakeIntensity;
            }
            else
            {
                _shakeIntensity = 0f;
            }

            var cameraTransform = _camera.transform;
            cameraTransform.position = new Vector3(Px(_config.WorldWidth / 2f + shakeX), Px(_viewTop - vh / 2f + shakeY), -10f);

            // 背景：進捗が半分を超えたら夜空の色
            var progress = _goalY > 0f ? _viewTop / _goalY : 0f;
            _background.sprite = progress < 0.5f
                ? VerticalGradient("bgLow", (0f, Hex("#0f172a")), (1f, Hex("#1e293b")))
                : VerticalGradient("bgHigh", (0f, Hex("#090d16")), (1f, Hex("#172554")));
            _background.transform.position = new Vector3(cameraTransform.position.x, cameraTransform.position.y, 0f);
            FitScale(_background.transform, _background.sprite, Px(_config.WorldWidth + 40f), Px(vh + 40f));
        }

        void UpdateBlocks(MockSnapshot snapshot, float dt)
        {
            var offsetDecay = Mathf.Pow(0.05f, dt);
            for (var i = 0; i < _blocks.Count; i++)
            {
                var view = _blocks[i];
                var state = snapshot.Blocks[i];
                if (state.Broken)
                {
                    if (view.Root.activeSelf) view.Root.SetActive(false);
                    continue;
                }
                if (!view.Root.activeSelf) view.Root.SetActive(true);

                view.Flash = Mathf.Max(0f, view.Flash - dt * 5f);
                view.OffsetY *= offsetDecay;
                var data = view.Data;
                view.Root.transform.localPosition = new Vector3(Px(data.X), Px(data.Top + view.OffsetY), 0f);

                Color body, armor, weak;
                switch (data.Type)
                {
                    case MockBlockType.Hard: body = Hex("#78350f"); armor = Hex("#fbbf24"); weak = Hex("#fb7185"); break;
                    case MockBlockType.Base: body = Hex("#1e293b"); armor = Hex("#94a3b8"); weak = Color.clear; break;
                    default: body = Hex("#1e3a8a"); armor = Hex("#38bdf8"); weak = Hex("#f43f5e"); break;
                }
                if (state.Hp == 1)
                {
                    body = Hex("#7f1d1d");
                    armor = Hex("#f87171");
                }
                view.Body.color = view.Flash > 0f ? Color.white : body;
                view.Armor.color = armor;
                view.Weak.color = weak;

                var damaged = state.Hp < data.MaxHp;
                var badly = state.Hp <= data.MaxHp / 2f;
                view.Cracks[0].enabled = view.Cracks[1].enabled = damaged;
                view.Cracks[2].enabled = view.Cracks[3].enabled = damaged && badly;
                var hpText = state.Hp.ToString();
                if (view.Hp.text != hpText) view.Hp.text = hpText;
            }
        }

        void UpdateBall(MockBallSnapshot ball, bool simulating)
        {
            var radius = _config.Ball.Radius;
            _ball.localPosition = new Vector3(Px(ball.X), Px(ball.Y), 0f);
            _ball.localScale = new Vector3(_squashX, _squashY, 1f);
            _cross.localRotation = Quaternion.Euler(0f, 0f, -_rollAngle * Mathf.Rad2Deg);

            var dark = Rgba(15, 23, 42, 0.28f);
            switch (ball.JumpStage)
            {
                case 1:
                    _aura.enabled = true;
                    _aura.color = Rgba(56, 189, 248, 0.38f);
                    _aura.transform.localScale = Vector3.one * Px((radius + 7f) * 2f);
                    _auraRing.enabled = true;
                    _body.sprite = _bodyFirst;
                    SetCross(new Color(1f, 1f, 1f, 0.65f));
                    _outline.color = Hex("#bae6fd");
                    break;
                case 2:
                    _aura.enabled = false;
                    _auraRing.enabled = false;
                    _body.sprite = _bodySecond;
                    SetCross(dark);
                    _outline.color = Hex("#64748b");
                    break;
                default:
                    _aura.enabled = ball.Grounded;
                    _aura.color = Rgba(56, 189, 248, 0.22f);
                    _aura.transform.localScale = Vector3.one * Px((radius + 3.5f) * 2f);
                    _auraRing.enabled = false;
                    _body.sprite = _bodyIdle;
                    SetCross(dark);
                    _outline.color = Hex("#64748b");
                    break;
            }

            // 残像（古い順に小さく）
            if (simulating)
            {
                _trail.Add((ball.X, ball.Y, 0.65f, ball.JumpStage));
                if (_trail.Count > TrailMax) _trail.RemoveAt(0);
                for (var i = 0; i < _trail.Count; i++)
                {
                    var t = _trail[i];
                    _trail[i] = (t.x, t.y, t.alpha * 0.88f, t.stage);
                }
            }
            for (var i = 0; i < TrailMax; i++)
            {
                var renderer = _trailRenderers[i];
                if (i >= _trail.Count)
                {
                    renderer.enabled = false;
                    continue;
                }
                var t = _trail[i];
                renderer.enabled = true;
                renderer.transform.localPosition = new Vector3(Px(t.x), Px(t.y), 0f);
                renderer.transform.localScale = Vector3.one * Px(radius * 2f * (i + 1) / _trail.Count * 0.85f);
                renderer.color = t.stage == 1 ? Rgba(56, 189, 248, t.alpha * 0.6f)
                    : t.stage == 2 ? Rgba(203, 213, 225, t.alpha * 0.35f)
                    : Rgba(248, 250, 252, t.alpha * 0.22f);
            }
        }

        void SetCross(Color color)
        {
            _crossLines[0].color = color;
            _crossLines[1].color = color;
        }

        void UpdateEffects(float dt)
        {
            for (var i = _rings.Count - 1; i >= 0; i--)
            {
                var ring = _rings[i];
                ring.R += (ring.MaxR - ring.R) * Mathf.Min(1f, dt * 12f);
                ring.Alpha -= dt * 2.6f;
                if (ring.Alpha <= 0f)
                {
                    Destroy(ring.Renderer.gameObject);
                    _rings.RemoveAt(i);
                    continue;
                }
                ring.Renderer.transform.localPosition = new Vector3(Px(ring.X), Px(ring.Y), 0f);
                ring.Renderer.transform.localScale = new Vector3(Px(ring.R * 2f), Px(ring.R * 2f * 0.38f), 1f);
                ring.Renderer.color = Rgba(226, 232, 240, ring.Alpha);
            }

            for (var i = _particles.Count - 1; i >= 0; i--)
            {
                var p = _particles[i];
                p.X += p.VX * dt;
                p.Y += p.VY * dt;
                p.VY -= 520f * dt;
                p.Life -= p.Decay * dt;
                if (p.Life <= 0f)
                {
                    ReleaseParticle(p.Renderer);
                    _particles.RemoveAt(i);
                    continue;
                }
                p.Renderer.transform.localPosition = new Vector3(Px(p.X), Px(p.Y), 0f);
                var c = p.Renderer.color;
                c.a = p.Life;
                p.Renderer.color = c;
            }

            for (var i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.Y += 55f * dt;
                p.Life -= dt * 1.35f;
                if (p.Life <= 0f)
                {
                    ReleasePopup(p);
                    _popups.RemoveAt(i);
                    continue;
                }
                p.Text.transform.localPosition = new Vector3(Px(p.X), Px(p.Y), 0f);
                p.Shadow.transform.localPosition = new Vector3(Px(p.X + 1f), Px(p.Y - 1f), 0f);
                var c = p.Text.color;
                c.a = p.Life;
                p.Text.color = c;
                p.Shadow.color = new Color(0.06f, 0.09f, 0.16f, p.Life);
            }
        }
    }
}
