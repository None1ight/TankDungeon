using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using TMPro;

/// <summary>
/// 武器面板UI - 显示当前武器图标和子弹数量，点击进入武器切换界面
/// </summary>
public class WeaponPanel : MonoBehaviour
{
    [Header("UI组件")]
    [Tooltip("武器图标")]
    public Image weaponIcon;
    
    [Tooltip("子弹数量文本")]
    public Text bulletCountText;
    
    [Tooltip("武器名称文本")]
    public Text weaponNameText;
    
    [Tooltip("面板按钮")]
    public Button panelButton;
    
    [Header("默认显示")]
    [Tooltip("没有武器时显示的默认图标")]
    public Sprite defaultWeaponIcon;
    
    // 私有变量
    private WeaponSystem weaponSystem;
    private string currentWeaponID = "";

    private void Awake()
    {
        // 设置按钮点击事件
        if (panelButton != null)
        {
            panelButton.onClick.AddListener(OnPanelClicked);
        }
    }

    private void Start()
    {
        // 获取武器系统引用
        StartCoroutine(LocalPlayerHelper.WaitForLocalPlayerWeaponSystem(OnWeaponSystemFound, 10f));
    }
    
    /// <summary>
    /// 找到武器系统后的回调
    /// </summary>
    private void OnWeaponSystemFound(WeaponSystem foundWeaponSystem)
    {
        weaponSystem = foundWeaponSystem;
        
        if (weaponSystem != null)
        {
            // 初始化显示
            UpdateWeaponDisplay();
            
                            // 订阅武器切换事件
                if (WeaponSwitchManager.Instance != null)
                {
                    WeaponSwitchManager.OnWeaponSwitched += OnWeaponSwitched;
                }
                
                // 订阅武器升级事件
                WeaponUpgradeSystem.OnWeaponUpgraded += OnWeaponUpgraded;
        }
    }

    private void Update()
    {
        // 实时更新子弹数量
        UpdateBulletCount();
    }

    /// <summary>
    /// 面板点击事件
    /// </summary>
    private void OnPanelClicked()
    {
        if (WeaponSwitchManager.Instance != null)
        {
            WeaponSwitchManager.Instance.ShowWeaponSwitchPanel();
        }
        else
        {
            Debug.LogWarning("WeaponSwitchManager实例不存在");
        }
    }

    /// <summary>
    /// 武器切换事件处理
    /// </summary>
    private void OnWeaponSwitched(string weaponID)
    {
        currentWeaponID = weaponID;
        UpdateWeaponDisplay();
    }
    
    /// <summary>
    /// 武器升级事件处理
    /// </summary>
    private void OnWeaponUpgraded(string weaponID)
    {
        // 如果升级的是当前武器，刷新显示
        if (weaponSystem != null && weaponSystem.CurrentWeaponID == weaponID)
        {
            UpdateWeaponDisplay();
            
            // 更新炮台Sprite为升级后的图标
            var localPlayer = LocalPlayerHelper.GetLocalPlayer();
            if (localPlayer != null)
            {
                localPlayer.UpdateTurretSprite(weaponID);
            }
        }
    }

    /// <summary>
    /// 更新武器显示
    /// </summary>
    private void UpdateWeaponDisplay()
    {
        if (weaponSystem == null) return;

        var currentWeapon = weaponSystem.CurrentWeapon;
        if (currentWeapon != null)
        {
            // 更新武器图标（使用当前等级对应的图标）
            if (weaponIcon != null)
            {
                Sprite currentIcon = currentWeapon.GetCurrentWeaponIcon();
                weaponIcon.sprite = currentIcon != null ? currentIcon : defaultWeaponIcon;
            }

            // 更新武器名称
            if (weaponNameText != null)
            {
                weaponNameText.text = currentWeapon.weaponName;
            }

            // 更新当前武器ID
            currentWeaponID = currentWeapon.weaponID;
        }
        else
        {
            // 没有武器时显示默认状态
            if (weaponIcon != null)
            {
                weaponIcon.sprite = defaultWeaponIcon;
            }

            if (weaponNameText != null)
            {
                weaponNameText.text = "无武器";
            }

            currentWeaponID = "";
        }
    }

    /// <summary>
    /// 更新子弹数量显示
    /// </summary>
    private void UpdateBulletCount()
    {
        if (bulletCountText == null || weaponSystem == null) return;

        var currentWeapon = weaponSystem.CurrentWeapon;
        if (currentWeapon != null)
        {
            int currentAmmo = weaponSystem.CurrentAmmo;
            int maxAmmo = currentWeapon.GetCurrentMaxAmmo();
            
            bulletCountText.text = $"{currentAmmo}/{maxAmmo}";
            
            // 根据弹药状态改变颜色
            if (currentAmmo == 0)
            {
                bulletCountText.color = Color.red; // 没有子弹时显示红色
            }
            else if (currentAmmo < maxAmmo * 0.3f)
            {
                bulletCountText.color = Color.yellow; // 子弹不足时显示黄色
            }
            else
            {
                bulletCountText.color = Color.white; // 正常状态显示白色
            }
        }
        else
        {
            bulletCountText.text = "0/0";
            bulletCountText.color = Color.gray;
        }
    }

    /// <summary>
    /// 设置面板交互状态
    /// </summary>
    public void SetInteractable(bool interactable)
    {
        if (panelButton != null)
        {
            panelButton.interactable = interactable;
        }
    }

    private void OnDestroy()
    {
        // 取消订阅事件
        if (WeaponSwitchManager.Instance != null)
        {
            WeaponSwitchManager.OnWeaponSwitched -= OnWeaponSwitched;
        }
        
        // 取消订阅武器升级事件
        WeaponUpgradeSystem.OnWeaponUpgraded -= OnWeaponUpgraded;
    }
} 