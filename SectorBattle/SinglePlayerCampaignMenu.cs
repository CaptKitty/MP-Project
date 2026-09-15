using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectX.SectorBattle
{
    /// <summary>Populates the authored SinglePlayerScene campaign/scenario templates.</summary>
    public sealed class SinglePlayerCampaignMenu : MonoBehaviour
    {
        private const string CampaignResourcePath = "FactionArmyTemplates/ScenarioCampaigns";
        private readonly List<GameObject> generatedCampaigns = new List<GameObject>();
        private Transform campaignPrototype;

        private void Start()
        {
            Transform menu = transform.Find("Menu");
            campaignPrototype = menu != null ? menu.Find("CampaignTemplate") : null;
            if (campaignPrototype == null)
            {
                Debug.LogError("SinglePlayerCampaignMenu: Menu/CampaignTemplate was not found.");
                return;
            }
            Rebuild();
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Space) ||
                !(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))) return;

            ResetAllCampaignProgress();
        }

        private void ResetAllCampaignProgress()
        {
            SectorBattleCampaign[] campaigns = Resources.LoadAll<SectorBattleCampaign>(CampaignResourcePath);
            for (int i = 0; i < campaigns.Length; i++)
                if (campaigns[i] != null) campaigns[i].ResetProgress();

            Rebuild();
            Debug.Log("Single-player sector campaign progress reset.");
        }

        public void Rebuild()
        {
            for (int i = 0; i < generatedCampaigns.Count; i++)
                if (generatedCampaigns[i] != null) Destroy(generatedCampaigns[i]);
            generatedCampaigns.Clear();

            SectorBattleCampaign[] campaigns = Resources.LoadAll<SectorBattleCampaign>(CampaignResourcePath)
                .Where(item => item != null).OrderBy(item => item.DisplayName).ThenBy(item => item.name).ToArray();
            RectTransform prototypeRect = campaignPrototype.GetComponent<RectTransform>();
            Vector2 origin = prototypeRect != null ? prototypeRect.anchoredPosition : Vector2.zero;
            campaignPrototype.gameObject.SetActive(false);
            for (int i = 0; i < campaigns.Length; i++) CreateCampaignColumn(campaigns[i], i, origin);
            if (campaigns.Length == 0)
                Debug.LogWarning("SinglePlayerCampaignMenu: no SectorBattleCampaign assets were found under Resources/" + CampaignResourcePath + ".");
        }

        private void CreateCampaignColumn(SectorBattleCampaign campaign, int campaignIndex, Vector2 origin)
        {
            GameObject column = Instantiate(campaignPrototype.gameObject, campaignPrototype.parent, false);
            column.name = "Campaign - " + campaign.DisplayName; column.SetActive(true);
            RectTransform columnRect = column.GetComponent<RectTransform>();
            if (columnRect != null) columnRect.anchoredPosition = origin + new Vector2(campaignIndex * 260f, 0f);
            generatedCampaigns.Add(column);

            Transform campaignNameObject = FindDescendant(column.transform, "CampaignName");
            Text campaignNameText = campaignNameObject != null ? campaignNameObject.GetComponent<Text>() : null;
            if (campaignNameText != null)
                campaignNameText.text = campaignNameText.text.Contains("<CampaignName>")
                    ? campaignNameText.text.Replace("<CampaignName>", campaign.DisplayName)
                    : campaign.DisplayName;
            else Debug.LogWarning("SinglePlayerCampaignMenu: CampaignName text was not found inside CampaignTemplate.");

            Transform scenarioPrototype = FindDescendant(column.transform, "SelectScenarioTemplate");
            if (scenarioPrototype == null)
            {
                Debug.LogError("SinglePlayerCampaignMenu: SelectScenarioTemplate was not found inside CampaignTemplate.");
                return;
            }
            scenarioPrototype.gameObject.SetActive(false);
            if (campaign.scenarios == null) return;
            for (int i = 0; i < campaign.scenarios.Count; i++)
            {
                SectorBattleScenario scenario = campaign.scenarios[i];
                if (scenario == null) continue;
                int scenarioIndex = i;
                string label = ScenarioLabel(campaign, scenario, scenarioIndex);
                bool unlocked = campaign.IsUnlocked(scenarioIndex);
                CreateEntry(scenarioPrototype, label, new Vector2(0f, -scenarioIndex * 110f),
                    unlocked ? (UnityEngine.Events.UnityAction)(() => LaunchScenario(campaign, scenario, scenarioIndex)) : null);
            }
        }

        private static void CreateEntry(Transform prototype, string label, Vector2 position,
            UnityEngine.Events.UnityAction action)
        {
            GameObject entry = Instantiate(prototype.gameObject, prototype.parent, false);
            entry.name = "Scenario - " + label; entry.SetActive(true);
            RectTransform rect = entry.GetComponent<RectTransform>(); if (rect != null) rect.anchoredPosition = position;
            Text text = entry.GetComponentsInChildren<Text>(true).FirstOrDefault(item => item.name == "NameOfScenario") ??
                entry.GetComponentInChildren<Text>(true);
            if (text != null) text.text = label;
            Button button = entry.GetComponent<Button>();
            if (button == null) return;
            button.onClick.RemoveAllListeners(); button.interactable = action != null;
            if (action != null) button.onClick.AddListener(action);
        }

        private void LaunchScenario(SectorBattleCampaign campaign, SectorBattleScenario scenario, int scenarioIndex)
        {
            if (campaign == null || !campaign.IsUnlocked(scenarioIndex))
            {
                Debug.LogWarning("Cannot launch a locked sector campaign scenario.");
                return;
            }
            if (scenario == null || !scenario.IsPlayable)
            {
                Debug.LogWarning("Cannot launch incomplete sector scenario " + (scenario != null ? scenario.name : "null") + ".");
                return;
            }
            SectorBattleSimulation simulation;
            try { simulation = SectorCustomBattleFactory.PrepareScenario(scenario); }
            catch (Exception exception) { Debug.LogException(exception); return; }
            simulation.StartBattle();
            StartCoroutine(RegisterAndWatch(campaign, scenario, scenarioIndex, simulation));
        }

        private IEnumerator RegisterAndWatch(SectorBattleCampaign campaign, SectorBattleScenario scenario,
            int scenarioIndex, SectorBattleSimulation simulation)
        {
            while (SectorBattleCampaignManager.Instance == null || SectorBattlePresentation.Instance == null) yield return null;
            FactionArmyTemplate a = scenario.teamA, b = scenario.teamB;
            SectorCampaignBattle battle = SectorBattleCampaignManager.Instance.RegisterCustomBattle(simulation,
                campaign.ProgressId + "-" + scenario.ProgressId + "-" + DateTime.UtcNow.Ticks,
                FactionName(a, "Team A"), FactionName(b, "Team B"), a != null ? a.faction : null, b != null ? b.faction : null);
            if (battle == null) yield break;
            SectorBattlePresentation.Instance.OpenViewer(battle);
            while (!simulation.IsResolved) yield return null;
            int winner = simulation.WinningSide;
            bool playerWon = winner == 0 && scenario.teamAPlayerControlled || winner == 1 && scenario.teamBPlayerControlled;
            if (playerWon) campaign.MarkBeaten(scenarioIndex);
            Rebuild();
        }

        private static string ScenarioLabel(SectorBattleCampaign campaign, SectorBattleScenario scenario, int index) =>
            scenario.DisplayName + (campaign.IsBeaten(index) ? "  [BEATEN]" : string.Empty);

        private static string FactionName(FactionArmyTemplate template, string fallback)
        {
            if (template == null) return fallback;
            if (template.faction != null) return template.faction.name;
            return string.IsNullOrWhiteSpace(template.factionName) ? fallback : template.factionName;
        }

        private static Transform FindDescendant(Transform root, string objectName)
        {
            Transform[] descendants = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < descendants.Length; i++) if (descendants[i].name == objectName) return descendants[i];
            return null;
        }
    }
}
