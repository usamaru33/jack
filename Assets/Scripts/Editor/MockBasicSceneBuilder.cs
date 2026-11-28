using BlockClimber.Core.Mock;
using BlockClimber.Game;
using BlockClimber.Game.MockBasic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BlockClimber.EditorTools
{
    /// <summary>
    /// モックのロジック確認用シーン（MockBasic.unity）を作る。
    /// Unity 標準の Square / Circle スプライトと uGUI の標準部品だけで組み、すべてシーン上の GameObject として置く。
    /// バッチモード: -executeMethod BlockClimber.EditorTools.MockBasicSceneBuilder.Build
    /// </summary>
    public static class MockBasicSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MockBasic.unity";
        public const string ConfigPath = "Assets/Config/mock_config.json";
        const string ArtFolder = "Assets/Art/MockBasic";
        const string PrefabFolder = "Assets/Prefabs/MockBasic";
        const string BlockPrefabPath = PrefabFolder + "/Block.prefab";
        /// <summary>2D Sprite パッケージの標準図形（GameObject > 2D Object > Sprites で使われるもの）。</summary>
        const string PackageShapes = "Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/";
        const float Ppu = BasicGame.PixelsPerUnit;
        /// <summary>シーンに並べておくプレビューのステージ（実行すると作り直す）。</summary>
        const uint PreviewSeed = 1;

        [MenuItem("BlockClimber/Rebuild Mock Basic Scene")]
        public static void Build()
        {
            // 新しいシーンを開くと読み込み済みのアセットが解放されることがあるので、アセットはシーンを作ってから読む
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = MockConfig.FromJson(AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigPath).text);
            var square = ImportShape("Square");
            var circle = ImportShape("Circle");
            var material = AssetDatabase.LoadAssetAtPath<Material>(UnlitSprite.MaterialAssetPath);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildBlockPrefab(square, material, font);
            var blockPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BlockPrefabPath).GetComponent<BasicBlock>();
            var width = config.WorldWidth / Ppu;

            // カメラ：横幅＝10ユニット（縦長の画面で約18ユニット）
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 9f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.17f, 0.2f);
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 20f;
            cameraObject.transform.position = new Vector3(width / 2f, 4f, -10f);
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = false;
            cameraData.renderShadows = false;

            // ワールド：ステージ（プレビュー）・ボール・奈落とゴールの線
            var world = new GameObject("World").transform;
            var stageRoot = new GameObject("Stage").transform;
            stageRoot.SetParent(world, false);
            var preview = MockStageGenerator.Generate(config, 0, PreviewSeed);
            foreach (var data in preview.Blocks)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(blockPrefab.gameObject, stageRoot);
                instance.GetComponent<BasicBlock>().Setup(data, Ppu);
            }

            var ball = NewSprite("Ball", world, circle, material, Color.white, 10);
            var diameter = config.Ball.Radius * 2f / Ppu;
            ball.transform.localScale = new Vector3(diameter / circle.bounds.size.x, diameter / circle.bounds.size.y, 1f);
            ball.transform.localPosition = new Vector3(config.WorldWidth / 4f / Ppu, config.Ball.Radius / Ppu, 0f);

            var abyss = NewSprite("AbyssLine", world, square, material, new Color(1f, 0.25f, 0.3f), -1);
            abyss.transform.localScale = new Vector3(width / square.bounds.size.x, 0.06f / square.bounds.size.y, 1f);
            abyss.transform.localPosition = new Vector3(width / 2f, -config.AbyssDepth / Ppu, 0f);
            var goal = NewSprite("GoalLine", world, square, material, new Color(1f, 0.85f, 0.2f), -1);
            goal.transform.localScale = new Vector3(width / square.bounds.size.x, 0.08f / square.bounds.size.y, 1f);
            goal.transform.localPosition = new Vector3(width / 2f, preview.GoalY / Ppu, 0f);

            // UI
            var hud = BuildCanvas(font, out var buttons);
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();

            // GameController
            var controller = new GameObject("GameController").AddComponent<BasicGame>();
            var so = new SerializedObject(controller);
            so.FindProperty("configJson").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigPath);
            so.FindProperty("gameCamera").objectReferenceValue = camera;
            so.FindProperty("stageRoot").objectReferenceValue = stageRoot;
            so.FindProperty("blockPrefab").objectReferenceValue = blockPrefab;
            so.FindProperty("ball").objectReferenceValue = ball.transform;
            so.FindProperty("ballRenderer").objectReferenceValue = ball;
            so.FindProperty("abyssLine").objectReferenceValue = abyss.transform;
            so.FindProperty("goalLine").objectReferenceValue = goal.transform;
            so.FindProperty("hud").objectReferenceValue = hud;
            so.ApplyModifiedPropertiesWithoutUndo();

            // ボタンの OnClick（Inspector に出る永続リスナー）
            Bind(buttons.Start, controller.StartGame);
            Bind(buttons.Normal, controller.SelectNormal);
            Bind(buttons.Hard, controller.SelectHard);
            Bind(buttons.Retry, controller.Retry);
            Bind(buttons.ClearRetry, controller.Retry);
            Bind(buttons.Next, controller.NextStage);
            Bind(buttons.GameOverRetry, controller.Retry);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"MockBasicSceneBuilder: saved {ScenePath}");
        }

        static void Bind(Button button, UnityAction action) => UnityEventTools.AddPersistentListener(button.onClick, action);

        /// <summary>パッケージの標準図形をプロジェクトに写し、1ユニット四方のスプライトとして読み込む。</summary>
        static Sprite ImportShape(string name)
        {
            EnsureFolder(ArtFolder);
            var path = $"{ArtFolder}/{name}.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
            {
                AssetDatabase.CopyAsset(PackageShapes + name + ".png", path);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var source = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = source.width;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        static SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, Material material, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        static void BuildBlockPrefab(Sprite square, Material material, Font font)
        {
            EnsureFolder(PrefabFolder);
            var root = new GameObject("Block");
            var body = NewSprite("Body", root.transform, square, material, Color.white, 0);

            var label = new GameObject("HP");
            label.transform.SetParent(root.transform, false);
            var text = label.AddComponent<TextMesh>();
            text.font = font;
            text.fontSize = 48;
            text.characterSize = 0.06f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = Color.black;
            text.text = "4";
            var labelRenderer = label.GetComponent<MeshRenderer>();
            labelRenderer.sharedMaterial = font.material;
            labelRenderer.sortingOrder = 1;

            var block = root.AddComponent<BasicBlock>();
            var so = new SerializedObject(block);
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("hpLabel").objectReferenceValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, BlockPrefabPath);
            Object.DestroyImmediate(root);
        }

        // ---- UI（uGUI の標準部品） ----

        sealed class Buttons
        {
            public Button Start, Normal, Hard, Retry, ClearRetry, Next, GameOverRetry;
        }

        static DefaultControls.Resources UiResources() => new DefaultControls.Resources
        {
            standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
        };

        static BasicHud BuildCanvas(Font font, out Buttons buttons)
        {
            var canvasObject = new GameObject("Canvas");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(480f, 860f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();
            var root = canvasObject.transform;
            buttons = new Buttons();

            // 状態とイベントの記録（ブロックに重なっても読めるよう、半透明の Panel の上に置く）
            var statusPanel = NewPanel("StatusPanel", root, 0.55f);
            Anchor(statusPanel, new Vector2(0f, 1f), new Vector2(6f, -6f), new Vector2(350f, 96f));
            var status = NewText("Status", statusPanel, font, "", 16, TextAnchor.UpperLeft, Color.white);
            Inset(status.rectTransform, 6f);
            var logPanel = NewPanel("EventLogPanel", root, 0.55f);
            Anchor(logPanel, new Vector2(0f, 0f), new Vector2(6f, 6f), new Vector2(468f, 176f));
            var log = NewText("EventLog", logPanel, font, "", 13, TextAnchor.LowerLeft, new Color(0.85f, 0.9f, 1f));
            Inset(log.rectTransform, 6f);

            buttons.Retry = NewButton("RetryButton", root, font, "リトライ (R)");
            Anchor((RectTransform)buttons.Retry.transform, new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(110f, 36f));

            // スタート
            var start = NewPanel("StartPanel", root);
            Child(NewText("Title", start, font, "BLOCK CLIMBER\nロジック確認用モック", 28, TextAnchor.MiddleCenter, Color.white), 0f, 170f, 420f, 100f);
            Child(NewText("Help", start, font,
                "地上でタップ：1段目（下から当たると4ダメージ）\n空中でタップ：2段目（ダメージなし・1回だけ）\n" +
                "着地・横から当たると1ダメージ／奈落に落ちたら終わり\n操作：クリック／Space／↑／W でジャンプ、R でリトライ",
                15, TextAnchor.MiddleCenter, Color.white), 0f, 60f, 440f, 110f);
            buttons.Normal = NewButton("NormalButton", start, font, "NORMAL（10層）");
            Child(buttons.Normal, -90f, -40f, 160f, 40f);
            buttons.Hard = NewButton("HardButton", start, font, "HARD（15層）");
            Child(buttons.Hard, 90f, -40f, 160f, 40f);
            buttons.Start = NewButton("StartButton", start, font, "スタート");
            Child(buttons.Start, 0f, -110f, 240f, 50f);

            // クリア
            var clear = NewPanel("ClearPanel", root);
            Child(NewText("Title", clear, font, "CLEAR!", 40, TextAnchor.MiddleCenter, Color.yellow), 0f, 110f, 400f, 60f);
            var clearResult = NewText("Result", clear, font, "", 20, TextAnchor.MiddleCenter, Color.white);
            Child(clearResult, 0f, 30f, 400f, 70f);
            buttons.Next = NewButton("NextButton", clear, font, "次のステージ");
            Child(buttons.Next, 0f, -50f, 240f, 44f);
            buttons.ClearRetry = NewButton("RetryButton", clear, font, "もう一度");
            Child(buttons.ClearRetry, 0f, -105f, 240f, 44f);

            // ゲームオーバー
            var gameOver = NewPanel("GameOverPanel", root);
            Child(NewText("Title", gameOver, font, "GAME OVER", 40, TextAnchor.MiddleCenter, new Color(1f, 0.4f, 0.4f)), 0f, 110f, 400f, 60f);
            var gameOverResult = NewText("Result", gameOver, font, "", 20, TextAnchor.MiddleCenter, Color.white);
            Child(gameOverResult, 0f, 30f, 400f, 70f);
            buttons.GameOverRetry = NewButton("RetryButton", gameOver, font, "リトライ");
            Child(buttons.GameOverRetry, 0f, -60f, 240f, 44f);
            clear.gameObject.SetActive(false);
            gameOver.gameObject.SetActive(false);

            var hud = canvasObject.AddComponent<BasicHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("status").objectReferenceValue = status;
            so.FindProperty("eventLog").objectReferenceValue = log;
            so.FindProperty("startPanel").objectReferenceValue = start.gameObject;
            so.FindProperty("clearPanel").objectReferenceValue = clear.gameObject;
            so.FindProperty("gameOverPanel").objectReferenceValue = gameOver.gameObject;
            so.FindProperty("clearResult").objectReferenceValue = clearResult;
            so.FindProperty("gameOverResult").objectReferenceValue = gameOverResult;
            so.FindProperty("normalButton").objectReferenceValue = buttons.Normal.GetComponent<Image>();
            so.FindProperty("hardButton").objectReferenceValue = buttons.Hard.GetComponent<Image>();
            so.ApplyModifiedPropertiesWithoutUndo();
            return hud;
        }

        static Text NewText(string name, Transform parent, Font font, string content, int size, TextAnchor alignment, Color color)
        {
            var go = DefaultControls.CreateText(UiResources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        static Button NewButton(string name, Transform parent, Font font, string label)
        {
            var go = DefaultControls.CreateButton(UiResources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var text = go.GetComponentInChildren<Text>();
            text.font = font;
            text.text = label;
            text.fontSize = 16;
            return go.GetComponent<Button>();
        }

        /// <summary>半透明の黒いパネル（Image）。既定では画面いっぱい。</summary>
        static RectTransform NewPanel(string name, Transform parent, float alpha = 0.75f)
        {
            var go = DefaultControls.CreatePanel(UiResources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, alpha);
            image.raycastTarget = alpha >= 0.7f; // 状態・記録の下敷きはクリックを通す
            return (RectTransform)go.transform;
        }

        static void Inset(RectTransform rect, float margin)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(margin, margin);
            rect.offsetMax = new Vector2(-margin, -margin);
        }

        static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>パネル中央からの位置に置く。</summary>
        static void Child(Component component, float x, float y, float width, float height)
        {
            var rect = (RectTransform)component.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
