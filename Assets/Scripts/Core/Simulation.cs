using System;
using System.Collections.Generic;

namespace BlockClimber.Core
{
    /// <summary>
    /// Core の入口。表示層もテストもこの API だけを使う。
    /// 1回の Step で固定ステップ（1/stepsPerSecond 秒）ぶん進める。タイマーは整数のステップで数える。
    /// </summary>
    public sealed class Simulation
    {
        sealed class Leaf
        {
            public LeafData Data;
            public Rect Rect;
            /// <summary>着地から崩壊までのステップ数。null は崩れない。</summary>
            public int? DurationSteps;
            public LeafState State;
            public int RemainingSteps;
            public int RegrowSteps;
            public bool Trembled;
            public bool[] Holes;
        }

        readonly GameConfig _config;
        readonly LevelData _level;
        readonly Leaf[] _leaves;
        readonly List<GameEvent> _events = new List<GameEvent>();
        readonly float _dt;
        readonly int _coyoteSteps;
        readonly int _jumpBufferSteps;
        readonly int _trembleLeadSteps;
        readonly int _regrowSteps;

        int _step;

        // ジャック
        float _x;
        float _y;
        float _vx;
        float _vy;
        bool _grounded;
        Leaf _groundLeaf;
        int _jumpStage;
        bool _canDoubleJump;
        bool _hitBlockThisAirtime;
        int _coyoteTimer;
        int _jumpBufferTimer;

        public Simulation(GameConfig config, LevelSet levels, int phaseIndex)
        {
            _config = config;
            _level = levels.Phases[phaseIndex];
            _dt = config.StepSeconds;
            _coyoteSteps = config.ToSteps(config.Jack.CoyoteTime);
            _jumpBufferSteps = config.ToSteps(config.Jack.JumpBufferTime);
            _trembleLeadSteps = config.ToSteps(config.Leaf.TrembleLeadTime);
            _regrowSteps = config.ToSteps(config.Leaf.RegrowTime);

            _leaves = new Leaf[_level.Leaves.Count];
            for (var i = 0; i < _leaves.Length; i++)
            {
                var data = _level.Leaves[i];
                if (!config.Leaf.Durations.TryGetValue(data.Type ?? "", out var duration))
                {
                    throw new ArgumentException($"葉 {data.Id} の種類 '{data.Type}' が設定の leaf.durations にない");
                }
                var leaf = new Leaf
                {
                    Data = data,
                    Rect = LevelGeometry.LeafRect(data, config),
                    DurationSteps = duration.HasValue ? config.ToSteps(duration.Value) : (int?)null,
                    State = LeafState.Idle,
                    Holes = new bool[data.Segments],
                };
                leaf.RemainingSteps = leaf.DurationSteps ?? 0;
                _leaves[i] = leaf;
            }

            var start = FindStartLeaf();
            _x = _level.StartX ?? start.Data.X;
            _vx = config.Jack.RunSpeed;
            LandOn(start);
        }

        public int StepCount => _step;

        public GameSnapshot Snapshot => BuildSnapshot();

        /// <summary>前回呼んでから起きたイベントを返し、空にする。</summary>
        public IReadOnlyList<GameEvent> DrainEvents()
        {
            var drained = _events.ToArray();
            _events.Clear();
            return drained;
        }

        public void Step(InputFrame input)
        {
            _step++;
            if (_coyoteTimer > 0) _coyoteTimer--;
            if (_jumpBufferTimer > 0) _jumpBufferTimer--;

            if (input.Tapped) OnTap();
            UpdateLeaves();
            MoveJack();
        }

