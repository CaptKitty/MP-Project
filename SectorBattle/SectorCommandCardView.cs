using System.Collections.Generic;
using ProjectX.DeterministicBattle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectX.SectorBattle
{
    public sealed class SectorCommandCardView : MonoBehaviour, IPointerClickHandler
    {
        public int GroupId;
        public SectorBattlePresentation Owner;
        public Text Header, Status, Summary, Members;
        public Image StrengthBar, MoraleBar;
        public LayeredBattleUnitVisual Portrait;
        public Outline Selection;
        private RectTransform unitBars;
        private GameObject unitBarTemplate;
        private readonly List<GameObject> unitBarInstances = new List<GameObject>();

        public bool BindUnitBars(List<SectorFormationPresentationState> units)
        {
            if (unitBars == null)
            {
                Transform container = FindChild(transform, "Unitbars");
                unitBars = container as RectTransform;
                Transform template = container != null ? FindChild(container, "UnitBarPrefab") : null;
                unitBarTemplate = template != null ? template.gameObject : null;
                if (unitBarTemplate != null) unitBarInstances.Add(unitBarTemplate);
            }
            if (unitBars == null || unitBarTemplate == null) return false;

            int count = units != null ? units.Count : 0;
            while (unitBarInstances.Count < count)
            {
                GameObject clone = Instantiate(unitBarTemplate, unitBars, false);
                unitBarInstances.Add(clone);
            }

            RectTransform templateRect = unitBarTemplate.GetComponent<RectTransform>();
            float height = templateRect != null ? Mathf.Max(1f, templateRect.sizeDelta.y) : 14f;
            float available = Mathf.Max(height, Mathf.Max(unitBars.rect.height, unitBars.sizeDelta.y));
            float step = count <= 1 ? 0f : Mathf.Min(height + 3f, (available - height) / (count - 1));
            float top = (available - height) * .5f;
            for (int i = 0; i < unitBarInstances.Count; i++)
            {
                GameObject bar = unitBarInstances[i];
                bool visible = i < count;
                bar.SetActive(visible);
                if (!visible) continue;
                SectorFormationPresentationState unit = units[i];
                bar.name = "Unit Bar - " + (string.IsNullOrWhiteSpace(unit.DisplayName) ? unit.FormationId.ToString() : unit.DisplayName);
                RectTransform rect = bar.GetComponent<RectTransform>();
                if (rect != null) rect.anchoredPosition = new Vector2(templateRect.anchoredPosition.x, top - i * step);
                Transform background = FindChild(bar.transform, "Health Bar Background");
                Transform fillTransform = background != null ? FindChild(background, "Health Bar") : null;
                Image fill = fillTransform != null ? fillTransform.GetComponent<Image>() : null;
                if (fill == null) continue;
                float health = Mathf.Clamp01(unit.Strength / (float)Mathf.Max(1, unit.MaximumStrength));
                fill.type = Image.Type.Simple;
                fill.fillAmount = health;
                RectTransform fillRect = fill.rectTransform;
                fillRect.anchorMin = new Vector2(.02f, .16f);
                fillRect.anchorMax = new Vector2(Mathf.Lerp(.02f, .98f, health), .84f);
                fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            }
            return true;
        }

        private static Transform FindChild(Transform root, string objectName)
        {
            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
                if (children[i].name == objectName) return children[i];
            return null;
        }

        public void OnPointerClick(PointerEventData eventData)
        { if (eventData.button == PointerEventData.InputButton.Left) Owner?.SelectGroupFromCard(GroupId); }
    }
}
