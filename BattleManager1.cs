using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Tilemaps;
using UnityEngine.SceneManagement;

using Unity.Netcode;
using UnityEngine;
using Unity.Services.Authentication;

public class BattleManager1 : BattleManager
{
    public static BattleManager1 Instance;
    private bool FightIsOn = false;
    public int FriendlyCounter = 0;
    public string Faction = "Royal";
    public bool AIPlayer = false;
    public bool Starter = true;
    public GameObject a,b;

    public Faction Playerfaction;

    public Brain brainy;

    public delegate void DoSomething();
    public static event DoSomething OnVictory;


    public override void Awake()
    {
        Instance = this;
        // Reserves = SessionManager.Instance.HostFaction.GrabIncome();
        Reserves = FieldArmyHolder.PlayerFieldArmy.fieldArmy.ArmySupply;
        texty.text = Reserves.ToString();
        foreach (Vector3Int position in ownermap.cellBounds.allPositionsWithin)
        {
            dicty.Add(position, null);
        }
    }
    public void Start()
    {
        // SessionManager.Instance.ClientFaction.BarracksLevel = SessionManager.Instance.CampaignLevel;
        // SessionManager.Instance.ClientFaction.Set();

        brainy = new Brain();
        brainy.resources = 200 + (SessionManager.Instance.CampaignLevel * 150);
        if (SessionManager.Instance.savedFieldArmy != null)
        {
            brainy.resources = SessionManager.Instance.savedFieldArmy.ArmySupply;
        }
        brainy.resources = 5000;
        //Debug.LogError(brainy.resources);

        brainy.Startie();

        TerrainTime();
    }
    public void SpawnArmy()
    {
        List<SpawnBait> _ClientArmy = new List<SpawnBait>();
        foreach (var unit in SessionManager.Instance.ClientArmy)
        {
            _ClientArmy.Add(unit);
        }
        //_ClientArmy.Clear();


        _ClientArmy = GenerateAIArmy();

        for (int i = 0; i < _ClientArmy.Count; i++)
        {
            var unit = _ClientArmy[i];
            foreach (var RPC in TestRelay.Instance.PlayerObjects)
            {
                RPC.GetComponent<RpcTest>().Spawn(unit.target, unit.name, unit.AIorNot, unit.name + "" + i.ToString(), unit.ClientOrHost);
            }
        }
    }

    public List<SpawnBait> GenerateAIArmy()
    {
        List<SpawnBait> clientarmies = new List<SpawnBait>();
        return clientarmies;

        Vector3Int Corespot = new Vector3Int(4, -9, 0);
        List<GameObject> units = new List<GameObject>();
        List<UnitSaveData> unitsData = new List<UnitSaveData>();
        SessionManager.Instance.ClientFaction.BarracksLevel = 3;
        SessionManager.Instance.ClientFaction.Set();
        foreach (var item in SessionManager.Instance.ClientFaction.UnitList)
        {
            units.Add(item);
        }
        foreach (var item in SessionManager.Instance.ClientFaction.UnitDataList)
        {
            unitsData.Add(item);
        }

        int resources = 10 + 500 + 100 * SessionManager.Instance.Escalation;

        for (int i = 0; i < 10; i++)
        {
            Debug.LogError(resources.ToString());
            foreach (var item in units)
            {
                if (item.GetComponent<CritterHolder>().cost.amount <= resources)
                {
                    SpawnBait unit = new SpawnBait();
                    unit.target = new Vector3Int(Corespot.x+i, Corespot.y+i,0);
                    i++;
                    unit.name = item.gameObject.name;
                    unit.AIorNot = false;
                    unit.ClientOrHost = "Client";

                    clientarmies.Add(unit);
                    resources -= item.GetComponent<CritterHolder>().cost.amount;
                }
            }
            resources -= 1;
        }
        return clientarmies;
    }
    
