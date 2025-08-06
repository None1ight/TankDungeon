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
                Debug.Log("[WeaponPanel] 已订阅武器切换事件");
            }
            else
            {
                Debug.LogWarning("[WeaponPanel] WeaponSwitchManager实例不存在，无法订阅武器切换事件");
            }
            
            // 订阅武器升级事件
            WeaponUpgradeSystem.OnWeaponUpgraded += OnWeaponUpgraded;
            Debug.Log("[WeaponPanel] 已订阅武器升级事件");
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
        Debug.Log($"[WeaponPanel] 接收到武器切换事件: {weaponID}");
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
        Debug.Log($"[WeaponPanel] 开始更新武器显示，当前武器ID: {currentWeaponID}");
        
        if (weaponSystem == null) 
        {
            Debug.LogWarning("[WeaponPanel] WeaponSystem为空，无法更新武器显示");
            return;
        }

        var currentWeapon = weaponSystem.CurrentWeapon;
        if (currentWeapon != null)
        {
            Debug.Log($"[WeaponPanel] 获取到当前武器: {currentWeapon.weaponName} (ID: {currentWeapon.weaponID})");
            
            // 更新武器图标（使用当前等级对应的图标）
            if (weaponIcon != null)
            {
                Sprite currentIcon = currentWeapon.GetCurrentWeaponIcon();
                if (currentIcon != null)
                {
                    weaponIcon.sprite = currentIcon;
                    Debug.Log($"[WeaponPanel] 更新武器图标成功: {currentWeapon.weaponName}");
                }
                else
                {
                    weaponIcon.sprite = defaultWeaponIcon;
                    Debug.LogWarning($"[WeaponPanel] 武器图标为空，使用默认图标: {currentWeapon.weaponName}");
                }
            }
            else
            {
                Debug.LogWarning("[WeaponPanel] weaponIcon组件为空");
            }

            // 更新武器名称
            if (weaponNameText != null)
            {
                weaponNameText.text = currentWeapon.weaponName;
                Debug.Log($"[WeaponPanel] 更新武器名称: {currentWeapon.weaponName}");
            }
            else
            {
                Debug.LogWarning("[WeaponPanel] weaponNameText组件为空");
            }

            // 更新当前武器ID
            currentWeaponID = currentWeapon.weaponID;
            Debug.Log($"[WeaponPanel] 武器显示更新成功，当前武器: {currentWeapon.weaponName} (ID: {currentWeaponID})");
        }
        else
        {
            Debug.LogWarning("[WeaponPanel] CurrentWeapon为空，显示默认状态");
            
            // 没有武器时显示默认状态
            if (weaponIcon != null)
            {
                weaponIcon.sprite = defaultWeaponIcon;
                Debug.Log("[WeaponPanel] 显示默认武器图标");
            }

            if (weaponNameText != null)
            {
                weaponNameText.text = "无武器";
                Debug.Log("[WeaponPanel] 显示无武器文本");
            }

            currentWeaponID = "";
            Debug.Log("[WeaponPanel] 重置当前武器ID为空");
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