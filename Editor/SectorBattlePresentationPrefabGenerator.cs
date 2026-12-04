using System.Reflection;
using ProjectX.SectorBattle;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-time migration helper. It captures the existing code-built sector battle UI as a real
/// prefab so its visual layout can subsequently be maintained in the Unity inspector.
/// </summary>
internal static class SectorBattlePresentationPrefabGenerator
{
    internal const string PrefabPath = "Assets/Prefabs/SectorBattlePresentation.prefab";
    private const string LegacyPrefabPath = "Assets/Resources/Prefabs/SectorBattlePresentation.prefab";
    private const string RegistryPath = "Assets/Resources/SectorBattlePresentationAsset.asset";

    [InitializeOnLoadMethod]
    private static void GenerateAfterCompilation()
    {
        EditorApplication.delayCall += GenerateIfMissing;
    }

    [MenuItem("Project X/Sector Battle/Regenerate Presentation Prefab")]
    private static void Regenerate()
    {
        AssetDatabase.DeleteAsset(PrefabPath);
        GenerateIfMissing();
    }

    private static void GenerateIfMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        PrepareAssetLocations();
        if (PrefabHasMissingScripts())
        {
            Debug.LogWarning("Regenerating SectorBattlePresentation because its helper scripts were not serializable.");
            AssetDatabase.DeleteAsset(PrefabPath);
            SessionState.EraseBool("ProjectX.SectorBattlePresentationPrefabValidated");
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            EnsureRegistry();
            ValidateBindingOnce();
            return;
        }

        GameObject host = new GameObject("Sector Battle Prefab Generator");
        SectorBattleCampaignManager manager = host.AddComponent<SectorBattleCampaignManager>();
        SectorBattlePresentation presentation = host.AddComponent<SectorBattlePresentation>();
        GameObject canvasRoot = null;
        try
        {
            presentation.Initialize(manager);
            InvokeIfMissing(presentation, "Sector Battles", "CreateAccessButton");
            InvokeIfMissing(presentation, "Custom Sector Battle", "CreateDemoButton");

            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Canvas candidate in canvases)
                if (candidate.name == "Sector Battle Presentation") { canvasRoot = candidate.gameObject; break; }

            if (canvasRoot == null)
                throw new System.InvalidOperationException("The sector battle presentation canvas was not created.");

            PrefabUtility.SaveAsPrefabAsset(canvasRoot, PrefabPath);
            EnsureRegistry();
            AssetDatabase.SaveAssets();
            Debug.Log("Generated editable sector battle presentation prefab at " + PrefabPath);
        }
        finally
        {
            if (canvasRoot != null) Object.DestroyImmediate(canvasRoot);
            Object.DestroyImmediate(host);
        }
    }

    private static bool PrefabHasMissingScripts()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) return false;
        Transform[] children = prefab.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(children[i].gameObject) > 0) return true;
        return false;
    }

    private static void PrepareAssetLocations()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null &&
            AssetDatabase.LoadAssetAtPath<GameObject>(LegacyPrefabPath) != null)
        {
            string error = AssetDatabase.MoveAsset(LegacyPrefabPath, PrefabPath);
            if (!string.IsNullOrEmpty(error)) throw new System.InvalidOperationException(error);
        }
    }

    private static void EnsureRegistry()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) return;
        SectorBattlePresentationAsset registry = AssetDatabase.LoadAssetAtPath<SectorBattlePresentationAsset>(RegistryPath);
        if (registry == null)
        {
            // Replace registries created before the type was moved into its correctly
            // named source file; Unity imports those legacy assets with a missing script.
            if (AssetDatabase.LoadMainAssetAtPath(RegistryPath) != null)
                AssetDatabase.DeleteAsset(RegistryPath);
            registry = ScriptableObject.CreateInstance<SectorBattlePresentationAsset>();
            AssetDatabase.CreateAsset(registry, RegistryPath);
        }
        if (registry.Prefab == prefab) return;
        registry.Prefab = prefab;
        EditorUtility.SetDirty(registry);
        AssetDatabase.SaveAssets();
    }

    private static void ValidateBindingOnce()
    {
        const string validationKey = "ProjectX.SectorBattlePresentationPrefabValidated";
        if (SessionState.GetBool(validationKey, false)) return;
        GameObject host = new GameObject("Sector Battle Prefab Validator");
        GameObject instance = null;
        try
        {
            SectorBattleCampaignManager manager = host.AddComponent<SectorBattleCampaignManager>();
            SectorBattlePresentation presentation = host.AddComponent<SectorBattlePresentation>();
            presentation.Initialize(manager);
            FieldInfo canvasField = typeof(SectorBattlePresentation).GetField("canvas", BindingFlags.Instance | BindingFlags.NonPublic);
            Canvas canvas = canvasField?.GetValue(presentation) as Canvas;
            instance = canvas != null ? canvas.gameObject : null;
            if (instance == null) throw new System.InvalidOperationException("Prefab binding did not create a canvas.");
            SessionState.SetBool(validationKey, true);
            Debug.Log("Validated editable SectorBattlePresentation prefab bindings.");
        }
        finally
        {
            if (instance != null) Object.DestroyImmediate(instance);
            Object.DestroyImmediate(host);
        }
    }

    private static void InvokeIfMissing(SectorBattlePresentation presentation, string objectName, string methodName)
    {
        GameObject[] objects = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (GameObject candidate in objects) if (candidate.name == objectName) return;
        MethodInfo method = typeof(SectorBattlePresentation).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        method?.Invoke(presentation, null);
    }
}
