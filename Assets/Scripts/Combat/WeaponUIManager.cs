using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 武器系统UI管理器
/// </summary>
public class WeaponUIManager : MonoBehaviour
{
    [Header("武器UI引用")]
    public Text weaponStatusText;
    public Button[] weaponSwitchButtons;
    public Button reloadButton;
    
    [Header("装弹进度条")]
    public Slider reloadProgressBar;
    public Image weaponIcon;
    
    private WeaponSystem weaponSystem;
    
    private void Start()
    {
        weaponSystem = FindObjectOfType<WeaponSystem>();
        InitializeUI();
    }
    
    /// <summary>
    /// 初始化UI
    /// </summary>
    private void InitializeUI()
    {
        if (reloadButton != null)
        {
            reloadButton.onClick.AddListener(() => 
            {
                weaponSystem?.StartReload();
            });
        }
        
        // 设置武器切换按钮
        for (int i = 0; i < weaponSwitchButtons.Length; i++)
        {
            int index = i;
            if (weaponSwitchButtons[i] != null)
            {
                weaponSwitchButtons[i].onClick.AddListener(() => 
                {
                    SwitchWeapon(index);
                });
            }
        }
    }
    
    private void Update()
    {
        UpdateWeaponDisplay();
        UpdateReloadProgress();
        HandleInput();
    }
    
    /// <summary>
    /// 更新武器显示
    /// </summary>
    private void UpdateWeaponDisplay()
    {
        if (weaponSystem != null && weaponStatusText != null)
        {
            weaponStatusText.text = weaponSystem.GetWeaponStatusText();
        }
        
        // 更新武器图标
        if (weaponIcon != null && weaponSystem?.CurrentWeapon != null)
        {
            weaponIcon.sprite = weaponSystem.CurrentWeapon.weaponIcon;
        }
    }
    
    /// <summary>
    /// 更新装弹进度
    /// </summary>
    private void UpdateReloadProgress()
    {
        if (reloadProgressBar != null && weaponSystem != null)
        {
            float progress = weaponSystem.GetReloadProgress();
            reloadProgressBar.value = progress;
            reloadProgressBar.gameObject.SetActive(weaponSystem.IsReloading);
        }
        
        // 更新装弹按钮状态
        if (reloadButton != null && weaponSystem != null)
        {
            var weapon = weaponSystem.CurrentWeapon;
            bool canReload = weapon != null && 
                           !weaponSystem.IsReloading && 
                           weaponSystem.CurrentAmmo < weapon.GetFinalMaxAmmo();
            reloadButton.interactable = canReload;
        }
    }
    
    /// <summary>
    /// 处理输入
    /// </summary>
    private void HandleInput()
    {
        // 武器切换快捷键
        if (weaponSystem != null)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) SwitchWeapon(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SwitchWeapon(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SwitchWeapon(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) SwitchWeapon(3);
            if (Input.GetKeyDown(KeyCode.Alpha5)) SwitchWeapon(4);
            
            // 鼠标滚轮切换武器
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll > 0f)
            {
                weaponSystem.NextWeapon();
            }
            else if (scroll < 0f)
            {
                weaponSystem.PreviousWeapon();
            }
            
            // 装弹快捷键
            if (Input.GetKeyDown(KeyCode.R))
            {
                weaponSystem.StartReload();
            }
            
            // 瞄准状态
            bool isAiming = Input.GetMouseButton(1); // 右键瞄准
            weaponSystem.SetAiming(isAiming);
        }
    }
    
    /// <summary>
    /// 切换武器
    /// </summary>
    private void SwitchWeapon(int weaponIndex)
    {
        if (weaponSystem != null)
        {
            weaponSystem.SwitchWeapon(weaponIndex);
        }
    }
    
    /// <summary>
    /// 获取武器切换提示文本
    /// </summary>
    public string GetWeaponSwitchHint()
    {
        if (weaponSystem == null) return "";
        
        string hint = "武器切换:\n";
        var equippedWeapons = weaponSystem.equippedWeaponIDs;
        
        for (int i = 0; i < equippedWeapons.Count && i < 5; i++)
        {
            var weapon = WeaponUpgradeSystem.Instance?.GetWeaponData(equippedWeapons[i]);
            if (weapon != null)
            {
                string prefix = (i == weaponSystem.currentWeaponIndex) ? "► " : "  ";
                hint += $"{prefix}{i + 1}. {weapon.weaponName}\n";
            }
        }
        
        hint += "\n鼠标滚轮或数字键切换\nR键装弹，右键瞄准";
        return hint;
    }
    
    /// <summary>
    /// 显示升级提示
    /// </summary>
    public void ShowUpgradeNotification(string weaponName, string upgradeName, int level)
    {
        // 这里可以实现一个升级通知的UI效果
        Debug.Log($"升级通知: {weaponName} - {upgradeName} 等级 {level}");
        
        // TODO: 实现实际的UI通知效果
        // 比如弹出一个小窗口或者在屏幕上显示几秒钟
    }
    
    /// <summary>
    /// 显示武器获得通知
    /// </summary>
    public void ShowWeaponUnlockedNotification(string weaponName)
    {
        Debug.Log($"新武器解锁: {weaponName}");
        
        // TODO: 实现实际的UI通知效果
    }
} 