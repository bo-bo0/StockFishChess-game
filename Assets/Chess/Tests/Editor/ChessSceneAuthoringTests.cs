using System.Linq;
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
            }
            finally { if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
