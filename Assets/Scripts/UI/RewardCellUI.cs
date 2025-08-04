using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;

/// <summary>
/// 奖励选择UI单元格 - 对应WeaponCell组件
/// </summary>
public class RewardCellUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI组件引用")]
    [Tooltip("道具图标")]
    public Image icon;
    
    [Tooltip("道具名称文本")]
    public Text nameText;
    
    [Tooltip("道具描述文本")]
    public Text descriptionText;
    
    [Tooltip("选中状态边框")]
    public Image selectionBorder;
    
    [Tooltip("悬停效果对象")]
    public GameObject hoverEffect;
    
    [Tooltip("稀有度背景")]
    public Image rarityBackground;
    
    [Tooltip("升级标识")]
    public GameObject upgradeIndicator;

    [Header("视觉效果")]
    [Tooltip("普通颜色")]
    public Color normalColor = Color.white;
    
    [Tooltip("悬停颜色")]
    public Color hoverColor = Color.yellow;
    
    [Tooltip("选中颜色")]
    public Color selectedColor = Color.green;

    [Header("稀有度颜色")]
    public Color commonColor = Color.white;
    public Color uncommonColor = Color.green;
    public Color rareColor = Color.blue;
    public Color epicColor = Color.magenta;
    public Color legendaryColor = new Color(1f, 0.5f, 0f); // 橙色

    // 私有状态
    private RoomVictoryRewardSystem.RewardOption currentReward;
    private Action onSelected;
    private bool isSelected = false;
    private bool isHovered = false;

    /// <summary>
    /// 设置奖励选项数据
    /// </summary>
    public void Setup(RoomVictoryRewardSystem.RewardOption reward, Action onSelectCallback)
    {
        currentReward = reward;
        onSelected = onSelectCallback;
        
        UpdateVisuals();
        SetSelected(false);
    }

    /// <summary>
    /// 更新视觉显示
    /// </summary>
    private void UpdateVisuals()
    {
        if (currentReward == null) return;

        // 设置图标
        if (icon != null)
        {
            icon.sprite = currentReward.icon;
            icon.gameObject.SetActive(currentReward.icon != null);
        }

        // 设置名称
        if (nameText != null)
        {
            nameText.text = currentReward.displayName;
        }

        // 设置描述
        if (descriptionText != null)
        {
            descriptionText.text = currentReward.description;
        }

        // 设置升级标识
        if (upgradeIndicator != null)
        {
            upgradeIndicator.SetActive(currentReward.isUpgrade);
        }

        // 设置稀有度背景颜色
        UpdateRarityVisuals();
    }

    /// <summary>
    /// 更新稀有度视觉效果
    /// </summary>
    private void UpdateRarityVisuals()
    {
        if (rarityBackground == null) return;

        Color rarityColor = commonColor;
        
        // 根据奖励类型确定稀有度颜色
        if (currentReward.type == RoomVictoryRewardSystem.RewardOption.RewardType.WeaponUpgrade)
        {
            rarityColor = epicColor; // 武器升级使用史诗颜色
        }
        else if (currentReward.type == RoomVictoryRewardSystem.RewardOption.RewardType.Weapon)
        {
            rarityColor = rareColor; // 新武器使用珍稀颜色
        }
        else
        {
            rarityColor = uncommonColor; // 道具使用稀有颜色
        }

        rarityBackground.color = rarityColor;
    }

    /// <summary>
    /// 设置选中状态
    /// </summary>
    public void SetSelected(bool selected)
    {
        isSelected = selected;
        UpdateSelectionVisuals();
    }

    /// <summary>
    /// 更新选中状态视觉效果
    /// </summary>
    private void UpdateSelectionVisuals()
    {
        Color targetColor = normalColor;
        
        if (isSelected)
        {
            targetColor = selectedColor;
        }
        else if (isHovered)
        {
            targetColor = hoverColor;
        }

        // 更新边框
        if (selectionBorder != null)
        {
            selectionBorder.color = targetColor;
            selectionBorder.gameObject.SetActive(isSelected || isHovered);
        }

        // 更新悬停效果
        if (hoverEffect != null)
        {
            hoverEffect.SetActive(isHovered);
        }
    }

    #region 事件处理
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            onSelected?.Invoke();
            
            // 播放点击音效
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayRandomUIClickSound();
            }
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        UpdateSelectionVisuals();
        
        // 播放悬停音效（可选）
        // if (AudioManager.Instance != null)
        // {
        //     AudioManager.Instance.PlayHoverSound();
        // }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        UpdateSelectionVisuals();
    }
    #endregion

    #region 公共接口
    /// <summary>
    /// 获取当前奖励选项
    /// </summary>
    public RoomVictoryRewardSystem.RewardOption GetReward()
    {
        return currentReward;
    }

    /// <summary>
    /// 是否已选中
    /// </summary>
    public bool IsSelected()
    {
        return isSelected;
    }

    /// <summary>
    /// 清理数据
    /// </summary>
    public void ClearData()
    {
        currentReward = null;
        onSelected = null;
        SetSelected(false);
        
        if (icon != null) icon.sprite = null;
        if (nameText != null) nameText.text = "";
        if (descriptionText != null) descriptionText.text = "";
        if (upgradeIndicator != null) upgradeIndicator.SetActive(false);
    }
    #endregion

    #region 动画效果
    /// <summary>
    /// 播放选中动画
    /// </summary>
    public void PlaySelectAnimation()
    {
        // 使用协程实现简单的缩放动画
        StartCoroutine(ScaleAnimation(isSelected ? 1.1f : 1f, 0.2f));
    }

    /// <summary>
    /// 播放悬停动画
    /// </summary>
    public void PlayHoverAnimation()
    {
        float targetScale = (isHovered && !isSelected) ? 1.05f : 1f;
        StartCoroutine(ScaleAnimation(targetScale, 0.1f));
    }

    /// <summary>
    /// 缩放动画协程
    /// </summary>
    private System.Collections.IEnumerator ScaleAnimation(float targetScale, float duration)
    {
        Vector3 startScale = transform.localScale;
        Vector3 endScale = Vector3.one * targetScale;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;
            transform.localScale = Vector3.Lerp(startScale, endScale, t);
            yield return null;
        }

        transform.localScale = endScale;
    }
    #endregion

    private void OnValidate()
    {
        // 在编辑器中自动查找组件
        if (icon == null) icon = transform.Find("Icon")?.GetComponent<Image>();
        if (nameText == null) nameText = transform.Find("NameText")?.GetComponent<Text>();
        if (descriptionText == null) descriptionText = transform.Find("ItemDescText")?.GetComponent<Text>();
        if (selectionBorder == null) selectionBorder = transform.Find("SelectionBorder")?.GetComponent<Image>();
        if (rarityBackground == null) rarityBackground = GetComponent<Image>();
    }
} 