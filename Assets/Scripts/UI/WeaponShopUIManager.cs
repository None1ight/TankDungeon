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
    public Text playerCoinsText;               // 玩家金币文本
    public Button refreshShopButton;           // 刷新商店按钮
    public Button closePanelButton;           // 关闭面板按钮

    [Header("商店物品UI容器")]
    [Tooltip("每个商品的UI容器组件，直接拖拽包含所有UI元素的GameObject")]
    public ShopItemUI[] shopItemUIContainers;  // 商品UI容器数组

    [Header("商店状态")]
    private bool isShopDisplayed = false;      // 商店显示状态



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

            refreshShopButton.onClick.RemoveAllListeners();
            refreshShopButton.onClick.AddListener(() =>
            {
                WeaponShopSystem.Instance?.RefreshShopWithCost();
                UpdateShopDisplay();
            });
        }

        if (closePanelButton != null)
        {
            // 先清除已有的监听器，避免重复添加
            closePanelButton.onClick.RemoveAllListeners();
            closePanelButton.onClick.AddListener(() =>
            {
                HideShop();
            });
        }

        // 初始化商品UI容器
        if (shopItemUIContainers != null)
        {
            for (int i = 0; i < shopItemUIContainers.Length; i++)
            {
                if (shopItemUIContainers[i] != null)
                {
                    // 清空初始状态
                    shopItemUIContainers[i].ClearItem();
                }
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

        // 使用传统的按钮数组方式
        UpdateShopDisplayTraditional();
    }



    /// <summary>
    /// 使用容器方式更新商店显示
    /// </summary>
    private void UpdateShopDisplayTraditional()
    {
        var shopItems = WeaponShopSystem.Instance.currentShopItems;

        if (shopItemUIContainers == null || shopItemUIContainers.Length == 0)
        {
            Debug.LogWarning("商店物品UI容器未配置");
            return;
        }

        for (int i = 0; i < shopItemUIContainers.Length; i++)
        {
            if (shopItemUIContainers[i] != null)
            {
                if (i < shopItems.Count)
                {
                    // 设置商品数据并更新UI
                    shopItemUIContainers[i].SetupItem(shopItems[i], i, PurchaseShopItem);
                }
                else
                {
                    // 清空没有商品的槽位
                    shopItemUIContainers[i].ClearItem();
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
        else
        {
            // 商店关闭时通知触发器
            NotifyShopTriggers();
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
        
        // 通知所有商店触发器商店已关闭
        NotifyShopTriggers();
    }
    
    /// <summary>
    /// 通知所有商店触发器商店已关闭
    /// </summary>
    private void NotifyShopTriggers()
    {
        var shopTriggers = FindObjectsOfType<ShopTrigger>();
        foreach (var trigger in shopTriggers)
        {
            if (trigger != null)
            {
                trigger.OnShopClosed();
            }
        }
    }




    /// <summary>
    /// 验证UI组件配置完整性
    /// </summary>
    public bool ValidateUIComponents()
    {
        bool isValid = true;

        if (shopUIPanel == null)
        {
            Debug.LogWarning("商店UI面板未配置");
            isValid = false;
        }

        if (shopItemUIContainers == null || shopItemUIContainers.Length == 0)
        {
            Debug.LogWarning("商店物品UI容器数组未配置");
            isValid = false;
        }
        else
        {
            // 检查每个容器的配置
            for (int i = 0; i < shopItemUIContainers.Length; i++)
            {
                if (shopItemUIContainers[i] == null)
                {
                    Debug.LogWarning($"商店物品UI容器[{i}]未配置");
                    isValid = false;
                }
            }
        }

        return isValid;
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