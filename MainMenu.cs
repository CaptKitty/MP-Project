using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    public GameObject Canvas1, Canvas2, ButtonA, ButtonB, Main, Multi;
    private void Start()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene != "ScenarioScene" && scene != "SinglePlayerScene") return;
        if (ProjectX.SectorBattle.SectorBattleCampaignManager.Instance == null)
            gameObject.AddComponent<ProjectX.SectorBattle.SectorBattleCampaignManager>();
        if (scene == "ScenarioScene" && GetComponent<ProjectX.SectorBattle.ScenarioBattleDesigner>() == null)
            gameObject.AddComponent<ProjectX.SectorBattle.ScenarioBattleDesigner>();
        if (scene == "SinglePlayerScene" && GetComponent<ProjectX.SectorBattle.SinglePlayerCampaignMenu>() == null)
            gameObject.AddComponent<ProjectX.SectorBattle.SinglePlayerCampaignMenu>();
    }
    public void JoinHost()
    {
        Canvas1.SetActive(false);
        Canvas2.SetActive(true);
        ButtonA.SetActive(true);
        //SceneManager.LoadScene("SampleScene");
    }
    public void JoinClient()
    {
        Canvas1.SetActive(false);
        Canvas2.SetActive(true);
        ButtonB.SetActive(true);
        //SceneManager.LoadScene("SampleScene");
    }
    public void SelectMulti()
    {
        Main.SetActive(false);
        Multi.SetActive(true);
    }
    public void StartCustomSectorBattle()
    {
        var manager = ProjectX.SectorBattle.SectorBattleCampaignManager.Instance;
        if (manager != null && manager.CustomBattleLauncher != null)
        {
            manager.CustomBattleLauncher.Show();
            return;
        }

        ProjectX.SectorBattle.SectorCustomBattleLaunchRequest.Request();
        new GameObject("Menu Sector Battles")
            .AddComponent<ProjectX.SectorBattle.SectorBattleCampaignManager>();
    }
    public void OpenScenarioScene()
    {
        SceneManager.LoadScene("ScenarioScene");
    }
    public void OpenSinglePlayerScene()
    {
        SceneManager.LoadScene("SinglePlayerScene");
    }
    public void OpenMultiplayerScene()
    {
        SceneManager.LoadScene("MultiplayerScene");
    }
    public void ReturnToMainMenu()
    {
        SceneManager.LoadScene("MenuScene");
    }
    public void ChangePick(int whichone)
    {
        for (int i = 0; i < 7; i++)
        {
            string a = transform.GetChild(1).GetChild(i).GetChild(0).GetComponent<Text>().text;
            a = a.Replace("\n(Current)", "");
            a = a.Replace("\n(Default)", "");
            transform.GetChild(1).GetChild(i).GetChild(0).GetComponent<Text>().text = a;
            transform.GetChild(1).GetChild(i).GetChild(1).gameObject.SetActive(false);
        }
        transform.GetChild(1).GetChild(whichone).GetChild(0).GetComponent<Text>().text += "\n(Current)";
        transform.GetChild(1).GetChild(whichone).GetChild(1).gameObject.SetActive(true);
    }
    public void ChangeEnemy(int whichone)
    {
        for (int i = 0; i < 5; i++)
        {
            string a = transform.GetChild(2).GetChild(i).GetChild(0).GetComponent<Text>().text;
            a = a.Replace("\n(Current)", "");
            a = a.Replace("\n(Default)", "");
            transform.GetChild(2).GetChild(i).GetChild(0).GetComponent<Text>().text = a;
        }
        transform.GetChild(2).GetChild(whichone).GetChild(0).GetComponent<Text>().text += "\n(Current)";
    }
    public void SetDifficulty(int whichone)
    {
        for (int i = 5; i < 8; i++)
        {
            string a = transform.GetChild(1).GetChild(i).GetChild(0).GetComponent<Text>().text;
            a = a.Replace("\n(Current)", "");
            a = a.Replace("\n(Default)", "");
            transform.GetChild(1).GetChild(i).GetChild(0).GetComponent<Text>().text = a;
        }
        SessionManager.Instance.CampaignLevel = whichone;
        transform.GetChild(1).GetChild(whichone+4).GetChild(0).GetComponent<Text>().text += "\n(Current)";
    }
}