        /// <summary>決定性テスト用。状態をまとめたハッシュ（FNV-1a）。</summary>
        public ulong StateHash()
        {
            var hash = 14695981039346656037UL;
            void Mix(int value)
            {
                unchecked
                {
                    for (var i = 0; i < 4; i++)
                    {
                        hash ^= (byte)(value >> (8 * i));
                        hash *= 1099511628211UL;
                    }
                }
            }
            void MixFloat(float value) => Mix(BitConverter.SingleToInt32Bits(value));

            Mix(_step);
            MixFloat(_x);
            MixFloat(_y);
            MixFloat(_vx);
            MixFloat(_vy);
            Mix(_grounded ? 1 : 0);
            Mix(_jumpStage);
            Mix(_canDoubleJump ? 1 : 0);
            Mix(_hitBlockThisAirtime ? 1 : 0);
            Mix(_coyoteTimer);
            Mix(_jumpBufferTimer);
            foreach (var leaf in _leaves)
            {
                Mix((int)leaf.State);
                Mix(leaf.RemainingSteps);
                Mix(leaf.RegrowSteps);
                foreach (var hole in leaf.Holes) Mix(hole ? 1 : 0);
            }
            return hash;
        }

        /// <summary>テスト用：ジャックを空中の指定位置・速度に置く。</summary>
        internal void PlaceJackForTest(float x, float y, float vx, float vy, int jumpStage = 0, bool canDoubleJump = true)
        {
            _x = x;
            _y = y;
            _vx = vx;
            _vy = vy;
            _grounded = false;
            _groundLeaf = null;
            _jumpStage = jumpStage;
            _canDoubleJump = canDoubleJump;
            _hitBlockThisAirtime = false;
            _coyoteTimer = 0;
            _jumpBufferTimer = 0;
        }

        Leaf FindStartLeaf()
        {
            Leaf lowest = null;
            foreach (var leaf in _leaves)
            {
                if (_level.StartLeafId != null && leaf.Data.Id == _level.StartLeafId) return leaf;
                if (lowest == null || leaf.Data.Y < lowest.Data.Y) lowest = leaf;
            }
            if (_level.StartLeafId != null) throw new ArgumentException($"開始の葉 {_level.StartLeafId} がない");
            if (lowest == null) throw new ArgumentException("葉が1枚もない");
            return lowest;
        }

        // ---- 入力とジャンプ ----

        void OnTap()
        {
            if (_grounded || _coyoteTimer > 0)
            {
                FirstJump();
            }
            else if (CanSecondJump())
            {
                SecondJump();
            }
            else
            {
                _jumpBufferTimer = _jumpBufferSteps;
            }
        }

        bool CanSecondJump()
        {
            var jack = _config.Jack;
            if (!_canDoubleJump) return false;
            if (jack.SecondJumpOnlyWhileRising && _vy <= 0f) return false;
            if (jack.NoSecondJumpAfterBlockHit && _hitBlockThisAirtime) return false;
            return true;
        }

        void FirstJump()
        {
            _vy = _config.Jack.FirstJumpSpeed;
            _grounded = false;
            _groundLeaf = null;
            _coyoteTimer = 0;
            _jumpBufferTimer = 0;
            _canDoubleJump = true;
            _jumpStage = 1;
            _hitBlockThisAirtime = false;
            _events.Add(GameEvent.Jumped(_step, 1));
        }

        void SecondJump()
        {
            _vy = _config.Jack.SecondJumpSpeed;
            _coyoteTimer = 0;
            _jumpBufferTimer = 0;
            _canDoubleJump = false;
            _jumpStage = 2;
            _events.Add(GameEvent.Jumped(_step, 2));
        }

        // ---- 葉 ----

