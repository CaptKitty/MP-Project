using UnityEngine;

namespace ProjectX.SectorBattle
{
    public sealed class SectorCampaignBattleMarker : MonoBehaviour
    {
        public SectorCampaignBattle Battle;
        public SectorBattlePresentation Presentation;
        private void OnMouseDown()
        {
            if (Mapshower.Instance != null) Mapshower.Instance.ConsumeCurrentMapClick();
            if (Presentation != null && Battle != null) Presentation.SelectBattlePopup(Battle);
        }
    }
}
