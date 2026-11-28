using System;
using System.Collections.Generic;
using BlockClimber.Core.Mock;
using UnityEngine;
using UnityEngine.UI;

namespace BlockClimber.Game.Mock
{
    /// <summary>モック版の画面（表示層）。見た目の違う版（Polished / Sketch）を差し替えられるようにする。</summary>
    public interface IMockView
    {
        void Initialize(MockConfig config, Material material, Camera targetCamera);
        void BuildStage(MockStageData stage);
        void ResetCamera(MockSnapshot snapshot);
        void OnEvents(IReadOnlyList<MockEvent> events, MockSnapshot snapshot, MockSound sound, ref bool hintHidden);
        void Render(MockSnapshot snapshot, float dt, bool simulating);
    }

    /// <summary>モック版の UI（HUD・スタート・クリア・ゲームオーバー）。</summary>
    public interface IMockUI
    {
        MockTapArea TapArea { get; }
        GameObject StartScreen { get; }
        GameObject ClearScreen { get; }
        GameObject GameOverScreen { get; }

        event Action StartPressed;
        event Action RetryPressed;
        event Action NextPressed;
        event Action SoundPressed;
        event Action<int> StagePressed;

        void Build(MockConfig config);
        void Layout(UnityEngine.Rect viewport, bool matchHeight);
        void UpdateHud(MockSnapshot snapshot, bool hintHidden);
        /// <summary>スタート画面のボタンの動き（脈動など）。</summary>
        void AnimateStart(float time);
        void SetSound(bool on);
        void SetSelectedStage(int index);
        void ShowClear(MockSnapshot snapshot);
        void ShowGameOver(MockSnapshot snapshot, MockStageConfig stage);
    }

    /// <summary>uGUI をコードで組み立てるときの共通部品。</summary>
    public static class UiKit
    {
        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static LayoutElement Size(Component component, float height = -1f, float width = -1f)
        {
            var element = component.gameObject.GetComponent<LayoutElement>();
            if (element == null) element = component.gameObject.AddComponent<LayoutElement>();
            if (height >= 0f) element.preferredHeight = height;
            if (width >= 0f) element.preferredWidth = width;
            return element;
        }

        public static T Group<T>(Component component, float spacing, RectOffset padding, TextAnchor align) where T : HorizontalOrVerticalLayoutGroup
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

        /// <summary>uGUI の画面を作る：Canvas（基準 480×860）と、ゲーム画面に合わせる Container。</summary>
        public static RectTransform NewCanvas(Transform parent, out CanvasScaler scaler)
        {
            var canvasObject = new GameObject("Canvas");
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(MockUI.ReferenceWidth, MockUI.ReferenceHeight);
            canvasObject.AddComponent<GraphicRaycaster>();

            var container = NewRect("Container", canvasObject.transform);
            Stretch(container);
            return container;
        }

        public static void FitContainer(RectTransform container, CanvasScaler scaler, UnityEngine.Rect viewport, bool matchHeight)
        {
            scaler.matchWidthOrHeight = matchHeight ? 1f : 0f;
            container.anchorMin = viewport.min;
            container.anchorMax = viewport.max;
            container.offsetMin = container.offsetMax = Vector2.zero;
        }
    }
}