    public void TerrainTime()
    {
        bool hasriver = false;
        int b = Random.Range(50, 100);
        b = b * 2;
        foreach (Vector3Int position in ownermap.cellBounds.allPositionsWithin)
        {
            if (ownermap.GetTile(position) == null)
            {
                continue;
            }
            if (ownermap.GetTile(position).name == "Grassland" || ownermap.GetTile(position).name == "Grassland 1" || ownermap.GetTile(position).name == "Grassland 2")
            {
                int a = Random.Range(0, b);
                //hill
                if (a < 1)// || a == 1)
                {
                    GameObject spawner = Resources.Load<GameObject>("Prefabs/Units/TerrainFeatures/Hill");
                    GameObject trader = Instantiate(spawner, ownermap.transform);
                    trader.transform.position = new Vector3(ownermap.CellToWorld(position).x + 0.0f, ownermap.CellToWorld(position).y + 0.25f, 0);
                    continue;
                }
                //tree
                if (a < 3)
                {
                    GameObject spawner = Resources.Load<GameObject>("Prefabs/Units/TerrainFeatures/Tree");
                    GameObject trader = Instantiate(spawner, ownermap.transform);
                    trader.transform.position = new Vector3(ownermap.CellToWorld(position).x + 0.0f, ownermap.CellToWorld(position).y + 0.25f, 0);
                }
                //brush
                if (a < 10)//|| a == 1)
                {
                    GameObject spawner = Resources.Load<GameObject>("Prefabs/Units/TerrainFeatures/Brush");
                    GameObject trader = Instantiate(spawner, ownermap.transform);
                    trader.transform.position = new Vector3(ownermap.CellToWorld(position).x + 0.0f, ownermap.CellToWorld(position).y + 0.25f, 0);
                    continue;
                }

                // int a = Random.Range(0, 15);
                // if (a == 0)
                // {
                //     foreach (var RPC in TestRelay.Instance.PlayerObjects)
                //     {
                //         RPC.GetComponent<RpcTest>().Spawn(position, "Foliage_Brush");
                //     }
                // }
                // if (a == 1)
                // {
                //     foreach (var RPC in TestRelay.Instance.PlayerObjects)
                //     {
                //         RPC.GetComponent<RpcTest>().Spawn(position, "Foliage_Tree");

                //     }
                // }

            }

        }

    }
    
