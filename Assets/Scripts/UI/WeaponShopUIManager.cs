using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;

/// <summary>
/// 商店系统UI管理器（本地玩家专用）
/// - 只响应本地玩家输入和按钮
/// - 不通过网络影响其他玩家的面板开关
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

    // 本地玩家判定辅助：商店UI应该允许每个客户端独立操作
    private bool IsLocalContext()
    {
        // 商店UI应该是纯本地的，每个客户端都应该能操作自己的界面
        // 不管是否有PhotonView，都允许本地操作
        var pv = GetComponentInParent<PhotonView>();
        if (pv != null)
        {
            bool isMine = pv.IsMine;
            // Debug.Log($"[WeaponShopUIManager] 找到PhotonView，IsMine: {isMine}, " +
            //        $"IsConnected: {PhotonNetwork.IsConnected}, InRoom: {PhotonNetwork.InRoom}, " +
             //        $"IsMasterClient: {PhotonNetwork.IsMasterClient}");
            
            // 关键修复：商店UI不应该受PhotonView的IsMine限制
            // 每个客户端都应该能操作自己的商店界面
            // Debug.Log("[WeaponShopUIManager] 商店UI允许所有客户端本地操作，忽略PhotonView.IsMine检查");
            return true;
        }
        
        // 如果没有PhotonView，这可能是全局UI组件
       // Debug.Log($"[WeaponShopUIManager] 未找到PhotonView，允许本地操作。" +
          //   $"网络状态 - IsConnected: {PhotonNetwork.IsConnected}, InRoom: {PhotonNetwork.InRoom}");
        return true;
    }

    private void Start()
    {
        InitializeUI();
    }

    /// <summary>
    /// 初始化UI
    /// </summary>
    public void InitializeUI()
    {
        // 设置刷新商店按钮事件（仅本地）
        if (refreshShopButton != null)
        {
            refreshShopButton.onClick.RemoveAllListeners();
            refreshShopButton.onClick.AddListener(() =>
            {
                if (!IsLocalContext()) return;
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
                if (!IsLocalContext()) return;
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
        // 只在商店可见时，按需刷新本地UI
        if (isShopDisplayed)
        {
            UpdateShopDisplay();
            UpdateCoinDisplay();
        }

        // 仅本地玩家处理输入
        if (IsLocalContext())
        {
            HandleInput();
        }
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
    /// 处理输入（仅本地生效）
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
    /// 购买商店物品（仅本地触发购买请求，由系统自身决定是否网络同步交易）
    /// </summary>
    public void PurchaseShopItem(int itemIndex)
    {
        if (!IsLocalContext()) return;

        if (WeaponShopSystem.Instance != null)
        {
            bool success = WeaponShopSystem.Instance.PurchaseItem(itemIndex);
            if (success)
            {
                UpdateShopDisplay();
                UpdateCoinDisplay();
                AudioManager.Instance?.PlaySound("Purchase");
                UIManager.Instance?.ShowNotification("购买成功！");
            }
            else
            {
                AudioManager.Instance?.PlaySound("PurchaseFailed");
                UIManager.Instance?.ShowNotification("购买失败：金币不足或物品已售出");
            }
        }
    }

    /// <summary>
    /// 切换商店显示（仅本地）
    /// </summary>
    public void ToggleShopDisplay()
    {
        Debug.Log($"[WeaponShopUIManager] ToggleShopDisplay 被调用，IsLocalContext: {IsLocalContext()}");
        
        if (!IsLocalContext()) 
        {
            Debug.LogWarning("[WeaponShopUIManager] IsLocalContext 返回 false，操作被阻止");
            return;
        }

        isShopDisplayed = !isShopDisplayed;
        Debug.Log($"[WeaponShopUIManager] 商店显示状态切换为: {isShopDisplayed}");
        
        if (shopUIPanel != null)
        {
            shopUIPanel.SetActive(isShopDisplayed);
            Debug.Log($"[WeaponShopUIManager] 商店面板激活状态设置为: {isShopDisplayed}");
        }
        else
        {
            Debug.LogError("[WeaponShopUIManager] shopUIPanel 为 null！");
        }

        if (isShopDisplayed)
        {
            UpdateShopDisplay();
        }
        else
        {
            // 商店关闭时，仅通知本地触发器
            NotifyShopTriggers();
        }
    }

    /// <summary>
    /// 显示商店（仅本地）
    /// </summary>
    public void ShowShop()
    {
        if (!IsLocalContext()) return;
        isShopDisplayed = true;
        if (shopUIPanel != null)
        {
            shopUIPanel.SetActive(true);
            UpdateShopDisplay();
        }
    }

    /// <summary>
    /// 隐藏商店（仅本地）
    /// </summary>
    public void HideShop()
    {
        if (!IsLocalContext()) return;
        isShopDisplayed = false;
        if (shopUIPanel != null)
        {
            shopUIPanel.SetActive(false);
        }
        NotifyShopTriggers();
    }

    /// <summary>
    /// 通知本地商店触发器商店已关闭（不影响他人）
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

    public void ShowPurchaseSuccessNotification(string itemName)
    {
        UIManager.Instance?.ShowNotification($"购买成功: {itemName}");
    }

    public void ShowPurchaseFailedNotification(string reason)
    {
        UIManager.Instance?.ShowNotification($"购买失败: {reason}");
    }

    public string GetShopStatusText()
    {
        return WeaponShopSystem.Instance?.GetShopStatusText() ?? "商店系统未初始化";
    }

    public bool IsShopDisplayed()
    {
        return isShopDisplayed;
    }
}