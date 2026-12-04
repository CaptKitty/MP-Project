using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectX.SectorBattle
{
    public sealed class SectorView : MonoBehaviour, IPointerClickHandler
    {
        public SectorCoord Coordinate;
        public Text DebugLabel;
        public SectorBattlePresentation Owner;
        public void Bind(SectorDebugState state, bool showDebug)
        {
            Coordinate = state.Coordinate;
            if (DebugLabel != null) DebugLabel.gameObject.SetActive(false);
        }
        public void OnPointerClick(PointerEventData eventData)
        { if (Owner != null && eventData.button == PointerEventData.InputButton.Right) Owner.OnSectorClicked(Coordinate); }
    }
}
