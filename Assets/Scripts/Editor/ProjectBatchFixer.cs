using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public class ProjectBatchFixer : EditorWindow
{
    private const string FolderPath = "Assets/Investments/Rolnicza21";

    [MenuItem("Tools/Validation/Safe Batch Fix All Scenes")]
    public static void RunBatchFix()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { FolderPath });

        if (sceneGuids.Length == 0)
        {
            Debug.LogWarning($"[BatchFixer] No scenes found in: {FolderPath}");
            return;
        }

        int modifiedScenes = 0;
        foreach (var guid in sceneGuids)
        {
            if (ProcessScene(guid)) modifiedScenes++;
        }

        EditorUtility.DisplayDialog("Batch Fix Complete",
            $"Repairs finished successfully.\nTotal scenes processed: {sceneGuids.Length}\nTotal scenes modified: {modifiedScenes}", "OK");
    }

    private static bool ProcessScene(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        Scene scene = EditorSceneManager.OpenScene(path);
        bool isDirty = false;

        GameObject[] rootObjects = scene.GetRootGameObjects();
        foreach (GameObject root in rootObjects)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (ApplyFixesToGameObject(t.gameObject)) isDirty = true;
            }
        }

        if (isDirty)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"<color=green>[FIXED & SAVED]</color> Scene: {scene.name}");
        }

        return isDirty;
    }

    private static bool ApplyFixesToGameObject(GameObject go)
    {
        bool changed = false;

        if (FixNegativeScale(go.transform)) changed = true;
        if (RemoveBrokenScripts(go)) changed = true;
        if (RecoverPrefabData(go)) changed = true;

        return changed;
    }


    private static bool FixNegativeScale(Transform t)
    {
        Vector3 s = t.localScale;
        if (s.x < 0 || s.y < 0 || s.z < 0)
        {
            t.localScale = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            Debug.Log($"<color=orange>[SCALE]</color> Corrected negative scale for: {t.name}", t.gameObject);
            return true;
        }
        return false;
    }

    private static bool RemoveBrokenScripts(GameObject go)
    {
        int removedCount = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
        if (removedCount > 0)
        {
            Debug.Log($"<color=orange>[SCRIPTS]</color> Removed {removedCount} missing scripts from: {go.name}", go);
            return true;
        }
        return false;
    }

    private static bool RecoverPrefabData(GameObject go)
    {
        // Only attempts to revert overrides if the object is linked to a valid prefab
        if (!PrefabUtility.IsPartOfPrefabInstance(go)) return false;

        bool changed = false;

        // 1. Recover MeshFilter if the sharedMesh is null
        MeshFilter mf = go.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh == null)
        {
            PrefabUtility.RevertObjectOverride(mf, InteractionMode.AutomatedAction);
            if (mf.sharedMesh != null)
            {
                Debug.Log($"<color=cyan>[PREFAB RECOVERY]</color> Restored missing Mesh for: {go.name}", go);
                changed = true;
            }
        }

        // 2. Recover Materials if the array is empty or contains nulls
        Renderer ren = go.GetComponent<Renderer>();
        if (ren != null)
        {
            bool needsFix = ren.sharedMaterials.Length == 0 || System.Array.Exists(ren.sharedMaterials, m => m == null);
            if (needsFix)
            {
                PrefabUtility.RevertObjectOverride(ren, InteractionMode.AutomatedAction);
                if (ren.sharedMaterials.Length > 0)
                {
                    Debug.Log($"<color=cyan>[PREFAB RECOVERY]</color> Restored materials for: {go.name}", go);
                    changed = true;
                }
            }
        }

        return changed;
    }
}