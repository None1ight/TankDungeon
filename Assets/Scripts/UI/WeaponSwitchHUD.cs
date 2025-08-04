using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// 武器切换HUD - 显示当前武器和快速切换提示
/// </summary>
public class WeaponSwitchHUD : MonoBehaviour
{
    [Header("HUD UI组件")]
    [Tooltip("当前武器显示")]
    public Text currentWeaponText;
    
    [Tooltip("武器列表容器")]
    public Transform weaponListContainer;
    
    [Tooltip("武器槽位预制体")]
    public GameObject weaponSlotPrefab;
    
    [Tooltip("快速切换提示文本")]
    public Text quickSwitchFeedback;

    [Header("显示设置")]
    [Tooltip("是否显示武器列表")]
    public bool showWeaponList = true;
    
    [Tooltip("快速切换提示显示时间")]
    public float feedbackDisplayTime = 2f;

    // 私有状态
    private List<WeaponSlotUI> weaponSlots = new List<WeaponSlotUI>();
    private Coroutine feedbackCoroutine;

    private void Start()
    {
        InitializeHUD();
        
        // 监听武器切换事件
        WeaponSwitchManager.OnWeaponSwitched += OnWeaponSwitched;
    }

    private void InitializeHUD()
    {
        // 隐藏快速切换提示
        if (quickSwitchFeedback != null)
        {
            quickSwitchFeedback.gameObject.SetActive(false);
        }

        // 更新武器显示
        UpdateWeaponDisplay();
    }

    /// <summary>
    /// 更新武器显示
    /// </summary>
    public void UpdateWeaponDisplay()
    {
        UpdateCurrentWeaponText();
        
        if (showWeaponList)
        {
            UpdateWeaponList();
        }
    }

    /// <summary>
    /// 更新当前武器文本
    /// </summary>
    private void UpdateCurrentWeaponText()
    {
        if (currentWeaponText == null) return;

        var currentWeaponID = WeaponSwitchManager.Instance?.GetCurrentWeaponID();
        if (!string.IsNullOrEmpty(currentWeaponID))
        {
            var weaponData = WeaponUpgradeSystem.Instance?.GetOwnedWeaponData(currentWeaponID);
            if (weaponData != null)
            {
                currentWeaponText.text = $"当前武器: {weaponData.weaponName}";
                return;
            }
        }
        
        currentWeaponText.text = "当前武器: 无";
    }

    /// <summary>
    /// 更新武器列表显示
    /// </summary>
    private void UpdateWeaponList()
    {
        if (weaponListContainer == null || weaponSlotPrefab == null) return;

        // 清理旧的武器槽位
        ClearWeaponSlots();

        // 获取拥有的武器
        var ownedWeapons = WeaponUpgradeSystem.Instance?.GetOwnedWeapons();
        if (ownedWeapons == null) return;

        // 创建武器槽位
        for (int i = 0; i < ownedWeapons.Count && i < 9; i++) // 最多显示9个武器
        {
            CreateWeaponSlot(ownedWeapons[i], i + 1);
        }
    }

    /// <summary>
    /// 创建武器槽位
    /// </summary>
    private void CreateWeaponSlot(WeaponData weapon, int slotNumber)
    {
        GameObject slotObj = Instantiate(weaponSlotPrefab, weaponListContainer);
        WeaponSlotUI slotUI = slotObj.GetComponent<WeaponSlotUI>();
        
        if (slotUI != null)
        {
            slotUI.Setup(weapon, slotNumber);
            weaponSlots.Add(slotUI);
            
            // 检查是否为当前装备的武器
            var currentWeaponID = WeaponSwitchManager.Instance?.GetCurrentWeaponID();
            if (weapon.weaponID == currentWeaponID)
            {
                slotUI.SetEquipped(true);
            }
        }
    }

    /// <summary>
    /// 清理武器槽位
    /// </summary>
    private void ClearWeaponSlots()
    {
        foreach (var slot in weaponSlots)
        {
            if (slot != null && slot.gameObject != null)
            {
                Destroy(slot.gameObject);
            }
        }
        weaponSlots.Clear();
    }

