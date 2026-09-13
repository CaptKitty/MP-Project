using UnityEditor;
using ProjectX.SectorBattle;

[CustomEditor(typeof(FactionArmyTemplate))]
[CanEditMultipleObjects]
public sealed class FactionArmyTemplateEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(true))
        {
            if (targets.Length == 1)
            {
                FactionArmyTemplate template = (FactionArmyTemplate)target;
                EditorGUILayout.LongField("Total Formation Cost", template.TotalFormationCost);
            }
            else
            {
                EditorGUILayout.TextField("Total Formation Cost", "Select one template to view");
            }
        }
    }
}
