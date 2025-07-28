using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 武器系统UI管理器
/// </summary>
public class WeaponUIManager : MonoBehaviour
{
    [Header("UI引用")]
    public TextMeshProUGUI weaponStatusText;
    public TextMeshProUGUI shopStatusText;
    public TextMeshProUGUI coinText;
    public Button refreshShopButton;
    public Button[] shopItemButtons;
    public Button[] weaponSwitchButtons;
    public Button reloadButton;
    
    [Header("进度条")]
    public Slider reloadProgressBar;
    public Image weaponIcon;
    
    private WeaponSystem weaponSystem;
    
    private void Start()
    {
        weaponSystem = FindObjectOfType<WeaponSystem>();
        InitializeUI();
    }
    
    private void InitializeUI()
    {
        // 设置按钮事件
        if (refreshShopButton != null)
        {
            refreshShopButton.onClick.AddListener(() => 
            {
                WeaponShopSystem.Instance?.RefreshShopWithCost();
                UpdateShopDisplay();
            });
        }
        
        if (reloadButton != null)
        {
            reloadButton.onClick.AddListener(() => 
            {
                weaponSystem?.StartReload();
            });
        }
        
        // 设置商店物品按钮
        for (int i = 0; i < shopItemButtons.Length; i++)
        {
            int index = i; // 避免闭包问题
            if (shopItemButtons[i] != null)
            {
                shopItemButtons[i].onClick.AddListener(() => 
                {
                    PurchaseShopItem(index);
                });
            }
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
        UpdateShopDisplay();
        UpdateCoinDisplay();
        UpdateReloadProgress();
        HandleInput();
    }
    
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
    
    private void UpdateShopDisplay()
    {
        if (WeaponShopSystem.Instance != null && shopStatusText != null)
        {
            shopStatusText.text = WeaponShopSystem.Instance.GetShopStatusText();
        }
        
        // 更新商店物品按钮状态
        if (WeaponShopSystem.Instance != null)
        {
            var shopItems = WeaponShopSystem.Instance.currentShopItems;
            for (int i = 0; i < shopItemButtons.Length; i++)
            {
                if (shopItemButtons[i] != null)
                {
                    bool hasItem = i < shopItems.Count;
                    shopItemButtons[i].gameObject.SetActive(hasItem);
                    
                    if (hasItem)
                    {
                        var item = shopItems[i];
                        bool canAfford = WeaponUpgradeSystem.Instance.playerCoins >= item.price;
                        bool isPurchased = item.isPurchased;
                        
                        shopItemButtons[i].interactable = canAfford && !isPurchased;
                        
                        // 更新按钮文本
                        var buttonText = shopItemButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                        if (buttonText != null)
                        {
                            if (isPurchased)
                            {
                                buttonText.text = "已购买";
                            }
                            else
                            {
                                buttonText.text = $"购买 ({item.price})";
                            }
                        }
                    }
                }
            }
        }
    }
    
    private void UpdateCoinDisplay()
    {
        if (coinText != null && WeaponUpgradeSystem.Instance != null)
        {
            coinText.text = $"金币: {WeaponUpgradeSystem.Instance.playerCoins}";
        }
    }
    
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
        
        // 商店快捷键
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            ToggleShopDisplay();
        }
    }
    
    private void SwitchWeapon(int weaponIndex)
    {
        if (weaponSystem != null)
        {
            weaponSystem.SwitchWeapon(weaponIndex);
        }
    }
    
    private void PurchaseShopItem(int itemIndex)
    {
        if (WeaponShopSystem.Instance != null)
        {
            bool success = WeaponShopSystem.Instance.PurchaseItem(itemIndex);
            if (success)
            {
                UpdateShopDisplay();
                UpdateCoinDisplay();
                
                // 播放购买音效
                AudioManager.Instance?.PlaySound("Purchase");
            }
            else
            {
                // 播放失败音效
                AudioManager.Instance?.PlaySound("PurchaseFailed");
            }
        }
    }
    
    private void ToggleShopDisplay()
    {
        if (shopStatusText != null)
        {
            bool isActive = shopStatusText.gameObject.activeSelf;
            shopStatusText.gameObject.SetActive(!isActive);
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
        
        hint += "\n鼠标滚轮或数字键切换\nR键装弹，右键瞄准\nTab键打开商店";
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