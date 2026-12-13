using Kessler;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildBootstrapScene
{
    [MenuItem("Kessler/Build Bootstrap Scene")]
    public static void Execute()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

                var cam = Camera.main;
        cam.orthographic = true;
        cam.orthographicSize = 7.2f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.02f, 0.05f);

        var gmGo = new GameObject("GameManager");
        gmGo.AddComponent<GameManager>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/SampleScene.unity");
        Debug.Log("Kessler bootstrap scene saved.");
    }
}


