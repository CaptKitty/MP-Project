using System.Reflection;
using ProjectX.SectorBattle;
using UnityEditor;
using UnityEngine;

internal static class SectorCommandCardPrefabGenerator
{
    internal const string PrefabPath = "Assets/Prefabs/SectorCommandGroupCard.prefab";
    private const string RegistryPath = "Assets/Resources/SectorBattlePresentationAsset.asset";

    [InitializeOnLoadMethod]
    private static void GenerateAfterCompilation() => EditorApplication.delayCall += GenerateIfMissing;

    public static void GenerateForCommandLine() => GenerateIfMissing();

    [MenuItem("Project X/Sector Battle/Regenerate Command Group Card Prefab")]
    private static void Regenerate()
    {
        AssetDatabase.DeleteAsset(PrefabPath);
        GenerateIfMissing();
    }

    private static void GenerateIfMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            GeneratePrefab();
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
        if (prefab == null) return;
        SectorBattlePresentationAsset registry = AssetDatabase.LoadAssetAtPath<SectorBattlePresentationAsset>(RegistryPath);
        if (registry == null)
        {
            EditorApplication.delayCall += GenerateIfMissing;
            return;
        }
        if (registry.CommandGroupCardPrefab != prefab)
        {
            registry.CommandGroupCardPrefab = prefab;
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();
        }
    }

    private static void GeneratePrefab()
    {
        GameObject host = new GameObject("Command Group Card Prefab Generator");
        GameObject canvasRoot = null;
        try
        {
            SectorBattleCampaignManager manager = host.AddComponent<SectorBattleCampaignManager>();
            SectorBattlePresentation presentation = host.AddComponent<SectorBattlePresentation>();
            presentation.Initialize(manager);
            FieldInfo canvasField = typeof(SectorBattlePresentation).GetField("canvas", BindingFlags.Instance | BindingFlags.NonPublic);
            Canvas canvas = canvasField?.GetValue(presentation) as Canvas;
            canvasRoot = canvas != null ? canvas.gameObject : null;
            MethodInfo acquire = typeof(SectorBattlePresentation).GetMethod("AcquireCommandCard", BindingFlags.Instance | BindingFlags.NonPublic);
            SectorCommandCardView card = acquire?.Invoke(presentation, new object[] { 0 }) as SectorCommandCardView;
            if (card == null) throw new System.InvalidOperationException("Could not construct the command group card template.");
            card.gameObject.name = "Command Group Card";
            card.GroupId = -1; card.Owner = null;
            PrefabUtility.SaveAsPrefabAsset(card.gameObject, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Generated editable command group card prefab at " + PrefabPath);
        }
        finally
        {
            if (canvasRoot != null) Object.DestroyImmediate(canvasRoot);
            Object.DestroyImmediate(host);
        }
    }
}
