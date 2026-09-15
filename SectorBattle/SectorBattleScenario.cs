using UnityEngine;

namespace ProjectX.SectorBattle
{
    [CreateAssetMenu(fileName = "SectorBattleScenario", menuName = "Combat/Sector Battle Scenario")]
    public sealed class SectorBattleScenario : ScriptableObject
    {
        [Tooltip("Name shown when this scenario is launched or presented.")]
        public string scenarioName = "Sector Battle Scenario";
        [Tooltip("Stable identifier used by campaign progress. Keep this unchanged after releasing a scenario. Blank falls back to the asset name.")]
        public string scenarioId;

        [Header("Armies")]
        public FactionArmyTemplate teamA;
        public FactionArmyTemplate teamB;

        [Header("Battlefield")]
        public SectorBattleMapType mapType = SectorBattleMapType.OpenGrassland;

        [Header("Control")]
        public bool teamAPlayerControlled;
        public bool teamBPlayerControlled;

        [Header("Determinism")]
        [Min(0), Tooltip("A fixed seed makes repeated launches of this scenario reproducible.")]
        public long seed = 1;

        public string DisplayName => string.IsNullOrWhiteSpace(scenarioName) ? name : scenarioName;
        public string ProgressId => string.IsNullOrWhiteSpace(scenarioId) ? name : scenarioId.Trim();
        public bool IsPlayable => teamA != null && teamB != null &&
            teamA.formations != null && teamB.formations != null &&
            teamA.formations.Exists(item => item != null && item.Unit != null && item.Count > 0) &&
            teamB.formations.Exists(item => item != null && item.Unit != null && item.Count > 0);
    }
}