    public void ResetBattleField(bool ResetSession = false)
    {
        SessionManager.Instance.Escalation += 1;
        if (ResetSession == true)
        {
            SessionManager.Instance.HostArmy.Clear();
            SessionManager.Instance.ClientArmy.Clear();
            SessionManager.Instance.CampaignLevel = 1;
            SessionManager.Instance.Escalation = 1;
        }
        if (TestRelay.Instance.PlayerObjects.Count == 1)
        {
            SessionManager.Instance.LoadCampaign();
        }
        SceneManager.LoadScene("FightScene 1");

    }
    public void StartFight()
    {
        a.SetActive(false);
        b.SetActive(false);
    }
    void Update()
    {
        brainy.Think();
        
        if (Input.GetKeyDown("5"))
        {
            OnVictory?.Invoke();
        }
        if(Starter)
        {
            try
            {
                if (TestRelay.Instance.PlayerObjects.Count == 2)
                {
                    Starter = false;
                    if (RpcTest.Serverchecker.ServerCheck())
                    {
                        a.SetActive(false);
                    }
                    else
                    {
                        b.SetActive(false);
                    }

                    foreach (var RPC in TestRelay.Instance.PlayerObjects)
                    {
                        RPC.GetComponent<RpcTest>().SendFaction();
                    }
                    Playerfaction = SessionManager.Instance.HostFaction;
                    // Reserves = SessionManager.Instance.HostFaction.GrabIncome();
                    Reserves = FieldArmyHolder.PlayerFieldArmy.fieldArmy.ArmySupply;
                    // if(RpcTest.Serverchecker.ServerCheck())
                    // {
                    //     Playerfaction = SessionManager.Instance.HostFaction;
                    // }
                    // else
                    // {
                    //     Playerfaction = SessionManager.Instance.ClientFaction_client;
                    // }
                    // MenuArmyLoader.Instance.LoadFiles();
                    //Starter = false;
                }
                if (TestRelay.Instance.PlayerObjects.Count == 1 && SessionManager.Instance.Campaign == true)
                {
                    Starter = false;
                    a.SetActive(false);
                    RpcTest.Serverchecker.ServerCheck();
                    // foreach (var RPC in TestRelay.Instance.PlayerObjects)
                    // {
                    //     RPC.GetComponent<RpcTest>().SendFaction();
                    // }
                    //Playerfaction = SessionManager.Instance.HostFaction;
                    // Reserves = SessionManager.Instance.HostFaction.GrabIncome();
                    //Reserves = FieldArmyHolder.PlayerFieldArmy.fieldArmy.ArmySupply;
                    // if(RpcTest.Serverchecker.ServerCheck())
                    // {
                    //     Playerfaction = SessionManager.Instance.HostFaction;
                    // }
                    // else
                    // {
                    //     Playerfaction = SessionManager.Instance.ClientFaction_client;
                    // }
                    //MenuArmyLoader.Instance.LoadFiles();
                    //Starter = false;
                }
                Playerfaction = SessionManager.Instance.HostFaction;
                Reserves = FieldArmyHolder.PlayerFieldArmy.fieldArmy.ArmySupply;
                MenuArmyLoader.Instance.LoadFiles();
                Starter = false;
            }
            catch { }
        }
        try
        {
            if (RpcTest.Serverchecker.ServerCheck())
            {
                if (Input.GetKeyDown("escape") && SessionManager.Instance.Campaign == false)
                {
                    if (Input.GetKey("space"))
                    {
                        RpcTest.Serverchecker.ExecuteReset(true);
                        return;
                    }
                    RpcTest.Serverchecker.ExecuteReset(false);
                }
                RpcTest.Serverchecker.UpdateCritters();

                if (Input.GetKeyDown("space"))
                {
                    StartGame();
                    if (FightIsOn)
                    {
                        if (Time.timeScale == 1)
                        {
                            Time.timeScale = 0;
                        }
                        else
                        {
                            Time.timeScale = 1;
                        }
                    }
                }
                
                
                
            }
        }
        catch{}
        
        for (int i = 0; i < 2; i++)
        {
            GameObject a = null;
            foreach (var item in enemylist)
            {
                if(item != null)
                {
                    if(item.GetComponent<CritterHolder>().population < 1)
                    {
                        a = item;
                    }
                }
            }
            if(a != null)
            {
                a.SetActive(false);
                enemylist.Remove(a);
            }
        }

        Vector3Int target = ownermap.WorldToCell(Camera.main.ScreenToWorldPoint(Input.mousePosition));
        target.z = 0;
        if (!ownermap.HasTile(target)) {
            return;
        }
        MousePet.transform.position = new Vector3(ownermap.CellToWorld(target).x + 0.0f, ownermap.CellToWorld(target).y +0.25f, 0);;
        // if (!highlightmap.HasTile(target)) {
        //     return;
        // }
        // foreach (var RPC in TestRelay.Instance.PlayerObjects)
        // {
        //     RPC.GetComponent<RpcTest>().UpdateCritters();
        // }
        
        if(!FightIsOn)
        {
            if (Input.GetMouseButtonDown(1))
            {
                if(SelectedCritter != null)
                {
                    if(dicty[target] == null)
                    {
                        if(RpcTest.Serverchecker.ServerCheck() && ownermap.GetTile(target).name == "Grassland 2")
                        {
                            if(PayForUnit(SelectedCritter))
                            {
                                foreach (var RPC in TestRelay.Instance.PlayerObjects)
                                {
                                    //RPC.GetComponent<RpcTest>().SendFaction();
                                    RPC.GetComponent<RpcTest>().Spawn(target, SelectedCritter);
                                }
                                texty.text = Reserves.ToString();
                            }
                        }
                        // if(!RpcTest.Serverchecker.ServerCheck() && ownermap.GetTile(target).name == "Grassland 1")
                        // {
                        //     if(SelectedCritter.GetComponent<CritterHolder>().cost.amount <= Reserves)
                        //     {
                        //         foreach (var RPC in TestRelay.Instance.PlayerObjects)
                        //         {
                        //             //RPC.GetComponent<RpcTest>().SendFaction();
                        //             RPC.GetComponent<RpcTest>().Spawn(target, SelectedCritter);
                        //         }
                        //         Reserves -= SelectedCritter.GetComponent<CritterHolder>().cost.amount;
                        //         texty.text = Reserves.ToString();
                        //     }
                        // }
                        
                    }
                }

                
                //Spawn(target, SelectedCritter);
                
            }
        }
        else
        {
            int friendlyalive = 0;
            int enemyalive = 0;
            foreach (var item in enemylist)
            {
                if(item.GetComponent<CritterHolder>().IsthisAI && item.activeInHierarchy)
                {
                    friendlyalive++;
                }
                if(!item.GetComponent<CritterHolder>().IsthisAI && item.activeInHierarchy)
                {
                    enemyalive++;
                }
            }
            if(friendlyalive < 1 || enemyalive < 1)
            {
                Debug.Log("battle over");
                if (friendlyalive < 1)
                {
                    //SessionManager.Instance.BattleStatus = "Defeat";
                    Debug.Log("you lost");
                }
                if(enemyalive < 1)
                {
                    Debug.Log("you won");
                    //SessionManager.Instance.BattleStatus = "Victorious";
                    try
                    {
                        SessionManager.Instance.savedProvince.nation = Owners.Instance.CallPlayer();
                        SessionManager.Instance.savedProvince.CreateGarrison();
                    }
                    catch
                    {
                        Debug.Log("No Savedprovince because armybattle");
                    }

                    
                    SessionManager.Instance.CampaignLevel++;
                    SessionManager.Instance.HostFaction.FarmLevel++;
                    FactionUpgrade.Instance.gameObject.SetActive(true);
                }

                foreach (var item in enemylist)
                {
                    if (item.GetComponent<CritterHolder>().IsthisAI && item.activeInHierarchy)
                    {
                        FieldArmyHolder.PlayerFieldArmy.AddTroop(name: item.GetComponent<CritterHolder>().typename);
                    }
                    if (SessionManager.Instance.savedFieldArmy != null)
                    {
                        if (!item.GetComponent<CritterHolder>().IsthisAI && item.activeInHierarchy)
                        {
                            SessionManager.Instance.savedFieldArmy.AddTroop(name: item.GetComponent<CritterHolder>().typename);
                        }
                    }
                }
                if (SessionManager.Instance.savedFieldArmy != null)
                {
                    int z = 0;
                    foreach (var item in SessionManager.Instance.savedFieldArmy.USDReserves)
                    {
                        z += item.amount;
                    }
                    if(z == 0)
                    {
                        if (SessionManager.Instance.savedArmy != null)
                        {
                            Destroy(SessionManager.Instance.savedArmy.gameObject);
                        }
                    }
                }

                SessionManager.Instance.HostArmy.Clear();
                SessionManager.Instance.ClientArmy.Clear();

                SessionManager.Instance.savedArmy = null;
                SessionManager.Instance.savedFieldArmy = null;
                SessionManager.Instance.savedProvince = null;

                Mapshower.Instance.gameObject.SetActive(true);
                Mapshower.Instance.OverheadCamera.gameObject.SetActive(true);
                SceneManager.UnloadScene("FightScene 1");
                return;
            }
        }
        // foreach (Vector3Int position in highlightmap.cellBounds.allPositionsWithin)
        // {
        //     highlightmap.SetTile(position, GeneralManager.Instance.tilea);
        // }
        // foreach(Ability item in SelectedCritter.GetComponent<CritterHolder>().AbilityList)
        // {
        //     if(item.GetType() == typeof(ForageAbility) || item.GetType() == typeof(HarvesterAbility) || item.GetType() == typeof(CutterAbility))
        //     {
        //         //ForageAbility items = (ForageAbility)item;
        //         Vector2Int vector = item.arrayBool.GridSize;
        //         for (int x = -(vector.x-1)/2; x <= (vector.y)/2; x++)
        //         {
        //             for (int y = -(vector.y-1)/2; y <= (vector.y)/2; y++)
        //             {
        //                 if(item.arrayBool.GetCell((x+(vector.x)/2),(y+(vector.y)/2)))
        //                 {
        //                     Vector3Int potatoes = new Vector3Int(target.x + x, (target.y + y), 0);
        //                     if (!highlightmap.HasTile(potatoes))
        //                     {
        //                         continue;
        //                     }
        //                     highlightmap.SetTile(potatoes, GeneralManager.Instance.tileb);
        //                 }
        //             }
        //         }
        //     }
        // }
        // foreach(Ability item in SelectedCritter.GetComponent<CritterHolder>().AbilityList)
        // {
        //     if(item.GetType() == typeof(ForageAbility) || item.GetType() == typeof(HarvesterAbility) || item.GetType() == typeof(CutterAbility))
        //     {
        //         //ForageAbility items = (ForageAbility)item;
        //         Vector2Int vector = item.arrayBool.GridSize;
        //         for (int x = -(vector.x-1)/2; x <= (vector.y)/2; x++)
        //         {
        //             for (int y = -(vector.y-1)/2; y <= (vector.y)/2; y++)
        //             {
        //                 if(item.arrayBool.GetCell((x+(vector.x)/2),(y+(vector.y)/2)))
        //                 {
        //                     Vector3Int potatoes = new Vector3Int(target.x + x, (target.y + y), 0);
        //                     if (!highlightmap.HasTile(potatoes))
        //                     {
        //                         continue;
        //                     }
        //                     if(dicty[potatoes] != null)
        //                     {
        //                         if(dicty[potatoes].GetComponent<CritterHolder>().IsThisViable(item.food))
        //                         {
        //                             highlightmap.SetTile(potatoes, GeneralManager.Instance.tilec);
        //                         }
        //                     }
        //                     // if(GeneralManager.Instance.tiledict[potatoes] != null)
        //                     // {
        //                     //     if(GeneralManager.Instance.tiledict[potatoes].name == item.food)
        //                     //     {
        //                     //         highlightmap.SetTile(potatoes, GeneralManager.Instance.tilec);
        //                     //     }
        //                     // }
        //                 }
        //             }
        //         }
        //     }
        //     highlightmap.SetTile(target, GeneralManager.Instance.tiled);
        // }

    }
    public bool PayForUnit(GameObject SelectCritter)
    {
        //Debug.LogError(SelectCritter.GetComponent<CritterHolder>().name);
        if (FieldArmyHolder.PlayerFieldArmy.fieldArmy.USDReserves.Find(x => x.name == SelectCritter.GetComponent<CritterHolder>().name) != null)
        {
            if (FieldArmyHolder.PlayerFieldArmy.fieldArmy.USDReserves.Find(x => x.name == SelectCritter.GetComponent<CritterHolder>().name).amount > 0)
            {
                if (SelectCritter.GetComponent<CritterHolder>().cost.amount <= Reserves)
                {
                    Reserves -= SelectCritter.GetComponent<CritterHolder>().cost.amount;
                    FieldArmyHolder.PlayerFieldArmy.AddTroop(name: SelectCritter.GetComponent<CritterHolder>().name, amount: -1);
                    MenuArmyLoader.Instance.UpdateSprites();
                    return true;
                }
            }
        }
        // //CanYouPayDoubleForMercs? //No
        // if ((SelectCritter.GetComponent<CritterHolder>().cost.amount * 2) <= Reserves)
        // {
        //     Reserves -= (SelectCritter.GetComponent<CritterHolder>().cost.amount * 2);
        //     return true;
        // }
        return false;
    }
    public void StartGame()
    {
        TerrainExplainer.Instance.Disable();
        foreach (var item in enemylist)
        {
            item.GetComponent<CritterHolder>().AIScript.FindTarget(item.GetComponent<CritterHolder>());
        }

        RpcTest.Serverchecker.StartBattle();

        MousePet.SetActive(false);
        if (!FightIsOn)
        {
            foreach (var item in enemylist)
            {
                if (item == null)
                {
                    continue;
                }
                if (item.GetComponent<CritterMovement>())
                {
                    item.GetComponent<CritterMovement>().online = true;
                }
                if (item.GetComponent<CritterHolder>())
                {
                    item.GetComponent<CritterHolder>().online = true;
                }
            }
            //Debug.LogError("Letsgo");
            FightIsOn = true;
            //ChangeReserves(0);
        }
    }
    public override void ChangeReserves(int testy)
    {
        //Reserves = CityManager.Instance.ResourceList.Find(x => x.name == "Piety").amount;
        //CityManager.Instance.ResourceList.Find(x => x.name == "Manpower").amount -= testy;
        //Rtexty.text = (CityManager.Instance.ResourceList.Find(x => x.name == "Manpower").amount/100) + " Friendly Lances Remaining.";
        //CityManager.Instance.ResourceList.Find(x => x.name == "Manpower").amount -= testy;
        //Rtexty.text = CityManager.Instance.ResourceList.Find(x => x.name == "Manpower") + " Friendly Manpower Remaining.";

        //if(Score > 0 && Reserves <= 0 && FightIsOn == true)
        if (Score > 0 && FriendlyCounter <= 0 && FightIsOn == true)
        {
            Banner.SetActive(true);
            Banner.transform.GetChild(0).GetComponent<Text>().text = "WE ARE OUTMANOUVERED, FALL BACK!";
            //IEnumerator coroutine = Restart();
            //StartCoroutine(coroutine);
        }
    }
    public override void ChangeScore(int testy)
    {
        Score -= testy;
        texty.text = Score + " Enemy Morale Remaining.";
        if(Score <= 0 && FriendlyCounter > 0 && FightIsOn == true)
        {
            Banner.SetActive(true);
            Banner.transform.GetChild(0).GetComponent<Text>().text = "THE COWARDS HAVE BROKEN AND ABANDON THEIR LINES";
            //IEnumerator coroutine = ReturnToCity();
            //StartCoroutine(coroutine);
        }
    }
    // IEnumerator ReturnToCity()
    // {
    //     yield return new WaitForSeconds(3);
    //     GeneralManager.Instance.cam1.gameObject.SetActive(true);
    //     GeneralManager.Instance.cam2.gameObject.SetActive(false);
    //     GeneralManager.Instance.cam3.gameObject.SetActive(true);
        
        

