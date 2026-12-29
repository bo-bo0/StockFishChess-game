using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace StockFishChess.Chess.Editor
{
    public static class ChessSceneBuilder
    {
        [MenuItem("Chess/Rebuild Playable Scene")]
        public static void BakeScene()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play Mode before rebuilding the chess scene.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ChessConfiguration configuration = Resources.Load<ChessConfiguration>("ChessConfiguration");
            if (configuration == null) throw new InvalidOperationException("ChessConfiguration asset is missing.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Chess Game");
            var app = root.AddComponent<ChessApplication>(); root.AddComponent<ChessPlayerVerification>();
            app.BuildSceneObjects(configuration);
            ConfigureInput(root.GetComponentInChildren<InputSystemUIInputModule>(true));
            if (!EditorSceneManager.SaveScene(scene, ChessBuild.Scene)) throw new InvalidOperationException("Could not save the baked chess scene.");
            AssetDatabase.SaveAssets();
            scene = EditorSceneManager.OpenScene(ChessBuild.Scene, OpenSceneMode.Single);
            foreach (Transform item in scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Transform>(true)))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) != 0)
                    throw new InvalidOperationException("Missing script after reloading the baked scene: " + item.name);
            app = scene.GetRootGameObjects().Select(item => item.GetComponent<ChessApplication>()).Single(item => item != null);
            if (app.Canvas == null || app.Board == null || app.Board.Grid.GetComponentsInChildren<ChessSquareInput>(true).Length != 64)
                throw new InvalidOperationException("Chess scene references did not survive saving and reloading.");
            Debug.Log("CHESS_SCENE_BAKED " + app.GetComponentsInChildren<Transform>(true).Length + " scene GameObjects, including inactive panels and effect templates.");
        }

        private static void ConfigureInput(InputSystemUIInputModule module)
        {
            const string path = "Packages/com.unity.inputsystem/InputSystem/Runtime/Plugins/PlayerInput/DefaultInputActions.inputactions";
            InputActionAsset asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
            if (asset == null) throw new InvalidOperationException("The installed Input System default UI actions are missing.");
            InputActionReference[] references = AssetDatabase.LoadAllAssetsAtPath(path).OfType<InputActionReference>().ToArray();
            InputActionReference Reference(string name)
            {
                InputAction action = asset.FindAction("UI/" + name, true);
                return references.First(reference => reference.action != null && reference.action.id == action.id);
            }
            module.actionsAsset = asset;
            module.point = Reference("Point"); module.leftClick = Reference("Click"); module.rightClick = Reference("RightClick");
            module.middleClick = Reference("MiddleClick"); module.scrollWheel = Reference("ScrollWheel");
            module.move = Reference("Navigate"); module.submit = Reference("Submit"); module.cancel = Reference("Cancel");
            module.trackedDevicePosition = Reference("TrackedDevicePosition"); module.trackedDeviceOrientation = Reference("TrackedDeviceOrientation");
            EditorUtility.SetDirty(module);
        }
    }
}
