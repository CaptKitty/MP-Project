using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(UnitSaveData))]
public sealed class UnitSaveDataEditor : Editor
{
    private bool showCombatData = true;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        SerializedProperty property = serializedObject.GetIterator();
        bool enterChildren = true;
        while (property.NextVisible(enterChildren))
        {
            enterChildren = false;
            using (new EditorGUI.DisabledScope(property.propertyPath == "m_Script"))
                EditorGUILayout.PropertyField(property, true);

            if (property.propertyPath == "health") DrawCombatData((UnitSaveData)target);
        }
        serializedObject.ApplyModifiedProperties();
    }

    private void DrawCombatData(UnitSaveData unit)
    {
        EditorGUILayout.Space(2f);
        showCombatData = EditorGUILayout.Foldout(showCombatData, "Combat Data", true);
        if (!showCombatData || unit == null) return;

        int health = Mathf.Max(0, unit.health);
        int bodyArmor = unit.Armor != null ? Mathf.Clamp(unit.Armor.armor, 0, 80) : 0;
        int shieldArmor = unit.Shield != null ? Mathf.Clamp(unit.Shield.armor, 0, 100) : 0;
        int frontalArmor = Mathf.Min(90, bodyArmor + shieldArmor);
        int flankArmor = Mathf.Min(90, bodyArmor);
        int frontalHealth = DamageRequired(health, frontalArmor);
        int flankingHealth = DamageRequired(health, flankArmor);
        double flankingVulnerability = flankingHealth > 0 ? (double)frontalHealth / flankingHealth : 0d;
        double armorPiercingVulnerability = health > 0 ? (double)frontalHealth / health : 0d;
        double meleeDamagePerTick = unit.MeleeWeapon != null
            ? (Mathf.Max(0, unit.MeleeWeapon.attack) + Mathf.Max(0, unit.MeleeWeapon.apDamage)) /
                System.Math.Max(.01d, unit.MeleeWeapon.attacktime)
            : 0d;
        double frontalMeleeScore = meleeDamagePerTick * frontalHealth / 50d;

        using (new EditorGUI.IndentLevelScope())
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.IntField(new GUIContent("Effective Health",
                "Frontal non-AP damage required to kill the unit after body and shield armor."), frontalHealth);
            EditorGUILayout.TextField(new GUIContent("Flanking Vulnerability",
                "Frontal effective health divided by flanked effective health. 100% means no additional vulnerability; higher values mean more protection is lost when flanked."),
                (flankingVulnerability * 100d).ToString("0.##") + "%");
            EditorGUILayout.TextField(new GUIContent("Armor Piercing Vulnerability",
                "Frontal effective health divided by base health. 100% means armor adds no durability; higher values show how much frontal protection AP damage can bypass."),
                (armorPiercingVulnerability * 100d).ToString("0.##") + "%");
            EditorGUILayout.DoubleField(new GUIContent("Melee Damage Per Tick",
                "The sum of melee weapon damage and AP damage, divided by its attack time."), meleeDamagePerTick);
            EditorGUILayout.DoubleField(new GUIContent("Frontal Melee Score",
                "Damage dealt during the time the unit can survive incoming frontal non-AP attacks dealing 50 damage per tick."), frontalMeleeScore);
        }
    }

    private static int DamageRequired(int health, int mitigationPercent)
    {
        if (health <= 0) return 0;
        return Mathf.CeilToInt(health * 100f / Mathf.Max(1, 100 - mitigationPercent));
    }
}
