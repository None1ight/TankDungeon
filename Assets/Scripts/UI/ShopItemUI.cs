using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 单个商店物品UI组件容器
/// </summary>
public class ShopItemUI : MonoBehaviour
{
    [Header("商品UI组件")]
    [Tooltip("商品名称文本")]
    public Text itemNameText;
    
    [Tooltip("商品价格文本")]  
    public Text itemPriceText;
    
    [Tooltip("商品描述文本")]
    public Text itemDescText;
    
    [Tooltip("商品图标")]
    public Image itemIcon;
    
    [Tooltip("购买按钮")]
    public Button purchaseButton;
    
    [Tooltip("购买按钮文本")]
    public Text buttonText;
    
    [Tooltip("购买后显示的遮罩图像")]
    public Image maskImage;

    
    
    // 私有字段
    private WeaponShopSystem.ShopItem currentItem;
    private System.Action<int> onPurchaseCallback;
    private int itemIndex;
    
    /// <summary>
    /// 初始化商品UI
    /// </summary>
    /// <param name="item">商店物品数据</param>
    /// <param name="index">物品索引</param>
    /// <param name="purchaseCallback">购买回调</param>
    public void SetupItem(WeaponShopSystem.ShopItem item, int index, System.Action<int> purchaseCallback)
    {
        currentItem = item;
        itemIndex = index;
        onPurchaseCallback = purchaseCallback;
        
        // 设置购买按钮事件
        if (purchaseButton != null)
        {
            purchaseButton.onClick.RemoveAllListeners();
            purchaseButton.onClick.AddListener(() => onPurchaseCallback?.Invoke(itemIndex));
        }
        
        UpdateUI();
    }
    
    /// <summary>
    /// 更新UI显示
    /// </summary>
    public void UpdateUI()
    {
        if (currentItem == null) 
        {
            SetVisible(false);
            return;
        }
        
        SetVisible(true);
        
        // 更新商品名称
        if (itemNameText != null)
        {
            itemNameText.text = currentItem.GetDisplayName();
        }
        
        // 更新商品价格
        if (itemPriceText != null)
        {
            bool canAfford = WeaponUpgradeSystem.Instance?.playerCoins >= currentItem.price;
            itemPriceText.text = $"{currentItem.price} 金币";
            itemPriceText.color = canAfford ? Color.white : Color.red;
        }
        
        // 更新商品描述
        if (itemDescText != null)
        {
            itemDescText.text = currentItem.GetDescription();
        }
        
        // 更新商品图标
        UpdateItemIcon();
        
        // 更新购买按钮
        UpdatePurchaseButton();
    }
    
    /// <summary>
    /// 更新商品图标
    /// </summary>
    private void UpdateItemIcon()
    {
        if (itemIcon == null || currentItem == null) return;
        
        Sprite icon = GetItemIcon();
        if (icon != null)
        {
            itemIcon.sprite = icon;
            
            // 如果商品已购买，添加视觉效果
            if (currentItem.isPurchased)
            {
                itemIcon.color = new Color(0.5f, 0.5f, 0.5f, 0.7f);
            }
            else
            {
                itemIcon.color = Color.white;
            }
        }
        else
        {
            itemIcon.sprite = null;
        }
    }
    
    /// <summary>
    /// 更新购买按钮和遮罩状态
    /// </summary>
    private void UpdatePurchaseButton()
    {
        if (purchaseButton == null || currentItem == null) return;
        
        bool canAfford = WeaponUpgradeSystem.Instance?.playerCoins >= currentItem.price;
        bool isPurchased = currentItem.isPurchased;
        
        purchaseButton.interactable = canAfford && !isPurchased;
        
        // 更新按钮文本
        if (buttonText != null)
        {
            buttonText.text = isPurchased ? "已购买" : "购买";
        }
        
        // 更新遮罩显示状态
        if (maskImage != null)
        {
            maskImage.gameObject.SetActive(isPurchased);
        }
    }
    
    /// <summary>
    /// 获取物品图标
    /// </summary>
    /// <returns></returns>
    private Sprite GetItemIcon()
    {
        if (currentItem == null) return null;
        
        switch (currentItem.itemType)
        {
            case WeaponShopSystem.ShopItemType.Weapon:
                if (WeaponUpgradeSystem.Instance != null && !string.IsNullOrEmpty(currentItem.weaponID))
                {
                    var weaponData = WeaponUpgradeSystem.Instance.GetWeaponData(currentItem.weaponID);
                    return weaponData?.weaponIcon;
                }
                break;
                
            case WeaponShopSystem.ShopItemType.Upgrade:
                // 可以在这里添加升级图标逻辑
                return null;
                
            default:
                return null;
        }
        
        return null;
    }
    
    /// <summary>
    /// 设置UI可见性
    /// </summary>
    /// <param name="visible"></param>
    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);
    }
    
    /// <summary>
    /// 清空商品数据
    /// </summary>
    public void ClearItem()
    {
        currentItem = null;
        
        // 隐藏遮罩
        if (maskImage != null)
        {
            maskImage.gameObject.SetActive(false);
        }
        
        SetVisible(false);
    }
    
    /// <summary>
    /// 验证UI组件配置完整性
    /// </summary>
    public bool ValidateComponentsDebug()
    {
        bool isValid = true;
        
        if (itemNameText == null)
        {
            Debug.LogWarning($"商品UI[{name}]: itemNameText 未配置", this);
            isValid = false;
        }
        
        if (itemPriceText == null)
        {
            Debug.LogWarning($"商品UI[{name}]: itemPriceText 未配置", this);
            isValid = false;
        }
        
        if (purchaseButton == null)
        {
            Debug.LogWarning($"商品UI[{name}]: purchaseButton 未配置", this);
            isValid = false;
        }
        
        // maskImage是可选的，但建议配置
        if (maskImage == null)
        {
            Debug.LogWarning($"商品UI[{name}]: maskImage 未配置，建议添加购买遮罩效果", this);
        }
        
        return isValid;
    }
    
    /// <summary>
    /// 获取当前商品信息（调试用）
    /// </summary>
    public string GetCurrentItemInfo()
    {
        if (currentItem == null) return "无商品";
        return $"{currentItem.GetDisplayName()} - {currentItem.price}金币";
    }
} 