using UnityEngine;

namespace ProjectX.SectorBattle
{
    /// <summary>
    /// Build-safe registry for the editable presentation prefab. Keeping this tiny asset in
    /// Resources allows the prefab itself to live in the conventional Assets/Prefabs folder.
    /// </summary>
    public sealed class SectorBattlePresentationAsset : ScriptableObject
    {
        public GameObject Prefab;
        public GameObject CommandGroupCardPrefab;
        public Sprite FlankerIcon;
        public Sprite MoverIcon;
    }
}
