using UnityEngine;

[CreateAssetMenu(fileName = "UIPrefabConfig", menuName = "UI/UI Prefab Configuration")]
public class UIPrefabConfig : ScriptableObject
{
    [Header("商店UI预制体")]
    public GameObject shopPanelPrefab;         // 商店面板预制体
    public GameObject shopItemPrefab;          // 商店物品预制体
    public GameObject shopItemButtonPrefab;    // 商店物品按钮预制体
    
    [Header("武器UI预制体")]
    public GameObject weaponSlotPrefab;        // 武器槽预制体
    public GameObject weaponIconPrefab;        // 武器图标预制体
    public GameObject weaponInfoPrefab;        // 武器信息预制体
    public GameObject reloadProgressPrefab;    // 装弹进度预制体
    
    [Header("升级UI预制体")]
    public GameObject upgradeOptionPrefab;     // 升级选项预制体
    public GameObject upgradeProgressPrefab;   // 升级进度预制体
    public GameObject upgradeStatPrefab;       // 升级属性预制体
    
    [Header("通知UI预制体")]
    public GameObject notificationPrefab;      // 通知预制体
    public GameObject weaponUnlockPrefab;      // 武器解锁通知预制体
    public GameObject upgradeNotifyPrefab;     // 升级通知预制体
    public GameObject damageNumberPrefab;      // 伤害数字预制体
    
    [Header("HUD UI预制体")]
    public GameObject healthBarPrefab;         // 生命条预制体
    public GameObject minimapPrefab;           // 小地图预制体
    public GameObject crosshairPrefab;         // 准星预制体
    public GameObject interactionPromptPrefab; // 交互提示预制体
    
    [Header("菜单UI预制体")]
    public GameObject pauseMenuPrefab;         // 暂停菜单预制体
    public GameObject settingsMenuPrefab;      // 设置菜单预制体
    public GameObject loadingScreenPrefab;     // 加载界面预制体
    
    /// <summary>
    /// 创建默认配置
    /// </summary>
    public static UIPrefabConfig CreateDefaultConfig()
    {
        var config = CreateInstance<UIPrefabConfig>();
        
        // 这里可以设置默认的预制体路径或引用
        // 在实际使用时，需要在Unity编辑器中手动分配预制体引用
        
        return config;
    }
    
    /// <summary>
    /// 验证配置完整性
    /// </summary>
    public bool ValidateConfig()
    {
        bool isValid = true;
        
        // 检查关键预制体是否已分配
        if (shopPanelPrefab == null)
        {
            Debug.LogWarning("商店面板预制体未分配");
            isValid = false;
        }
        
        if (weaponSlotPrefab == null)
        {
            Debug.LogWarning("武器槽预制体未分配");
            isValid = false;
        }
        
        if (upgradeOptionPrefab == null)
        {
            Debug.LogWarning("升级选项预制体未分配");
            isValid = false;
        }
        
        if (notificationPrefab == null)
        {
            Debug.LogWarning("通知预制体未分配");
            isValid = false;
        }
        
        return isValid;
    }
} 