        void UpdateLeaves()
        {
            foreach (var leaf in _leaves)
            {
                switch (leaf.State)
                {
                    case LeafState.Counting:
                    case LeafState.Trembling:
                        leaf.RemainingSteps--;
                        if (!leaf.Trembled && leaf.RemainingSteps <= _trembleLeadSteps)
                        {
                            leaf.Trembled = true;
                            leaf.State = LeafState.Trembling;
                            _events.Add(GameEvent.LeafTrembled(_step, leaf.Data.Id));
                        }
                        if (leaf.RemainingSteps <= 0)
                        {
                            leaf.RemainingSteps = 0;
                            leaf.State = LeafState.Collapsed;
                            leaf.RegrowSteps = _regrowSteps;
                            _events.Add(GameEvent.LeafCollapsed(_step, leaf.Data.Id));
                        }
                        break;
                    case LeafState.Collapsed:
                        leaf.RegrowSteps--;
                        if (leaf.RegrowSteps <= 0)
                        {
                            // 復活で穴も秒数も元に戻る
                            leaf.State = LeafState.Idle;
                            leaf.RegrowSteps = 0;
                            leaf.RemainingSteps = leaf.DurationSteps ?? 0;
                            leaf.Trembled = false;
                            Array.Clear(leaf.Holes, 0, leaf.Holes.Length);
                            _events.Add(GameEvent.LeafRegrown(_step, leaf.Data.Id));
                        }
                        break;
                }
            }
        }

        int SegmentAt(Leaf leaf, float x)
        {
            var index = (int)Math.Floor((x - leaf.Rect.Left) / _config.Leaf.SegmentWidth);
            return Math.Max(0, Math.Min(leaf.Holes.Length - 1, index));
        }

        bool HasSupport(Leaf leaf, float x) =>
            leaf.State != LeafState.Collapsed && !leaf.Holes[SegmentAt(leaf, x)];

        // ---- ジャックの移動と当たり判定 ----

        void MoveJack()
        {
            var jack = _config.Jack;
            var prevX = _x;
            var prevY = _y;

            _x += _vx * _dt;

            if (_grounded)
            {
                // 葉の端・茎・壁で振り返る（端からは落ちない）
                var rect = _groundLeaf.Rect;
                if (_x > rect.Right)
                {
                    _x = rect.Right;
                    _vx = -Math.Abs(_vx);
                }
                else if (_x < rect.Left)
                {
                    _x = rect.Left;
                    _vx = Math.Abs(_vx);
                }
                ApplyStalks(prevX);
                ApplyWalls();

                if (HasSupport(_groundLeaf, _x)) return;

                // 足場が崩れた・穴の上に来た：落下を始め、少しの間は1段目を受け付ける
                _grounded = false;
                _groundLeaf = null;
                _jumpStage = 0;
                _coyoteTimer = _coyoteSteps;
            }
            else
            {
                ApplyWalls();
            }

            var oldVy = _vy;
            _vy = Math.Max(_vy - jack.Gravity * _dt, -jack.MaxFallSpeed);
            if (_jumpStage == 1 && _vy <= 0f) _jumpStage = 0;
            // 台形則：重力が一定なら最高点が理論値と一致する
            _y += (oldVy + _vy) * 0.5f * _dt;

            Collide(prevX, prevY);
        }

        void ApplyWalls()
        {
            var radius = _config.Jack.Radius;
            if (_x - radius < 0f)
            {
                _x = radius;
                _vx = Math.Abs(_vx);
            }
            else if (_x + radius > _config.StageWidth)
            {
                _x = _config.StageWidth - radius;
                _vx = -Math.Abs(_vx);
            }
        }

        void ApplyStalks(float prevX)
        {
            var half = _config.Stalk.Width / 2f + _config.Jack.Radius;
            foreach (var stalk in _level.Stalks)
            {
                if (_y < stalk.YFrom || _y > stalk.YTo) continue;
                var left = stalk.X - half;
                var right = stalk.X + half;
                if (prevX <= left && _x > left)
                {
                    _x = left;
                    _vx = -Math.Abs(_vx);
                }
                else if (prevX >= right && _x < right)
                {
                    _x = right;
                    _vx = Math.Abs(_vx);
                }
            }
        }

