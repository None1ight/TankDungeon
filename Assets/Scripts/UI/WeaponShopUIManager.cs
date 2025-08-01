using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 商店系统UI管理器
/// </summary>
public class WeaponShopUIManager : MonoBehaviour
{
    [Header("商店UI面板")]
    public GameObject shopUIPanel;             // 商店UI面板
    public Text shopStatusText;                // 商店状态文本
    public Button[] shopItemButtons;           // 商店物品按钮
    public Text[] shopItemTexts;               // 商店物品文本
    public Text playerCoinsText;               // 玩家金币文本
    public Button refreshShopButton;           // 刷新商店按钮
    
    [Header("商店状态")]
    private bool isShopDisplayed = false;      // 商店显示状态
    
    [Header("UI配置引用")]
    public UIPrefabConfig uiPrefabConfig;      // UI预制体配置
    
    private void Start()
    {
        InitializeUI();
    }
    
    /// <summary>
    /// 初始化UI
    /// </summary>
    public void InitializeUI()
    {
        // 设置刷新商店按钮事件
        if (refreshShopButton != null)
        {
            refreshShopButton.onClick.AddListener(() => 
            {
                WeaponShopSystem.Instance?.RefreshShopWithCost();
                UpdateShopDisplay();
            });
        }
        
        // 设置商店物品按钮
        for (int i = 0; i < shopItemButtons.Length; i++)
        {
            int index = i; 
            if (shopItemButtons[i] != null)
            {
                shopItemButtons[i].onClick.AddListener(() => 
                {
                    PurchaseShopItem(index);
                });
            }
        }
    }
    
    private void Update()
    {
        UpdateShopDisplay();
        UpdateCoinDisplay();
        HandleInput();
    }
    
    /// <summary>
    /// 更新商店显示
    /// </summary>
    public void UpdateShopDisplay()
    {
        if (WeaponShopSystem.Instance == null) return;
        
        // 更新商店状态文本
        if (shopStatusText != null)
        {
            shopStatusText.text = WeaponShopSystem.Instance.GetShopStatusText();
        }
        
        // 如果有UI配置，使用动态创建的商店物品
        if (uiPrefabConfig != null && uiPrefabConfig.shopItemPrefab != null)
        {
            UpdateShopDisplayWithPrefabs();
        }
        else
        {
            // 使用传统的按钮数组方式
            UpdateShopDisplayTraditional();
        }
    }
    
