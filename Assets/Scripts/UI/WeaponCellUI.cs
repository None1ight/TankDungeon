using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;

/// <summary>
/// 武器单元格UI - 用于武器选择界面
/// </summary>
public class WeaponCellUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI组件")]
    [Tooltip("武器图标")]
    public Image weaponIcon;
    
    [Tooltip("武器名称文本")]
    public Text weaponNameText;
    
    [Tooltip("武器描述文本")]
    public Text weaponDescText;
    
    [Tooltip("选中状态边框")]
    public Image selectionBorder;
    
    [Tooltip("装备状态标识")]
    public GameObject equippedIndicator;
    
    [Tooltip("武器类型背景")]
    public Image weaponTypeBackground;

    [Header("视觉效果")]
    [Tooltip("普通状态颜色")]
    public Color normalColor = Color.white;
    
    [Tooltip("悬停状态颜色")]
    public Color hoverColor = Color.yellow;
    
    [Tooltip("选中状态颜色")]
    public Color selectedColor = Color.green;
    
    [Tooltip("装备状态颜色")]
    public Color equippedColor = Color.blue;

    [Header("武器类型颜色")]
    public Color handgunColor = new Color(0.8f, 0.8f, 0.8f);     // 手枪 - 灰色
    public Color rifleColor = new Color(0.6f, 1f, 0.6f);         // 步枪 - 绿色
    public Color shotgunColor = new Color(1f, 0.6f, 0.6f);       // 霰弹枪 - 红色
    public Color sniperColor = new Color(0.6f, 0.6f, 1f);        // 狙击枪 - 蓝色
    public Color heavyColor = new Color(1f, 0.8f, 0.4f);         // 重型武器 - 橙色

    // 私有状态
    private WeaponData currentWeapon;
    private Action onSelected;
    private bool isSelected = false;
    private bool isHovered = false;
    private bool isEquipped = false;

    /// <summary>
    /// 设置武器数据
    /// </summary>
    public void Setup(WeaponData weapon, Action onSelectCallback)
    {
        currentWeapon = weapon;
        onSelected = onSelectCallback;
        
        UpdateVisuals();
        SetSelected(false);
        SetEquipped(false);
    }

    /// <summary>
    /// 更新视觉显示
    /// </summary>
    private void UpdateVisuals()
    {
        if (currentWeapon == null) return;

        // 设置武器图标
        if (weaponIcon != null)
        {
            weaponIcon.sprite = currentWeapon.weaponIcon;
            weaponIcon.gameObject.SetActive(currentWeapon.weaponIcon != null);
        }

        // 设置武器名称
        if (weaponNameText != null)
        {
            weaponNameText.text = currentWeapon.weaponName;
        }

        // 设置武器描述
        if (weaponDescText != null)
        {
            string desc = GetWeaponDescription();
            weaponDescText.text = desc;
        }

        // 设置武器类型背景颜色
        UpdateWeaponTypeBackground();
    }

    /// <summary>
    /// 获取武器描述
    /// </summary>
    private string GetWeaponDescription()
    {
        if (currentWeapon == null) return "";

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"类型: {GetWeaponTypeName(currentWeapon.weaponType)}");
        sb.AppendLine($"伤害: {currentWeapon.bulletDamage}");
        sb.AppendLine($"射速: {currentWeapon.fireRate:F1}");
        sb.AppendLine($"弹药: {currentWeapon.maxAmmo}");
        
        return sb.ToString();
    }

    /// <summary>
    /// 获取武器类型名称
    /// </summary>
    private string GetWeaponTypeName(WeaponType weaponType)
    {
        switch (weaponType)
        {
            case WeaponType.Pistol: return "手枪";
            case WeaponType.Rifle: return "步枪";
            case WeaponType.Shotgun: return "霰弹枪";
            case WeaponType.Sniper: return "狙击枪";
            case WeaponType.Heavy: return "重型武器";
            case WeaponType.Special: return "特殊武器";
            default: return weaponType.ToString();
        }
    }

    /// <summary>
    /// 更新武器类型背景
    /// </summary>
    private void UpdateWeaponTypeBackground()
    {
        if (weaponTypeBackground == null || currentWeapon == null) return;

        Color typeColor = handgunColor;
        
        switch (currentWeapon.weaponType)
        {
            case WeaponType.Pistol:
                typeColor = handgunColor;
                break;
            case WeaponType.Rifle:
                typeColor = rifleColor;
                break;
            case WeaponType.Shotgun:
                typeColor = shotgunColor;
                break;
            case WeaponType.Sniper:
                typeColor = sniperColor;
                break;
            case WeaponType.Heavy:
                typeColor = heavyColor;
                break;
            case WeaponType.Special:
                typeColor = heavyColor; // 特殊武器使用重型武器颜色
                break;
        }

        weaponTypeBackground.color = typeColor;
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
    /// 设置装备状态
    /// </summary>
    public void SetEquipped(bool equipped)
    {
        isEquipped = equipped;
        
        if (equippedIndicator != null)
        {
            equippedIndicator.SetActive(equipped);
        }
        
        UpdateSelectionVisuals();
    }

    /// <summary>
    /// 更新选中状态视觉效果
    /// </summary>
    private void UpdateSelectionVisuals()
    {
        Color targetColor = normalColor;
        
        if (isEquipped)
        {
            targetColor = equippedColor;
        }
        else if (isSelected)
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
            selectionBorder.gameObject.SetActive(isSelected || isHovered || isEquipped);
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
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        UpdateSelectionVisuals();
    }
    #endregion

    #region 公共接口
    /// <summary>
    /// 获取武器ID
    /// </summary>
    public string GetWeaponID()
    {
        return currentWeapon?.weaponID;
    }

    /// <summary>
    /// 获取武器数据
    /// </summary>
    public WeaponData GetWeaponData()
    {
        return currentWeapon;
    }

    /// <summary>
    /// 是否已选中
    /// </summary>
    public bool IsSelected()
    {
        return isSelected;
    }

    /// <summary>
    /// 是否已装备
    /// </summary>
    public bool IsEquipped()
    {
        return isEquipped;
    }

    /// <summary>
    /// 清理数据
    /// </summary>
    public void ClearData()
    {
        currentWeapon = null;
        onSelected = null;
        SetSelected(false);
        SetEquipped(false);
        
        if (weaponIcon != null) weaponIcon.sprite = null;
        if (weaponNameText != null) weaponNameText.text = "";
        if (weaponDescText != null) weaponDescText.text = "";
    }
    #endregion

    private void OnValidate()
    {
        // 在编辑器中自动查找组件
        if (weaponIcon == null) weaponIcon = transform.Find("Icon")?.GetComponent<Image>();
        if (weaponNameText == null) weaponNameText = transform.Find("NameText")?.GetComponent<Text>();
        if (weaponDescText == null) weaponDescText = transform.Find("DescText")?.GetComponent<Text>();
        if (selectionBorder == null) selectionBorder = transform.Find("SelectionBorder")?.GetComponent<Image>();
        if (equippedIndicator == null) equippedIndicator = transform.Find("EquippedIndicator")?.gameObject;
        if (weaponTypeBackground == null) weaponTypeBackground = GetComponent<Image>();
    }
} 