        void Collide(float prevX, float prevY)
        {
            var jack = _config.Jack;
            var radius = jack.Radius;
            foreach (var leaf in _leaves)
            {
                if (leaf.State == LeafState.Collapsed) continue;
                var rect = leaf.Rect;
                var dx = _x - Math.Max(rect.Left, Math.Min(_x, rect.Right));
                var dy = _y - Math.Max(rect.Bottom, Math.Min(_y, rect.Top));
                if (dx * dx + dy * dy >= radius * radius) continue;

                var inside = _x >= rect.Left && _x <= rect.Right;
                if (inside)
                {
                    // 穴の区画は上からも下からも素通りする
                    if (leaf.Holes[SegmentAt(leaf, _x)]) continue;
                    var wasAbove = prevY - radius >= rect.Top - jack.ContactTolerance;
                    var wasBelow = prevY + radius <= rect.Bottom + jack.ContactTolerance;
                    if (wasAbove && _vy <= 0f)
                    {
                        LandOn(leaf);
                        if (_jumpBufferTimer > 0) FirstJump();
                        return;
                    }
                    if (wasBelow && _vy > 0f)
                    {
                        HitFromBelow(leaf);
                        return;
                    }
                    // 穴を抜ける途中で隣の区画にかかった場合などは判定しない
                    continue;
                }

                // 側面：来た側へ押し戻して向きを変える
                if (prevX < rect.Left)
                {
                    _x = rect.Left - radius;
                    _vx = -Math.Abs(_vx);
                }
                else
                {
                    _x = rect.Right + radius;
                    _vx = Math.Abs(_vx);
                }
            }
        }

        void LandOn(Leaf leaf)
        {
            _y = leaf.Rect.Top + _config.Jack.Radius;
            _vy = 0f;
            _grounded = true;
            _groundLeaf = leaf;
            _canDoubleJump = true;
            _jumpStage = 0;
            _hitBlockThisAirtime = false;
            _coyoteTimer = _coyoteSteps;
            _events.Add(GameEvent.Landed(_step, leaf.Data.Id));

            if (leaf.State == LeafState.Idle && leaf.DurationSteps.HasValue)
            {
                leaf.State = LeafState.Counting;
            }
        }

        void HitFromBelow(Leaf leaf)
        {
            var attack = _jumpStage == 1;
            _y = leaf.Rect.Bottom - _config.Jack.Radius;
            _vy = -_vy * _config.Jack.BounceFactor;
            _hitBlockThisAirtime = true;
            _jumpStage = 0;
            if (!attack) return;

            // 1段目だけが穴をあける。穴があいた葉は残り秒数が減る
            var segment = SegmentAt(leaf, _x);
            leaf.Holes[segment] = true;
            if (leaf.DurationSteps.HasValue)
            {
                var reduction = (int)Math.Round(leaf.RemainingSteps * _config.Leaf.HoleTimeReduction, MidpointRounding.AwayFromZero);
                leaf.RemainingSteps = Math.Max(0, leaf.RemainingSteps - reduction);
            }
            _events.Add(GameEvent.HoleOpened(_step, leaf.Data.Id, segment));
        }

        GameSnapshot BuildSnapshot()
        {
            var leaves = new LeafSnapshot[_leaves.Length];
            for (var i = 0; i < _leaves.Length; i++)
            {
                var leaf = _leaves[i];
                leaves[i] = new LeafSnapshot
                {
                    Id = leaf.Data.Id,
                    State = leaf.State,
                    Holes = (bool[])leaf.Holes.Clone(),
                    RemainingTime = leaf.DurationSteps.HasValue ? leaf.RemainingSteps * _dt : (float?)null,
                };
            }
            return new GameSnapshot
            {
                Step = _step,
                Jack = new JackSnapshot
                {
                    X = _x,
                    Y = _y,
                    VX = _vx,
                    VY = _vy,
                    Grounded = _grounded,
                    JumpStage = _jumpStage,
                    CanDoubleJump = _canDoubleJump,
                    GroundLeafId = _groundLeaf?.Data.Id,
                },
                Leaves = leaves,
            };
        }
    }
}
