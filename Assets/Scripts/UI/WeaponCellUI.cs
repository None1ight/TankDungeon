using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

/// <summary>
/// 武器选择单元格UI - 用于武器切换面板中的单个武器选项
/// </summary>
public class WeaponCellUI : MonoBehaviour
{
    [Header("UI组件")]
    [Tooltip("武器图标")]
    public Image weaponIcon;
    
    [Tooltip("武器名称")]
    public Text weaponNameText;
    
    [Tooltip("武器信息文本（伤害、射速等）")] 
    public Text weaponInfoText;
    
    [Tooltip("武器等级文本")]
    public Text weaponLevelText;
    
    [Tooltip("选择按钮")]
    public Button selectButton;
    
    [Tooltip("按钮文本")]
    public Text selectButtonText;


    
    // 事件
    public static event Action<string> OnWeaponCellClicked;
    
    private WeaponData weaponData;
    private string weaponID;
    private bool isSelected = false;
    private bool isEquipped = false;
    
    private void Awake()
    {
        // 设置按钮点击事件
        if (selectButton != null)
        {
            selectButton.onClick.AddListener(OnSelectButtonClicked);
        }
    }
    
    /// <summary>
    /// 初始化武器单元格
    /// </summary>
    public void Initialize(WeaponData weapon)
    {
        weaponData = weapon;
        weaponID = weapon.weaponID;
        
        // 设置默认按钮文本
        if (selectButtonText != null)
        {
            selectButtonText.text = "选择";
        }
        
        UpdateDisplay();
    }
    
    /// <summary>
    /// 更新显示内容
    /// </summary>
    private void UpdateDisplay()
    {
        if (weaponData == null) return;
        
        // 更新武器图标（使用当前等级对应的图标）
        if (weaponIcon != null)
        {
            Sprite currentIcon = weaponData.GetCurrentWeaponIcon();
            weaponIcon.sprite = currentIcon;
            weaponIcon.enabled = currentIcon != null;
        }
        
        // 更新武器名称
        if (weaponNameText != null)
        {
            weaponNameText.text = weaponData.weaponName;
        }
        
        // 更新武器信息
        if (weaponInfoText != null)
        {
            string info = $"伤害: {weaponData.GetCurrentDamage():F0}\n";
            info += $"射速: {weaponData.GetCurrentFireRate():F1}s\n";
            info += $"类型: {GetWeaponTypeText(weaponData.weaponType)}";
            weaponInfoText.text = info;
        }
        
        // 更新武器等级
        if (weaponLevelText != null)
        {
            int currentLevel = weaponData.GetCurrentWeaponLevel();
            int maxLevel = weaponData.GetMaxWeaponLevel();
            weaponLevelText.text = $"等级: {currentLevel}/{maxLevel}";
            
            // 根据等级设置颜色
            if (currentLevel == 0)
            {
                weaponLevelText.color = Color.white; // 0级白色
            }
            else if (currentLevel == maxLevel)
            {
                weaponLevelText.color = Color.yellow; // 满级金色
            }
            else
            {
                weaponLevelText.color = Color.green; // 有升级绿色
            }
        }
        
        // 更新视觉状态
        UpdateVisualState();
    }
    

    
    /// <summary>
    /// 获取武器类型文本
    /// </summary>
    private string GetWeaponTypeText(WeaponType weaponType)
    {
        switch (weaponType)
        {
            case WeaponType.Pistol: return "手枪";
            case WeaponType.Rifle: return "步枪";
            case WeaponType.Shotgun: return "霰弹枪";
            case WeaponType.Sniper: return "狙击枪";
            case WeaponType.Heavy: return "重武器";
            case WeaponType.Special: return "特殊武器";
            default: return "未知";
        }
    }
    
    /// <summary>
    /// 按钮点击处理
    /// </summary>
    private void OnSelectButtonClicked()
    {
        Debug.Log($"武器单元格被点击: {weaponData?.weaponName}");
        
        // 触发选择事件
        OnWeaponCellClicked?.Invoke(weaponID);
        
        // 播放点击音效
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySound("UIClick");
        }
    }
    
    /// <summary>
    /// 设置选中状态
    /// </summary>
    public void SetSelected(bool selected)
    {
        isSelected = selected;
        UpdateVisualState();
    }
    
    /// <summary>
    /// 设置装备状态
    /// </summary>
    public void SetEquipped(bool equipped)
    {
        isEquipped = equipped;
        UpdateVisualState();
    }
    
    /// <summary>
    /// 更新视觉状态
    /// </summary>
    private void UpdateVisualState()
    {
        
        // 更新按钮状态和文本
        if (selectButton != null)
        {
            if (isSelected)
            {
                // 已选择：按钮变灰，文本显示"已选择"
                selectButton.interactable = false;
                if (selectButtonText != null)
                {
                    selectButtonText.text = "已选择";
                }
            }
            else
            {
                // 未选择：按钮可点击，文本显示"选择"
                selectButton.interactable = true;
                if (selectButtonText != null)
                {
                    selectButtonText.text = "选择";
                }
            }
        }
    }
    
    /// <summary>
    /// 设置交互状态
    /// </summary>
    public void SetInteractable(bool interactable)
    {
        if (selectButton != null)
        {
            selectButton.interactable = interactable;
        }
    }
    
    /// <summary>
    /// 获取武器ID
    /// </summary>
    public string GetWeaponID()
    {
        return weaponID;
    }
    
    /// <summary>
    /// 获取武器数据
    /// </summary>
    public WeaponData GetWeaponData()
    {
        return weaponData;
    }
    
    /// <summary>
    /// 刷新显示
    /// </summary>
    public void RefreshDisplay()
    {
        UpdateDisplay();
    }
    
    /// <summary>
    /// 播放选择动画（可选）
    /// </summary>
    public void PlaySelectAnimation()
    {
        // 可以在这里添加选择时的动画效果
        // 例如缩放动画、发光效果等
        
        // 使用协程实现简单的缩放动画
        if (gameObject.activeInHierarchy)
        {
            StartCoroutine(SelectAnimationCoroutine());
        }
    }
    
    /// <summary>
    /// 选择动画协程
    /// </summary>
    private System.Collections.IEnumerator SelectAnimationCoroutine()
    {
        Vector3 originalScale = transform.localScale;
        Vector3 targetScale = originalScale * 1.1f;
        
        // 放大动画
        float elapsed = 0f;
        float duration = 0.1f;
        
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            transform.localScale = Vector3.Lerp(originalScale, targetScale, t);
            yield return null;
        }
        
        // 确保完全达到目标缩放
        transform.localScale = targetScale;
        
        // 缩回动画
        elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            transform.localScale = Vector3.Lerp(targetScale, originalScale, t);
            yield return null;
        }
        
        // 确保完全回到原始缩放
        transform.localScale = originalScale;
    }
    
    private void OnDestroy()
    {
        // 清理按钮事件
        if (selectButton != null)
        {
            selectButton.onClick.RemoveListener(OnSelectButtonClicked);
        }
    }
} 