 
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;

public class AbilityOptionUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI组件")]
    public Image iconImage;
    public Text nameText;
    public Text descText;
    public Image border; // 用于高亮的边框

    [Header("状态")]
    public Color normalColor = Color.white;
    public Color highlightColor = Color.yellow;
    public Vector3 normalScale = Vector3.one;
    public Vector3 selectedScale = new Vector3(1.1f, 1.1f, 1.1f);

    private Ability currentAbility;
    private Action<AbilityOptionUI> onSelected;

    public void Setup(Ability ability, Action<AbilityOptionUI> onSelectedCallback)
    {
        currentAbility = ability;
        onSelected = onSelectedCallback;

        if (iconImage != null) iconImage.sprite = ability.icon;
        if (nameText != null) nameText.text = ability.abilityName;
        if (descText != null) descText.text = ability.description;
        
        SetSelected(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        onSelected?.Invoke(this);
    }
    
    public Ability GetAbility()
    {
        return currentAbility;
    }

    public void SetSelected(bool isSelected)
    {
        transform.localScale = isSelected ? selectedScale : normalScale;
        if(border != null) border.enabled = isSelected;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        // 可以在这里添加悬停效果，如果需要的话
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        // 可以在这里添加移出效果，如果需要的话
    }
} 