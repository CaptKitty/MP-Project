using ProjectX.DeterministicBattle;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectX.SectorBattle
{
    public sealed class SectorFormationView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public int FormationId = -1;
        public Vector2 Target;
        public SectorBattlePresentation Owner;
        private Vector2 velocity;
        private bool initialized;
        public void Bind(int id, SectorBattlePresentation owner)
        { if (FormationId != id) { FormationId = id; initialized = false; velocity = Vector2.zero; } Owner = owner; }
        public void TriggerAttack(bool faceLeft, Weapon weapon)
        {
            LayeredBattleUnitVisual art = GetComponent<LayeredBattleUnitVisual>();
            if (art == null) return;
            art.SetHorizontalFacing(faceLeft); art.SetPresentedWeapon(weapon);
            art.Attacking = true; art.TriggerLegacyAttack();
        }
        private void Update()
        {
            RectTransform rect = (RectTransform)transform;
            if (!initialized) { rect.anchoredPosition = Target; initialized = true; }
            else rect.anchoredPosition = Vector2.SmoothDamp(rect.anchoredPosition, Target, ref velocity, .25f, Mathf.Infinity, Time.unscaledDeltaTime);
        }
        public void OnPointerEnter(PointerEventData eventData) { if (Owner != null) Owner.Inspect(FormationId, false); }
        public void OnPointerExit(PointerEventData eventData) { if (Owner != null) Owner.ClearHover(FormationId); }
        public void OnPointerClick(PointerEventData eventData)
        {
            if (Owner == null) return;
            if (eventData.button == PointerEventData.InputButton.Left)
            { Owner.SelectGroupForFormation(FormationId); Owner.Inspect(FormationId, true); }
            else if (eventData.button == PointerEventData.InputButton.Right)
                Owner.MoveSelectedGroupToFormation(FormationId);
        }
        private void OnDisable() { initialized = false; velocity = Vector2.zero; }
    }
}
