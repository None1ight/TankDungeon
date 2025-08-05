using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;

/// <summary>
/// 奖励选择UI单元格 - 重构版本
/// 交互逻辑：点击选择，选中后放大1.2倍，确认通过父物体Select按钮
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
    
    [Tooltip("选中状态边框（可选）")]
    public Image selectionBorder;
    
    [Tooltip("稀有度背景")]
    public Image rarityBackground;
    
    [Tooltip("升级标识")]
    public GameObject upgradeIndicator;

    [Header("缩放效果")]
    [Tooltip("普通状态缩放")]
    public float normalScale = 1f;
    
    [Tooltip("悬停状态缩放")]
    public float hoverScale = 1.05f;
    
    [Tooltip("选中状态缩放")]
    public float selectedScale = 1.2f;
    
    [Tooltip("缩放动画时长")]
    public float scaleAnimationDuration = 0.2f;

    [Header("视觉颜色")]
    [Tooltip("普通颜色")]
    public Color normalColor = Color.white;
    
    [Tooltip("悬停颜色")]
    public Color hoverColor = new Color(1f, 1f, 0.8f, 1f);
    
    [Tooltip("选中颜色")]
    public Color selectedColor = new Color(0.8f, 1f, 0.8f, 1f);

    // 内部状态
    private RoomVictoryRewardSystem.RewardOption currentReward;
    private Action<RewardCellUI> onCellSelected;
    private bool isSelected = false;
    private bool isHovered = false;
    private Coroutine scaleCoroutine;

    #region 公共接口
    /// <summary>
    /// 设置奖励选项数据
    /// </summary>
    public void Setup(RoomVictoryRewardSystem.RewardOption reward, Action<RewardCellUI> onCellSelectCallback)
    {
        currentReward = reward;
        onCellSelected = onCellSelectCallback;
        
        // 重置状态
        isSelected = false;
        isHovered = false;
        
        // 确保对象激活
        gameObject.SetActive(true);
        
        // 更新显示内容
        UpdateContent();
        
        // 设置初始状态
        UpdateVisualState();
    }

    /// <summary>
    /// 强制设置选中状态
    /// </summary>
    public void ForceSetSelected(bool selected)
    {
        if (isSelected != selected)
        {
            isSelected = selected;
            UpdateVisualState();
        }
    }

    /// <summary>
    /// 获取奖励数据
    /// </summary>
    public RoomVictoryRewardSystem.RewardOption GetReward()
    {
        return currentReward;
    }

    /// <summary>
    /// 获取选中状态
    /// </summary>
    public bool IsSelected()
    {
        return isSelected;
    }

    /// <summary>
    /// 清空数据
    /// </summary>
    public void ClearData()
    {
        currentReward = null;
        onCellSelected = null;
        isSelected = false;
        isHovered = false;
        
        // 重置缩放
        transform.localScale = Vector3.one * normalScale;
        
        // 停止动画
        if (scaleCoroutine != null)
        {
            StopCoroutine(scaleCoroutine);
            scaleCoroutine = null;
        }
        
        // 隐藏对象
        gameObject.SetActive(false);
    }
    #endregion

    #region 内部方法
    /// <summary>
    /// 更新显示内容
    /// </summary>
    private void UpdateContent()
    {
        if (currentReward == null) return;

        // 更新图标
        if (icon != null)
        {
            icon.sprite = currentReward.icon;
            icon.gameObject.SetActive(currentReward.icon != null);
        }

        // 更新名称
        if (nameText != null)
        {
            nameText.text = currentReward.displayName ?? "未知奖励";
        }

        // 更新描述
        if (descriptionText != null)
        {
            descriptionText.text = currentReward.description ?? "";
        }

        // 更新升级标识
        if (upgradeIndicator != null)
        {
            upgradeIndicator.SetActive(currentReward.isUpgrade);
        }

        // 更新稀有度背景颜色
        if (rarityBackground != null)
        {
            rarityBackground.color = GetRarityColor(currentReward.rarity.ToString());
        }
    }

    /// <summary>
    /// 更新视觉状态
    /// </summary>
    private void UpdateVisualState()
    {
        // 更新选中边框
        UpdateSelectionBorder();
        
        // 更新缩放
        UpdateScale();
    }

    /// <summary>
    /// 更新选中边框
    /// </summary>
    private void UpdateSelectionBorder()
    {
        if (selectionBorder == null) return;

        // 确保边框不是cell本体
        if (selectionBorder.gameObject == gameObject)
    {
            Debug.LogError($"⚠️ selectionBorder不能是cell本体！已禁用边框控制。");
            return;
        }

        // 设置边框颜色和激活状态
        Color targetColor = normalColor;
        bool shouldShowBorder = false;
        
        if (isSelected)
        {
            targetColor = selectedColor;
            shouldShowBorder = true;
        }
        else if (isHovered)
        {
            targetColor = hoverColor;
            shouldShowBorder = true;
        }

            selectionBorder.color = targetColor;
        selectionBorder.gameObject.SetActive(shouldShowBorder);
    }

    /// <summary>
    /// 更新缩放
    /// </summary>
    private void UpdateScale()
    {
        float targetScale = normalScale;

        if (isSelected)
        {
            targetScale = selectedScale;
        }
        else if (isHovered)
        {
            targetScale = hoverScale;
        }

        // 播放缩放动画
        PlayScaleAnimation(targetScale);
    }

    /// <summary>
    /// 播放缩放动画
    /// </summary>
    private void PlayScaleAnimation(float targetScale)
    {
        if (!gameObject.activeInHierarchy)
        {
            transform.localScale = Vector3.one * targetScale;
            return;
        }

        if (scaleCoroutine != null)
        {
            StopCoroutine(scaleCoroutine);
        }

        scaleCoroutine = StartCoroutine(ScaleAnimation(targetScale));
    }

    /// <summary>
    /// 缩放动画协程
    /// </summary>
    private IEnumerator ScaleAnimation(float targetScale)
    {
        Vector3 startScale = transform.localScale;
        Vector3 endScale = Vector3.one * targetScale;
        float elapsed = 0f;

        while (elapsed < scaleAnimationDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / scaleAnimationDuration;
            t = Mathf.SmoothStep(0f, 1f, t); // 平滑缓动
            transform.localScale = Vector3.Lerp(startScale, endScale, t);
            yield return null;
        }

        transform.localScale = endScale;
        scaleCoroutine = null;
    }

    /// <summary>
    /// 获取稀有度颜色
    /// </summary>
    private Color GetRarityColor(string rarity)
    {
        switch (rarity?.ToLower())
        {
            case "common":
            case "普通":
                return Color.white;
            case "rare":
            case "稀有":
                return Color.blue;
            case "epic":
            case "史诗":
                return Color.magenta;
            case "legendary":
            case "传说":
                return Color.yellow;
            default:
                return Color.gray;
        }
    }
    #endregion

    #region 事件处理
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            onCellSelected?.Invoke(this);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        UpdateVisualState();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        UpdateVisualState();
    }
    #endregion

    #region Unity生命周期
    private void OnValidate()
    {
        // 编辑器中自动查找组件（安全版本）
        if (icon == null) 
    {
            Transform iconTransform = transform.Find("Icon");
            if (iconTransform != null) 
                icon = iconTransform.GetComponent<Image>();
        }
        
        if (nameText == null) 
        {
            Transform nameTransform = transform.Find("NameText");
            if (nameTransform != null) 
                nameText = nameTransform.GetComponent<Text>();
    }
        
        if (descriptionText == null) 
        {
            Transform descTransform = transform.Find("ItemDescText");
            if (descTransform != null) 
                descriptionText = descTransform.GetComponent<Text>();
    }

        if (selectionBorder == null) 
        {
            Transform borderTransform = transform.Find("SelectionBorder");
            if (borderTransform != null) 
                selectionBorder = borderTransform.GetComponent<Image>();
        }
        
        if (rarityBackground == null) 
        {
            rarityBackground = GetComponent<Image>();
        }
    }
    #endregion
} 