    /// <summary>
    /// 使用预制体动态创建商店显示
    /// </summary>
    private void UpdateShopDisplayWithPrefabs()
    {
        var shopItems = WeaponShopSystem.Instance.currentShopItems;
        
        // 清理现有的商店物品UI
        if (shopUIPanel != null)
        {
            var existingItems = shopUIPanel.GetComponentsInChildren<Button>();
            foreach (var item in existingItems)
            {
                if (item.name.Contains("ShopItem"))
                {
                    Destroy(item.gameObject);
                }
            }
        }
        
        // 创建新的商店物品UI
        Transform parent = shopUIPanel?.transform ?? transform;
        for (int i = 0; i < shopItems.Count; i++)
        {
            var shopItem = shopItems[i];
            GameObject itemUI = CreateShopItemUI(parent, shopItem);
            
            if (itemUI != null)
            {
                itemUI.name = $"ShopItem_{i}";
                
                // 设置购买逻辑
                var button = itemUI.GetComponent<Button>();
                if (button != null)
                {
                    int itemIndex = i; // 捕获索引
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => PurchaseShopItem(itemIndex));
                    
                    // 设置按钮可交互性
                    button.interactable = !shopItem.isPurchased && 
                        (WeaponUpgradeSystem.Instance?.playerCoins ?? 0) >= shopItem.price;
                }
            }
        }
    }
    
    /// <summary>
    /// 传统方式更新商店显示
    /// </summary>
    private void UpdateShopDisplayTraditional()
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
                    bool canAfford = WeaponUpgradeSystem.Instance?.playerCoins >= item.price;
                    bool isPurchased = item.isPurchased;
                    
                    shopItemButtons[i].interactable = canAfford && !isPurchased;
                    
                    // 更新按钮文本
                    if (i < shopItemTexts.Length && shopItemTexts[i] != null)
                    {
                        shopItemTexts[i].text = $"{item.GetDisplayName()}\n价格: {item.price}\n{item.GetDescription()}";
                    }
                    
                    // 更新文本
                    var buttonText = shopItemButtons[i].GetComponentInChildren<Text>();
                    if (buttonText != null)
                    {
                        buttonText.text = isPurchased ? "已购买" : $"购买 ({item.price})";
                    }
                }
            }
        }
    }
    
    /// <summary>
    /// 更新金币显示
    /// </summary>
    public void UpdateCoinDisplay()
    {
        if (playerCoinsText != null && WeaponUpgradeSystem.Instance != null)
        {
            playerCoinsText.text = $"金币: {WeaponUpgradeSystem.Instance.playerCoins}";
        }
    }
    
    /// <summary>
    /// 处理输入
    /// </summary>
    private void HandleInput()
    {
        // 商店快捷键
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            ToggleShopDisplay();
        }
    }
    
    /// <summary>
    /// 购买商店物品
    /// </summary>
    public void PurchaseShopItem(int itemIndex)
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
                
                // 通知UIManager显示购买成功
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowNotification("购买成功！");
                }
            }
            else
            {
                // 播放失败音效
                AudioManager.Instance?.PlaySound("PurchaseFailed");
                
                // 通知UIManager显示购买失败
                if (UIManager.Instance != null)
                {
                    UIManager.Instance.ShowNotification("购买失败：金币不足或物品已售出");
                }
            }
        }
    }
    
    /// <summary>
    /// 切换商店显示
    /// </summary>
    public void ToggleShopDisplay()
    {
        isShopDisplayed = !isShopDisplayed;
        
        if (shopUIPanel != null)
        {
            shopUIPanel.SetActive(isShopDisplayed);
        }
        
        if (isShopDisplayed)
        {
            UpdateShopDisplay();
        }
    }
    
    /// <summary>
    /// 显示商店
    /// </summary>
    public void ShowShop()
    {
        isShopDisplayed = true;
        if (shopUIPanel != null)
        {
            shopUIPanel.SetActive(true);
            UpdateShopDisplay();
        }
    }
    
    /// <summary>
    /// 隐藏商店
    /// </summary>
    public void HideShop()
    {
        isShopDisplayed = false;
        if (shopUIPanel != null)
        {
            shopUIPanel.SetActive(false);
        }
    }
    
    /// <summary>
    /// 动态创建商店物品UI
    /// </summary>
    public GameObject CreateShopItemUI(Transform parent, WeaponShopSystem.ShopItem shopItem)
    {
        if (uiPrefabConfig?.shopItemPrefab == null)
        {
            Debug.LogError("商店物品预制体未配置");
            return null;
        }
        
        GameObject itemUI = Instantiate(uiPrefabConfig.shopItemPrefab, parent);
        
        // 配置商店物品UI
        var itemText = itemUI.GetComponentInChildren<Text>();
        if (itemText != null)
        {
            itemText.text = $"{shopItem.GetDisplayName()}\n价格: {shopItem.price}\n{shopItem.GetDescription()}";
        }
        
        var itemButton = itemUI.GetComponent<Button>();
        if (itemButton != null)
        {
            itemButton.onClick.AddListener(() => {
                Debug.Log($"点击购买: {shopItem.GetDisplayName()}");
            });
        }
        
        return itemUI;
    }
    
    /// <summary>
    /// 获取商店提示文本
    /// </summary>
    public string GetShopHint()
    {
        return "商店操作:\nTab键打开/关闭商店\n点击物品购买\n点击刷新按钮刷新商店";
    }
    
    /// <summary>
    /// 显示购买成功通知
    /// </summary>
    public void ShowPurchaseSuccessNotification(string itemName)
    {
        Debug.Log($"购买成功: {itemName}");
        
        // 通知UIManager显示通知
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowNotification($"购买成功: {itemName}");
        }
    }
    
    /// <summary>
    /// 显示购买失败通知
    /// </summary>
    public void ShowPurchaseFailedNotification(string reason)
    {
        Debug.Log($"购买失败: {reason}");
        
        // 通知UIManager显示通知
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowNotification($"购买失败: {reason}");
        }
    }
    
    /// <summary>
    /// 获取商店状态文本
    /// </summary>
    public string GetShopStatusText()
    {
        return WeaponShopSystem.Instance?.GetShopStatusText() ?? "商店系统未初始化";
    }
    
    /// <summary>
    /// 检查商店是否显示
    /// </summary>
    public bool IsShopDisplayed()
    {
        return isShopDisplayed;
    }
} 