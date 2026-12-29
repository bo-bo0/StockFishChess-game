using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace StockFishChess.Chess.Tests
{
    public sealed class ChessSceneAuthoringTests
    {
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
