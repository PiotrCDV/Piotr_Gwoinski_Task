using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.IO;
using System.Text;

public class ProjectValidator : EditorWindow
{
    private static StringBuilder _reportBuilder;

    [MenuItem("Tools/Validation/Full Project Validation")]
    public static void RunFullValidation()
    {
        // Prevent data loss by asking the user to save changes before switching scenes
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.Log("<color=yellow>Validation cancelled by user.</color>");
            return;
        }

        _reportBuilder = new StringBuilder();
        string folderPath = "Assets/Investments/Rolnicza21";
        string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { folderPath });

        if (sceneGuids.Length == 0)
        {
            EditorUtility.DisplayDialog("Error", "No scenes found in " + folderPath, "OK");
            return;
        }

        AddReportHeader();

        foreach (var guid in sceneGuids)
        {
            ValidateScene(guid);
        }

        SaveAndNotify();
    }

    private static void ValidateScene(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        Scene scene = EditorSceneManager.OpenScene(path);

        string sceneType = path.Contains("Apartments") ? "[APARTMENT]" : "[MAIN SCENE]";

        _reportBuilder.AppendLine($"{sceneType} {scene.name}");
        _reportBuilder.AppendLine(new string('-', 60));

        string sceneIssues = RunHierarchyValidation(scene);

        if (string.IsNullOrEmpty(sceneIssues))
            _reportBuilder.AppendLine("  Status: OK");
        else
        {
            _reportBuilder.AppendLine("  Status: ISSUES DETECTED");
            _reportBuilder.Append(sceneIssues);
        }

        _reportBuilder.AppendLine(new string('-', 60) + "\n");
    }

    // Core validation loop. Iterates through the entire hierarchy.
    private static string RunHierarchyValidation(Scene scene)
    {
        StringBuilder sceneLog = new StringBuilder();
        GameObject[] rootObjects = scene.GetRootGameObjects();

        int cameraCount = 0;
        int directionalLightCount = 0;
        int audioListenerCount = 0;

        foreach (GameObject root in rootObjects)
        {
            Transform[] allInHierarchy = root.GetComponentsInChildren<Transform>(true);

            foreach (Transform t in allInHierarchy)
            {
                GameObject go = t.gameObject;

                if (go.GetComponent<Camera>() != null) cameraCount++;
                if (go.GetComponent<AudioListener>() != null) audioListenerCount++;
                Light l = go.GetComponent<Light>();
                if (l != null && l.type == LightType.Directional) directionalLightCount++;

                CheckMissingPrefab(go, sceneLog);
                CheckScale(t, sceneLog);
                CheckMaterialsAndShaders(go, sceneLog);
                CheckMissingScripts(go, sceneLog);
                CheckArchitecture(go, sceneLog);
                CheckMeshes(go, sceneLog);
            }
        }

        if (audioListenerCount > 1) sceneLog.AppendLine($"    - [Critical]: Found {audioListenerCount} AudioListeners!");
        if (cameraCount > 1) sceneLog.AppendLine($"    - [Optimization]: Found {cameraCount} cameras.");
        if (directionalLightCount > 1) sceneLog.AppendLine($"    - [Optimization]: Found {directionalLightCount} Directional Lights.");

        return sceneLog.ToString();
    }

    // Validation modules

    private static void CheckMeshes(GameObject go, StringBuilder log)
    {
        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer == null) return;

        if (renderer is MeshRenderer)
        {
            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf == null)
                log.AppendLine($"    - [Geometry]: '{go.name}' missing MeshFilter!");
            else if (mf.sharedMesh == null)
                log.AppendLine($"    - [Geometry]: Missing sharedMesh in '{go.name}'");
        }
        else if (renderer is SkinnedMeshRenderer smr)
        {
            if (smr.sharedMesh == null)
                log.AppendLine($"    - [Geometry]: Missing sharedMesh in SkinnedMeshRenderer on '{go.name}'");
        }
    }

    private static void CheckMissingPrefab(GameObject go, StringBuilder log)
    {
        if (PrefabUtility.IsPrefabAssetMissing(go))
            log.AppendLine($"    - [Missing Prefab]: {go.name}");
    }

    private static void CheckScale(Transform t, StringBuilder log)
    {
        Vector3 s = t.localScale;
        if (s.x < 0 || s.y < 0 || s.z < 0)
            log.AppendLine($"    - [Scale]: Negative scale in '{t.name}' ({s})");
    }

    private static void CheckMaterialsAndShaders(GameObject go, StringBuilder log)
    {
        Renderer r = go.GetComponent<Renderer>();
        if (r == null) return;

        foreach (var m in r.sharedMaterials)
        {
            if (m == null) log.AppendLine($"    - [Graphics]: Missing material in '{go.name}'");
            else if (m.shader.name.Contains("InternalErrorShader"))
                log.AppendLine($"    - [Graphics]: Pink shader detected in '{go.name}'");
        }
    }

    private static void CheckMissingScripts(GameObject go, StringBuilder log)
    {
        int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
        if (count > 0) log.AppendLine($"    - [Critical]: Missing Scripts ({count}) in '{go.name}'");
    }

    private static void CheckArchitecture(GameObject go, StringBuilder log)

    {
        // Fix Strategy: Manual - Recommended to fix in source prefab
        if (go.name == "EventSystem" && go.transform.parent != null)
            log.AppendLine($"    - [Architecture]: EventSystem should be at root, not a child of '{go.transform.parent.name}'");
    }


    private static void AddReportHeader()
    {
        _reportBuilder.AppendLine($"TECHNICAL PROJECT REPORT | Generated: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
    }

    private static void SaveAndNotify()
    {
        string fileName = "Technical_Report.txt";
        string reportPath = Application.dataPath + "/" + fileName;

        File.WriteAllText(reportPath, _reportBuilder.ToString());
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "Validation Finished",
            $"Report generated: {fileName}\nLocation: Assets folder",
            "OK"
        );
    }
}