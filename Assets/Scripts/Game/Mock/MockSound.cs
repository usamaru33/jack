using System;
using UnityEngine;

namespace BlockClimber.Game.Mock
{
    /// <summary>
    /// モックの効果音（Tone.js）を、実行時に合成した AudioClip で近似する。
    /// </summary>
    public sealed class MockSound : MonoBehaviour
    {
        const int SampleRate = 44100;

        AudioSource _source;
        AudioClip[] _land;
        AudioClip[] _break;
        AudioClip _jump1;
        AudioClip _jump2;
        AudioClip _armor;
        AudioClip _dull;
        AudioClip _clear;
        AudioClip _gameOver;

        public bool Enabled { get; set; } = true;

        void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;

            _land = new AudioClip[9];
            for (var i = 0; i < _land.Length; i++)
            {
                var freq = 210f + i * 12f;
                _land[i] = Make($"land{i}", 0.07f, -12f, t => Sine(freq * t) * Env(t, 0.005f, 0.08f));
            }
            _break = new AudioClip[11];
            var noise = new System.Random(1);
            for (var i = 0; i < _break.Length; i++)
            {
                var freq = 520f + i * 40f;
                _break[i] = Make($"break{i}", 0.22f, -9f, t =>
                    (float)(noise.NextDouble() * 2 - 1) * Env(t, 0.005f, 0.14f) * 0.8f
                    + Sine(freq * t) * Env(t, 0.005f, 0.08f) * 0.5f);
            }
            _jump1 = Make("jump1", 0.3f, -8f, t => Triangle(Sweep(t, 261.6f, 640f, 0.14f)) * Env(t, 0.01f, 0.18f, 0.05f, 0.125f));
            _jump2 = Make("jump2", 0.26f, -9f, t => Sine(Sweep(t, 392f, 880f, 0.12f)) * Env(t, 0.008f, 0.14f, 0.02f, 0.125f));
            _armor = Make("armor", 0.16f, -10f, t => Sine(Membrane(t, 98f, 2f, 0.03f)) * Env(t, 0.005f, 0.09f));
            _dull = Make("dull", 0.1f, -11f, t => Sine(Membrane(t, 65.4f, 1.2f, 0.01f)) * Env(t, 0.002f, 0.06f));
            _clear = Make("clear", 0.9f, -8f, t => Chord(t, 523.3f, 659.3f, 784f, 1046.5f));
            _gameOver = Make("gameover", 0.9f, -9f, t => Chord(t, 311.1f, 293.7f, 277.2f, 261.6f));
        }

        public void Land(int layer) => Play(_land[Mathf.Clamp(layer, 0, 8)]);
        public void Break(int layer) => Play(_break[Mathf.Clamp(layer, 0, 10)]);
        public void Jump1() => Play(_jump1);
        public void Jump2() => Play(_jump2);
        public void Armor() => Play(_armor);
        public void Dull() => Play(_dull);
        public void Clear() => Play(_clear);
        public void GameOver() => Play(_gameOver);

        void Play(AudioClip clip)
        {
            if (Enabled && clip != null) _source.PlayOneShot(clip);
        }

        static AudioClip Make(string name, float seconds, float db, Func<float, float> sample)
        {
            var count = (int)(seconds * SampleRate);
            var data = new float[count];
            var gain = Mathf.Pow(10f, db / 20f);
            for (var i = 0; i < count; i++) data[i] = Mathf.Clamp(sample(i / (float)SampleRate) * gain, -1f, 1f);
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 位相（周波数×時間の積分）を返す関数と、波形

        static float Sine(float phase) => Mathf.Sin(2f * Mathf.PI * phase);

        static float Triangle(float phase)
        {
            var p = phase - Mathf.Floor(phase);
            return 4f * Mathf.Abs(p - 0.5f) - 1f;
        }

        /// <summary>from から to へ duration 秒で指数的に上がる周波数の位相。</summary>
        static float Sweep(float t, float from, float to, float duration)
        {
            var k = Mathf.Log(to / from) / duration;
            if (t <= duration) return from * (Mathf.Exp(k * t) - 1f) / k;
            var end = from * (Mathf.Exp(k * duration) - 1f) / k;
            return end + to * (t - duration);
        }

        /// <summary>MembraneSynth 風：octaves 分高い音から pitchDecay 秒で base まで下がる。</summary>
        static float Membrane(float t, float baseFreq, float octaves, float pitchDecay)
        {
            var start = baseFreq * Mathf.Pow(2f, octaves);
            return Sweep(t, start, baseFreq, pitchDecay);
        }

        /// <summary>ADSR（note は鳴らす長さ）。sustain 0 なら attack→decay だけ。</summary>
        static float Env(float t, float attack, float decay, float sustain = 0f, float note = 0f)
        {
            float level;
            if (t < attack) level = t / attack;
            else if (t < attack + decay) level = Mathf.Lerp(1f, sustain, (t - attack) / decay);
            else level = sustain;
            if (note > 0f && t > note) level *= Mathf.Max(0f, 1f - (t - note) / 0.15f);
            return level;
        }

        static float Chord(float t, params float[] freqs)
        {
            var sum = 0f;
            foreach (var f in freqs) sum += Triangle(f * t);
            return sum / freqs.Length * Env(t, 0.005f, 0.1f, 0.3f, 0.5f) * 1.2f;
        }
    }
}