    /// <summary>
    /// 显示快速切换反馈
    /// </summary>
    public void ShowQuickSwitchFeedback(string weaponName)
    {
        if (quickSwitchFeedback == null) return;

        // 停止之前的协程
        if (feedbackCoroutine != null)
        {
            StopCoroutine(feedbackCoroutine);
        }

        // 显示反馈
        quickSwitchFeedback.text = $"切换到: {weaponName}";
        quickSwitchFeedback.gameObject.SetActive(true);

        // 启动隐藏协程
        feedbackCoroutine = StartCoroutine(HideFeedbackAfterDelay());
    }

    /// <summary>
    /// 延迟隐藏反馈
    /// </summary>
    private System.Collections.IEnumerator HideFeedbackAfterDelay()
    {
        yield return new WaitForSeconds(feedbackDisplayTime);
        
        if (quickSwitchFeedback != null)
        {
            quickSwitchFeedback.gameObject.SetActive(false);
        }
        
        feedbackCoroutine = null;
    }

    #region 事件处理
    /// <summary>
    /// 武器切换时更新显示
    /// </summary>
    private void OnWeaponSwitched(string weaponID)
    {
        UpdateWeaponDisplay();
        
        // 更新武器槽位的装备状态
        var weaponData = WeaponUpgradeSystem.Instance?.GetOwnedWeaponData(weaponID);
        if (weaponData != null)
        {
            foreach (var slot in weaponSlots)
            {
                if (slot != null)
                {
                    slot.SetEquipped(slot.GetWeaponID() == weaponID);
                }
            }
            
            ShowQuickSwitchFeedback(weaponData.weaponName);
        }
    }

    /// <summary>
    /// 定期更新武器显示（检查新解锁的武器）
    /// </summary>
    private void LateUpdate()
    {
        // 每秒检查一次是否有新武器
        if (Time.time % 1f < Time.deltaTime)
        {
            UpdateWeaponDisplay();
        }
    }
    #endregion

    private void OnDestroy()
    {
        // 取消事件监听
        if (WeaponSwitchManager.Instance != null)
        {
            WeaponSwitchManager.OnWeaponSwitched -= OnWeaponSwitched;
        }
        
        // 无需取消WeaponUpgradeSystem事件监听
    }

    #region 公共接口
    /// <summary>
    /// 设置是否显示武器列表
    /// </summary>
    public void SetShowWeaponList(bool show)
    {
        showWeaponList = show;
        
        if (weaponListContainer != null)
        {
            weaponListContainer.gameObject.SetActive(show);
        }
        
        if (show)
        {
            UpdateWeaponList();
        }
    }

    /// <summary>
    /// 强制刷新显示
    /// </summary>
    public void RefreshDisplay()
    {
        UpdateWeaponDisplay();
    }
    #endregion
}

/// <summary>
/// 武器槽位UI组件
/// </summary>
public class WeaponSlotUI : MonoBehaviour
{
    [Header("UI组件")]
    public Image weaponIcon;
    public Text slotNumber;
    public Image backgroundImage;
    public GameObject equippedIndicator;

    [Header("颜色设置")]
    public Color normalColor = Color.white;
    public Color equippedColor = Color.green;

    private WeaponData weaponData;
    private bool isEquipped = false;

    /// <summary>
    /// 设置武器槽位
    /// </summary>
    public void Setup(WeaponData weapon, int slot)
    {
        weaponData = weapon;
        
        // 设置武器图标
        if (weaponIcon != null && weapon.weaponIcon != null)
        {
            weaponIcon.sprite = weapon.weaponIcon;
        }
        
        // 设置槽位编号
        if (slotNumber != null)
        {
            slotNumber.text = slot.ToString();
        }
        
        SetEquipped(false);
    }

    /// <summary>
    /// 设置装备状态
    /// </summary>
    public void SetEquipped(bool equipped)
    {
        isEquipped = equipped;
        
        // 更新背景颜色
        if (backgroundImage != null)
        {
            backgroundImage.color = equipped ? equippedColor : normalColor;
        }
        
        // 更新装备指示器
        if (equippedIndicator != null)
        {
            equippedIndicator.SetActive(equipped);
        }
    }

    /// <summary>
    /// 获取武器ID
    /// </summary>
    public string GetWeaponID()
    {
        return weaponData?.weaponID;
    }
} 