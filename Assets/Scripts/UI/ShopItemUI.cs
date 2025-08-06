using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// 商店物品UI组件 - 处理单个商店物品的显示和交互
/// </summary>
public class ShopItemUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI组件")]
    [Tooltip("物品图标")]
    public Image itemIcon;
    
    [Tooltip("物品名称")]
    public Text itemName;
    
    [Tooltip("物品描述")]
    public Text itemDescription;
    
    [Tooltip("价格文本")]
    public Text priceText;
    
    [Tooltip("购买按钮")]
    public Button purchaseButton;
    
    [Tooltip("已购买文本")]
    public Text purchaseText;
    
    [Tooltip("稀有度背景")]
    public Image rarityBackground;
    
    [Tooltip("物品类型图标")]
    public Text typeItemText;

    [Header("视觉效果")]
    [Tooltip("正常状态颜色")]
    public Color normalColor = Color.white;
    
    [Tooltip("悬停状态颜色")]
    public Color hoverColor = Color.yellow;
    
    [Tooltip("已购买颜色")]
    public Color purchasedColor = Color.gray;
    
    // 私有变量
    private WeaponShopSystem.ShopItem currentShopItem;
    private int itemIndex;
    private System.Action<int> onPurchaseCallback;
    private bool isSetup = false;

    /// <summary>
    /// 设置商店物品数据
    /// </summary>
    public void SetupItem(WeaponShopSystem.ShopItem shopItem, int index, System.Action<int> purchaseCallback)
    {
        currentShopItem = shopItem;
        itemIndex = index;
        onPurchaseCallback = purchaseCallback;
        isSetup = true;

        UpdateDisplay();
        SetupButton();
    }

    /// <summary>
    /// 清空物品显示
    /// </summary>
    public void ClearItem()
    {
        isSetup = false;
        currentShopItem = null;
        
        // 隐藏所有UI元素
        gameObject.SetActive(false);
    }

    /// <summary>
    /// 更新显示
    /// </summary>
    private void UpdateDisplay()
    {
        if (!isSetup) return;

        gameObject.SetActive(true);

        // 设置基本信息
        if (itemName != null)
            itemName.text = currentShopItem.GetDisplayName();
            
        if (itemDescription != null)
            itemDescription.text = currentShopItem.GetDescription();
            
        if (priceText != null)
            priceText.text = currentShopItem.isPurchased ? "已购买" : $"{currentShopItem.price} 金币";

        // 设置图标
        UpdateIcon();
        
        // 设置类型图标
        UpdateTypeText();
        
        // 设置稀有度背景
        UpdateRarityBackground();
        
        // 设置购买状态
        UpdatePurchaseStatus();
    }

    /// <summary>
    /// 更新图标
    /// </summary>
    private void UpdateIcon()
    {
        if (itemIcon == null) return;

        Sprite iconSprite = null;

        switch (currentShopItem.itemType)
        {
            case WeaponShopSystem.ShopItemType.Weapon:
                var weapon = WeaponUpgradeSystem.Instance?.GetWeaponData(currentShopItem.weaponID);
                iconSprite = weapon?.weaponIcon;
                break;
                
            case WeaponShopSystem.ShopItemType.Upgrade:
                // 使用武器图标或升级图标
                var weaponForUpgrade = WeaponUpgradeSystem.Instance?.GetWeaponData(currentShopItem.weaponID);
                iconSprite = weaponForUpgrade?.weaponIcon;
                break;
                
            case WeaponShopSystem.ShopItemType.Item:
                var itemConfig = ItemManager.Instance?.itemDatabase?.GetItemConfig(currentShopItem.itemID);
                iconSprite = itemConfig?.itemIcon;
                break;
        }

        itemIcon.sprite = iconSprite;
        itemIcon.gameObject.SetActive(iconSprite != null);
    }

    /// <summary>
    /// 更新类型文本
    /// </summary>
    private void UpdateTypeText()
    {
        if (typeItemText == null) return;
        
        switch (currentShopItem.itemType)
        {
            case WeaponShopSystem.ShopItemType.Weapon:
                typeItemText.text = "———武器———";
                break;
            case WeaponShopSystem.ShopItemType.Upgrade:
                typeItemText.text = "———武器升级———";
                break;
            case WeaponShopSystem.ShopItemType.Item:
                typeItemText.text = "———道具———";
                break;
        }

    }

    /// <summary>
    /// 更新稀有度背景
    /// </summary>
    private void UpdateRarityBackground()
    {
        if (rarityBackground == null) return;

        Color bgColor = normalColor;

        if (currentShopItem.itemType == WeaponShopSystem.ShopItemType.Item)
        {
            var itemConfig = ItemManager.Instance?.itemDatabase?.GetItemConfig(currentShopItem.itemID);
            if (itemConfig != null)
            {
                bgColor = GetRarityColor(itemConfig.rarity);
            }
        }
        else if (currentShopItem.itemType == WeaponShopSystem.ShopItemType.Upgrade)
        {
            bgColor = Color.blue; // 升级用蓝色
        }
        else if (currentShopItem.itemType == WeaponShopSystem.ShopItemType.Weapon)
        {
            bgColor = Color.green; // 武器用绿色
        }

        rarityBackground.color = bgColor;
    }

    /// <summary>
    /// 获取稀有度颜色
    /// </summary>
    private Color GetRarityColor(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Common: return new Color(0.8f, 0.8f, 0.8f, 0.3f);      // 灰色
            case ItemRarity.Uncommon: return new Color(0.0f, 1.0f, 0.0f, 0.3f);    // 绿色
            case ItemRarity.Rare: return new Color(0.0f, 0.5f, 1.0f, 0.3f);        // 蓝色
            case ItemRarity.Epic: return new Color(0.8f, 0.0f, 1.0f, 0.3f);        // 紫色
            case ItemRarity.Legendary: return new Color(1.0f, 0.7f, 0.0f, 0.3f);   // 橙色
            default: return normalColor;
        }
    }

    /// <summary>
    /// 更新购买状态
    /// </summary>
    private void UpdatePurchaseStatus()
    {
        bool isPurchased = currentShopItem.isPurchased;
        
        if (purchaseText!= null)
            purchaseText.text = isPurchased ? "已购买" : "购买";           
        if (purchaseButton != null)
            purchaseButton.interactable = !isPurchased && CanAfford();

        // 更新整体颜色
        Color targetColor = isPurchased ? purchasedColor : normalColor;
        if (rarityBackground != null && !isPurchased)
        {
            // 保持稀有度颜色，只调整透明度
            var currentColor = rarityBackground.color;
            rarityBackground.color = new Color(currentColor.r, currentColor.g, currentColor.b, isPurchased ? 0.1f : 0.3f);
        }
    }

    /// <summary>
    /// 检查是否有足够金币购买
    /// </summary>
    private bool CanAfford()
    {
                return WeaponUpgradeSystem.Instance != null &&
               WeaponUpgradeSystem.Instance.HasEnoughCoins(currentShopItem.price);
    }

    /// <summary>
    /// 设置购买按钮
    /// </summary>
    private void SetupButton()
    {
        if (purchaseButton != null)
        {
            purchaseButton.onClick.RemoveAllListeners();
            purchaseButton.onClick.AddListener(OnPurchaseClicked);
        }
    }

    /// <summary>
    /// 购买按钮点击
    /// </summary>
    private void OnPurchaseClicked()
    {
        if (isSetup && !currentShopItem.isPurchased && CanAfford())
        {
            onPurchaseCallback?.Invoke(itemIndex);
        }
    }

    #region 鼠标事件
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            OnPurchaseClicked();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!isSetup || currentShopItem.isPurchased) return;

        // 悬停效果
        if (rarityBackground != null)
        {
            var currentColor = rarityBackground.color;
            rarityBackground.color = new Color(hoverColor.r, hoverColor.g, hoverColor.b, currentColor.a);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!isSetup) return;

        // 恢复正常颜色
        UpdateRarityBackground();
    }
    #endregion

    #region 公共接口
    /// <summary>
    /// 获取当前物品索引
    /// </summary>
    public int GetItemIndex()
    {
        return itemIndex;
    }

    /// <summary>
    /// 获取当前商店物品
    /// </summary>
    public WeaponShopSystem.ShopItem GetShopItem()
    {
        return currentShopItem;
    }

    /// <summary>
    /// 检查是否已设置
    /// </summary>
    public bool IsSetup()
    {
        return isSetup;
    }
    #endregion
} 