using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 商店系统UI管理器
/// </summary>
public class WeaponShopUIManager : MonoBehaviour
{
    [Header("武器商店UI引用")]
    public Text WeaponShopStatusText;
    public Text coinText;
    public Button refreshShopButton;
    public Button[] shopItemButtons;
    
    private void Start()
    {
        InitializeUI();
    }
    
    /// <summary>
    /// 初始化UI
    /// </summary>
    private void InitializeUI()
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
            int index = i; // 避免闭包问题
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
    private void UpdateShopDisplay()
    {
        if (WeaponShopSystem.Instance != null && WeaponShopStatusText != null)
        {
            WeaponShopStatusText.text = WeaponShopSystem.Instance.GetShopStatusText();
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
    
    /// <summary>
    /// 更新金币显示
    /// </summary>
    private void UpdateCoinDisplay()
    {
        if (coinText != null && WeaponUpgradeSystem.Instance != null)
        {
            coinText.text = $"金币: {WeaponUpgradeSystem.Instance.playerCoins}";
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
    
    /// <summary>
    /// 切换商店显示
    /// </summary>
    private void ToggleShopDisplay()
    {
        if (WeaponShopStatusText != null)
        {
            bool isActive = WeaponShopStatusText.gameObject.activeSelf;
            WeaponShopStatusText.gameObject.SetActive(!isActive);
        }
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
        
        // TODO: 实现实际的UI通知效果
    }
    
    /// <summary>
    /// 显示购买失败通知
    /// </summary>
    public void ShowPurchaseFailedNotification(string reason)
    {
        Debug.Log($"购买失败: {reason}");
        
        // TODO: 实现实际的UI通知效果
    }
} 