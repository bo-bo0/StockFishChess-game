using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StockFishChess.Chess.Tests
{
    public sealed class ChessSceneAuthoringTests
    {
        [Test]
        public void SavedMenuIncludesAllDifficultiesAndFullStrengthMax()
        {
            const string path = "Assets/Scenes/ChessGame.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool alreadyLoaded = scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                ChessApplication app = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ChessApplication>(true)).Single();
                DifficultyPreset[] defaults = DifficultyPreset.Defaults();
                CollectionAssert.AreEqual(defaults.Select(preset => preset.Name), app.Configuration.Difficulties.Select(preset => preset.Name));
                SerializedProperty buttons = new SerializedObject(app).FindProperty("menu.difficulties");
                Assert.That(buttons.arraySize, Is.EqualTo(app.Configuration.Difficulties.Length));
                for (int i = 0; i < buttons.arraySize; i++)
                {
                    var button = (Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.That(button, Is.Not.Null);
                    Assert.That(button.GetComponentInChildren<Text>().text, Is.EqualTo(app.Configuration.Difficulties[i].Name));
                }
                foreach (DifficultyPreset max in new[] { defaults.Last(), app.Configuration.Difficulties.Last() })
                {
                    Assert.That(max.Name, Is.EqualTo("Max"));
                    Assert.That(max.Mode, Is.EqualTo(StrengthMode.Skill));
                    Assert.That(max.Skill, Is.EqualTo(20));
                    Assert.That(max.DepthLimit, Is.Zero);
                }
            }
            finally { if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void MatchLayoutWorksWithoutABrandHeading()
        {
            const string path = "Assets/Scenes/ChessGame.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool alreadyLoaded = scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            ChessApplication app = null;
            try
            {
                ChessApplication saved = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ChessApplication>(true)).Single();
                app = Object.Instantiate(saved);
                object view = typeof(ChessApplication).GetField("gameplay", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                MethodInfo layout = view.GetType().GetMethod("Layout", BindingFlags.Instance | BindingFlags.NonPublic);
                var board = (RectTransform)app.Board.transform;
                Assert.That(board.parent.Find("Brand"), Is.Null);
                foreach (Vector2 size in new[] { new Vector2(900, 1500), new Vector2(1440, 900), new Vector2(900, 1500) })
                {
                    Assert.DoesNotThrow(() => layout.Invoke(view, new object[] { size.x, size.y }));
                    Assert.That(board.rect.width, Is.GreaterThan(0));
                    Assert.That(board.rect.height, Is.EqualTo(board.rect.width));
                    Assert.That(board.parent.Find("Brand"), Is.Null);
                }
            }
            finally
            {
                if (app != null) Object.DestroyImmediate(app.gameObject);
                if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void SavedUiUsesPersistentKritaSpritesAndSlicedControlFrames()
        {
            const string path = "Assets/Scenes/ChessGame.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool alreadyLoaded = scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                Transform[] hierarchy = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
                foreach (Button button in hierarchy.Select(item => item.GetComponent<Button>()).Where(item => item != null))
                {
                    Image image = button.GetComponent<Image>();
                    Assert.That(image.sprite, Is.Not.Null, button.name);
                    Assert.That(image.type, Is.EqualTo(Image.Type.Sliced), button.name);
                    Assert.That(AssetDatabase.GetAssetPath(image.sprite), Does.StartWith("Assets/Chess/Art/UI/"), button.name);
                    Assert.That(image.sprite.border.x, Is.GreaterThan(0), button.name);
                    Assert.That(image.sprite.border.y, Is.GreaterThan(0), button.name);
                    Assert.That(image.raycastTarget, Is.True, button.name);
                }
                Image background = hierarchy.Single(item => item.name == "Background").GetComponent<Image>();
                Assert.That(background.sprite.name, Is.EqualTo("background_walnut"));
                Assert.That(background.raycastTarget, Is.False);
                foreach (Image decoration in hierarchy.Where(item => item.name == "Active turn").Select(item => item.GetComponent<Image>()))
                {
                    Assert.That(decoration.sprite.name, Is.EqualTo("inlay_diamond"));
                    Assert.That(decoration.raycastTarget, Is.False);
                }
            }
            finally { if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [TestCase(Side.White)]
        [TestCase(Side.Black)]
        public void BoardArtCoordinatesFollowPerspectiveAndFitInsideTheFrame(Side side)
        {
            const string path = "Assets/Scenes/ChessGame.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool alreadyLoaded = scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            ChessBoardView board = null;
            try
            {
                ChessBoardView saved = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ChessBoardView>(true)).Single();
                var config = Resources.Load<ChessConfiguration>("ChessConfiguration");
                Assert.That(config.Coordinates.Length, Is.EqualTo(16));
                for (int i = 0; i < 16; i++)
                {
                    Assert.That(config.Coordinates[i], Is.Not.Null);
                    Assert.That(config.Coordinates[i].name, Is.EqualTo("coordinates_atlas_" + i));
                }
                Assert.That(saved.GetComponent<BoardFrame>(), Is.Not.Null);
                Assert.That(saved.GetComponent<BoardFrame>().raycastTarget, Is.False);
                board = Object.Instantiate(saved);
                board.Initialize(config, new PlayerPreferences { Animations = false });
                board.Render(Position.FromFen(Position.StartingFen), side, null);
                var serialized = new SerializedObject(board);
                SerializedProperty coordinates = serialized.FindProperty("coordinates");
                Assert.That(coordinates.arraySize, Is.EqualTo(32));
                for (int i = 0; i < 32; i++)
                {
                    var image = (Image)coordinates.GetArrayElementAtIndex(i).objectReferenceValue;
                    int index = (side == Side.White ? i % 8 : 7 - i % 8) + (i >= 16 ? 8 : 0);
                    Assert.That(image.sprite, Is.EqualTo(config.Coordinates[index]));
                    Assert.That(image.color, Is.EqualTo(Color.white));
                    Assert.That(image.raycastTarget, Is.False);
                    Assert.That(image.preserveAspect, Is.True);
                    RectTransform rect = image.rectTransform;
                    Vector2 center = (rect.anchorMin + rect.anchorMax) * .5f;
                    Assert.That(i < 16 ? center.y : center.x, Is.EqualTo(i < 8 || i >= 16 && i < 24 ? .0225f : .9775f).Within(.00001f));
                    Assert.That(rect.anchorMax.x - rect.anchorMin.x, Is.InRange(.01f, .03f));
                    Assert.That(rect.anchorMax.y - rect.anchorMin.y, Is.InRange(.01f, .03f));
                    Assert.That(rect.sizeDelta, Is.EqualTo(Vector2.zero));
                }
            }
            finally
            {
                if (board != null) Object.DestroyImmediate(board.gameObject);
                if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void SavedSceneContainsTheCompleteStaticHierarchyAndPersistentInputReferences()
        {
            const string path = "Assets/Scenes/ChessGame.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool alreadyLoaded = scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                Transform[] hierarchy = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
                Assert.That(hierarchy.Length, Is.GreaterThan(500));
                foreach (Transform item in hierarchy) Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject), Is.Zero, item.name);
                ChessApplication app = hierarchy.Select(item => item.GetComponent<ChessApplication>()).Single(item => item != null);
                Assert.That(app.Canvas, Is.Not.Null); Assert.That(app.Board, Is.Not.Null); Assert.That(app.Board.Grid, Is.Not.Null);
                Assert.That(hierarchy.Count(item => item.GetComponent<ChessSquareInput>() != null), Is.EqualTo(64));
                Assert.That(hierarchy.Count(item => item.GetComponent<MoveIndicator>() != null), Is.EqualTo(64));
                Assert.That(hierarchy.Count(item => item.GetComponent<AudioSource>() != null), Is.EqualTo(1));
                Assert.That(hierarchy.Count(item => item.GetComponent<Camera>() != null), Is.EqualTo(1));
                Assert.That(hierarchy.Count(item => item.GetComponent<EventSystem>() != null), Is.EqualTo(1));
                InputSystemUIInputModule input = hierarchy.Select(item => item.GetComponent<InputSystemUIInputModule>()).Single(item => item != null);
                Assert.That(AssetDatabase.Contains(input.actionsAsset), Is.True);
                Assert.That(AssetDatabase.Contains(input.point), Is.True); Assert.That(input.point.action, Is.Not.Null);
                Assert.That(AssetDatabase.Contains(input.leftClick), Is.True); Assert.That(input.leftClick.action, Is.Not.Null);
                Assert.That(hierarchy.Where(item => item.name.EndsWith("dialog")).All(item => !item.gameObject.activeSelf), Is.True);
                SerializedProperty dialogs = new SerializedObject(app).FindProperty("dialogs");
                Assert.That(dialogs.arraySize, Is.EqualTo(4));
                for (int i = 0; i < dialogs.arraySize; i++)
                {
                    SerializedProperty dialog = dialogs.GetArrayElementAtIndex(i);
                    string kind = dialog.FindPropertyRelative("Kind").stringValue;
                    foreach (string field in new[] { "Root", "heading", "body" })
                        Assert.That(dialog.FindPropertyRelative(field).objectReferenceValue, Is.Not.Null, kind + "." + field);
                    SerializedProperty actions = dialog.FindPropertyRelative("actions");
                    Assert.That(actions.arraySize, Is.GreaterThan(0), kind);
                    for (int action = 0; action < actions.arraySize; action++)
                        Assert.That(actions.GetArrayElementAtIndex(action).objectReferenceValue, Is.Not.Null, kind + ".actions[" + action + "]");
                }
            }
            finally { if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
