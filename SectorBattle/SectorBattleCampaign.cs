using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectX.SectorBattle
{
    [CreateAssetMenu(fileName = "SectorBattleCampaign", menuName = "Combat/Sector Battle Campaign")]
    public sealed class SectorBattleCampaign : ScriptableObject
    {
        [Tooltip("Stable identifier used for saved progress. Keep this unchanged after releasing the campaign.")]
        public string campaignId = "sector-campaign";
        public string campaignName = "Sector Battle Campaign";
        public List<SectorBattleScenario> scenarios = new List<SectorBattleScenario>();

        public string DisplayName => string.IsNullOrWhiteSpace(campaignName) ? name : campaignName;
        public string ProgressId => string.IsNullOrWhiteSpace(campaignId) ? name : campaignId.Trim();
        public int ScenarioCount => scenarios != null ? scenarios.Count : 0;

        public bool IsBeaten(SectorBattleScenario scenario)
        {
            int index = scenarios != null ? scenarios.IndexOf(scenario) : -1;
            return index >= 0 && PlayerPrefs.GetInt(ProgressKey(scenario, index), 0) != 0;
        }

        public bool IsBeaten(int scenarioIndex)
        {
            SectorBattleScenario scenario = ScenarioAt(scenarioIndex);
            return scenario != null && PlayerPrefs.GetInt(ProgressKey(scenario, scenarioIndex), 0) != 0;
        }

        public void MarkBeaten(SectorBattleScenario scenario, bool beaten = true)
        {
            int index = scenarios != null ? scenarios.IndexOf(scenario) : -1;
            if (index < 0 || scenario == null) return;
            SetBeaten(scenario, index, beaten);
        }

        public void MarkBeaten(int scenarioIndex, bool beaten = true)
        {
            SectorBattleScenario scenario = ScenarioAt(scenarioIndex);
            if (scenario != null) SetBeaten(scenario, scenarioIndex, beaten);
        }

        public int BeatenCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < ScenarioCount; i++) if (IsBeaten(i)) count++;
                return count;
            }
        }

        public bool IsComplete => ScenarioCount > 0 && BeatenCount == ScenarioCount;

        /// <summary>
        /// Completed scenarios may always be replayed. Of the remaining scenarios, only the
        /// first valid unbeaten scenario is unlocked so campaign progress remains sequential.
        /// </summary>
        public bool IsUnlocked(int scenarioIndex)
        {
            SectorBattleScenario scenario = ScenarioAt(scenarioIndex);
            if (scenario == null) return false;
            if (IsBeaten(scenarioIndex)) return true;

            for (int i = 0; i < scenarioIndex; i++)
            {
                if (ScenarioAt(i) != null && !IsBeaten(i)) return false;
            }
            return true;
        }

        public SectorBattleScenario NextUnbeatenScenario
        {
            get
            {
                for (int i = 0; i < ScenarioCount; i++)
                    if (scenarios[i] != null && !IsBeaten(i)) return scenarios[i];
                return null;
            }
        }

        public void ResetProgress()
        {
            for (int i = 0; i < ScenarioCount; i++)
            {
                SectorBattleScenario scenario = scenarios[i];
                if (scenario != null) PlayerPrefs.DeleteKey(ProgressKey(scenario, i));
            }
            PlayerPrefs.Save();
        }

        private void SetBeaten(SectorBattleScenario scenario, int index, bool beaten)
        {
            PlayerPrefs.SetInt(ProgressKey(scenario, index), beaten ? 1 : 0);
            PlayerPrefs.Save();
        }

        private SectorBattleScenario ScenarioAt(int index) => scenarios != null && index >= 0 && index < scenarios.Count
            ? scenarios[index] : null;

        private string ProgressKey(SectorBattleScenario scenario, int index)
        {
            string stableCampaignId = ProgressId;
            string stableScenarioId = scenario != null ? scenario.ProgressId : "missing";
            return "ProjectX.SectorCampaign." + Escape(stableCampaignId) + "." + Escape(stableScenarioId) + "." + index + ".Beaten";
        }

        private static string Escape(string value) => Uri.EscapeDataString(string.IsNullOrEmpty(value) ? "unnamed" : value);
    }
}