    //     List<GameObject> enemylists = new List<GameObject>();
    //     foreach (var item in enemylist)
    //     {
    //         if(item == null)
    //         {
    //             continue;
    //         }
    //         if(item.GetComponent<CritterHolder>().IsthisAI == false)
    //         {
    //             CityManager.Instance.ResourceList.Find(x => x.name == "Manpower").amount += item.GetComponent<CritterHolder>().cost.amount;
    //         }
    //     }


    //     SceneManager.UnloadScene("FightScene 1");
    // }
    // IEnumerator Restart()
    // {
    //     yield return new WaitForSeconds(3);
    //     SceneManager.LoadScene("SampleScene");
    // }
    public void ChangeFaction(string newfaction)
    {
        Faction = newfaction;
    }
    public void Spawn(Vector3Int target, GameObject spawnee = null, string Faction = "Royal", string name = "null", bool AIorNot = false, string futurename = "null", string ClientOrHost = "Host")
    {
        // try
        // {
            if(dicty[target] == null)
            {
                try
                {
                    //GameObject spawner = Resources.Load<GameObject>("Prefabs/Units/Normies/" + name);

                    GameObject spawner = Resources.Load<GameObject>("Prefabs/Units/Normies/BlankCritterPrefab");
                    
                    GameObject trader = Instantiate(spawner, ownermap.transform);


                    trader.transform.position = new Vector3(ownermap.CellToWorld(target).x + 0.0f, ownermap.CellToWorld(target).y + 0.25f, 0);
                    if (trader.GetComponent<CritterHolder>() != null)
                    {
                        trader.GetComponent<CritterHolder>().spot = target;

                        trader.GetComponent<CritterHolder>().IsthisAI = AIorNot;

                        trader.GetComponent<CritterHolder>().name = futurename;

                        if (ClientOrHost == "Host")
                        {
                            if (RpcTest.Serverchecker.ServerCheck())
                            {
                                trader.GetComponent<TestCritter>().faction = SessionManager.Instance.HostFaction;
                            }
                            else
                            {
                            trader.GetComponent<TestCritter>().faction = SessionManager.Instance.savedFieldArmy.nation.faction; //SessionManager.Instance.ClientFaction; //HostFaction_client;
                                
                            }

                        }
                        else
                        {
                            if (RpcTest.Serverchecker.ServerCheck())
                            {
                                trader.GetComponent<TestCritter>().faction = SessionManager.Instance.savedFieldArmy.nation.faction; //SessionManager.Instance.ClientFaction; //HostFaction_client;
                            }
                            else
                            {
                                trader.GetComponent<TestCritter>().faction = SessionManager.Instance.HostFaction;
                            }
                            //trader.GetComponent<TestCritter>().faction = Playerfaction;
                        }
                        string unitsavedataname = "";
                        UnitSaveData unitsavedata = null;
                        try
                        {
                            unitsavedata = FieldArmyHolder.PlayerFieldArmy.fieldArmy.USDReserves.Find(x => x.name == name).USD;
                        }
                        catch
                        {
                            try
                            {
                                unitsavedata = trader.GetComponent<TestCritter>().faction.UnitDataList.Find(x => x.name == name);

                            }
                            catch
                            {
                                Debug.LogError("Did not find " + name + " Unit Save Data");
                            }
                        }

                        if (unitsavedata == null)
                        {
                            try
                            {
                                unitsavedata = Resources.Load<UnitSaveData>("Prefabs/Units/NormieData/" + name);
                            }
                            catch
                            {
                                Debug.LogError("Could not find " + name + " Unit in database");
                            }
                        }

                        try
                        {
                            unitsavedata.NewTestCritter(trader.GetComponent<TestCritter>());
                            unitsavedata.NewCritterHolder(trader.GetComponent<CritterHolder>());
                            unitsavedataname = unitsavedata.name;

                            trader.GetComponent<CritterHolder>().name = futurename;
                            trader.GetComponent<CritterHolder>().typename = unitsavedataname;
                        }
                        catch
                        {
                            Debug.LogError(name + " was unable to be Unit Save Data'd");
                        }
                        

                        trader.name = futurename;
            
                        Destroy(dicty[target]);
                        dicty[target] = trader;
                    }
                }
                catch
                {
                    Debug.LogError("Did not find " + name);
                }
            }
        // }
        // catch
        // {
        //     Debug.LogError(name);
        // }
    }
}
