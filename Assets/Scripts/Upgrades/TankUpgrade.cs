using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class TankUpgrade
{
    [Header("升级信息")]
    public string upgradeName;
    public string description;
    public Sprite icon;
    public int cost = 100;
    
    [Header("升级类型")]
    public UpgradeType type;
    public float value = 1f;
    
    [Header("升级限制")]
    public int maxLevel = 5;
    public int currentLevel = 0;
    
    [Header("视觉效果")]
    public GameObject upgradeEffect;
    public AudioClip upgradeSound;
    
    public enum UpgradeType
    {
        Damage,         // 伤害提升
        Speed,          // 移动速度提升
        FireRate,       // 射击速度提升
        Health,         // 生命值提升
        Armor,          // 护甲提升
        Range,          // 射击范围提升
        ReloadSpeed,    // 装弹速度提升
        SpecialAbility  // 特殊能力
    }
    /// <summary>
    /// 初始化
    /// </summary>
    public TankUpgrade(string name, string desc, UpgradeType upgradeType, float upgradeValue)
    {
        upgradeName = name;
        description = desc;
        type = upgradeType;
        value = upgradeValue;
    }
    
    /// <summary>
    /// 是否可以升级
    /// </summary>
    public bool CanUpgrade()
    {
        return currentLevel < maxLevel;
    }
    
    /// <summary>
    /// 应用升级
    /// </summary>
    public void ApplyUpgrade(PlayerController player)
    {
        if (!CanUpgrade()) return;
        
        currentLevel++;
        
        switch (type)
        {
            case UpgradeType.Damage:
                player.upgrades.damageMultiplier += value;
                break;
            case UpgradeType.Speed:
                player.upgrades.speedMultiplier += value;
                break;
            case UpgradeType.FireRate:
                player.upgrades.fireRateMultiplier += value;
                break;
            case UpgradeType.Health:
                player.upgrades.healthMultiplier += value;
                break;
        }
        
        // 播放升级效果
        if (upgradeEffect != null)
        {
            GameObject effect = Object.Instantiate(upgradeEffect, player.transform.position, Quaternion.identity);
            Object.Destroy(effect, 2f);
        }
        
        // 播放升级音效
        if (upgradeSound != null)
        {
            AudioManager.Instance?.PlaySound("PowerUp");
        }
    }
    
    /// <summary>
    /// 获取升级描述
    /// </summary>
    public string GetUpgradeDescription()
    {
        string levelText = currentLevel > 0 ? $" (等级 {currentLevel}/{maxLevel})" : "";
        return $"{description}{levelText}";
    }
}

// 升级管理器
public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance { get; private set; }
    
    [Header("可用升级")]
    public List<TankUpgrade> availableUpgrades = new List<TankUpgrade>();
    
    [Header("升级UI")]
    public GameObject upgradeUIPrefab;
    public Transform upgradeUIContainer;
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeUpgrades();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    /// <summary>
    /// 初始化升级
    /// </summary>
    private void InitializeUpgrades()
    {
        // 初始化基础升级
        availableUpgrades.Add(new TankUpgrade("火力增强", "增加坦克伤害", TankUpgrade.UpgradeType.Damage, 0.2f));
        availableUpgrades.Add(new TankUpgrade("引擎升级", "提升移动速度", TankUpgrade.UpgradeType.Speed, 0.15f));
        availableUpgrades.Add(new TankUpgrade("快速装弹", "提升射击速度", TankUpgrade.UpgradeType.FireRate, 0.1f));
        availableUpgrades.Add(new TankUpgrade("装甲强化", "增加生命值", TankUpgrade.UpgradeType.Health, 0.25f));
        availableUpgrades.Add(new TankUpgrade("精准瞄准", "提升射击精度", TankUpgrade.UpgradeType.Range, 0.1f));
    }
    
    /// <summary>
    /// 获取随机升级
    /// </summary>
    public List<TankUpgrade> GetRandomUpgrades(int count = 3)
    {
        List<TankUpgrade> randomUpgrades = new List<TankUpgrade>();
        List<TankUpgrade> available = new List<TankUpgrade>(availableUpgrades);
        
        // 过滤掉已达到最大等级的升级
        available.RemoveAll(upgrade => !upgrade.CanUpgrade());
        
        for (int i = 0; i < count && available.Count > 0; i++)
        {
            int randomIndex = Random.Range(0, available.Count);
            randomUpgrades.Add(available[randomIndex]);
            available.RemoveAt(randomIndex);
        }
        
        return randomUpgrades;
    }
    
    /// <summary>
    /// 显示升级UI
    /// </summary>
    public void ShowUpgradeUI(PlayerController player)
    {
        if (upgradeUIPrefab == null || upgradeUIContainer == null) return;
        
        // 清除现有UI
        foreach (Transform child in upgradeUIContainer)
        {
            Destroy(child.gameObject);
        }
        
        // 获取随机升级选项
        List<TankUpgrade> upgrades = GetRandomUpgrades(3);
        
        // 创建升级UI
        foreach (var upgrade in upgrades)
        {
            GameObject upgradeUI = Instantiate(upgradeUIPrefab, upgradeUIContainer);
            UpgradeUIElement uiElement = upgradeUI.GetComponent<UpgradeUIElement>();
            
            if (uiElement != null)
            {
                uiElement.Initialize(upgrade, player);
            }
        }
        
        // 显示UI
        upgradeUIContainer.gameObject.SetActive(true);
    }
    
    /// <summary>
    /// 隐藏升级UI
    /// </summary>
    public void HideUpgradeUI()
    {
        if (upgradeUIContainer != null)
        {
            upgradeUIContainer.gameObject.SetActive(false);
        }
    }
}

// 升级UI元素
public class UpgradeUIElement : MonoBehaviour
{
    [Header("UI组件")]
    public Text upgradeNameText;
    public Text descriptionText;
    public Image iconImage;
    public Button upgradeButton;
    
    private TankUpgrade upgrade;
    private PlayerController player;
    
    /// <summary>
    /// 初始化
    /// </summary>
    public void Initialize(TankUpgrade tankUpgrade, PlayerController playerController)
    {
        upgrade = tankUpgrade;
        player = playerController;
        
        // 更新UI显示
        if (upgradeNameText != null)
        {
            upgradeNameText.text = upgrade.upgradeName;
        }
        
        if (descriptionText != null)
        {
            descriptionText.text = upgrade.GetUpgradeDescription();
        }
        
        if (iconImage != null && upgrade.icon != null)
        {
            iconImage.sprite = upgrade.icon;
        }
        
        // 设置按钮事件
        if (upgradeButton != null)
        {
            upgradeButton.onClick.RemoveAllListeners();
            upgradeButton.onClick.AddListener(OnUpgradeButtonClicked);
        }
    }
    
    /// <summary>
    /// 升级按钮点击
    /// </summary>
    private void OnUpgradeButtonClicked()
    {
        if (upgrade != null && player != null)
        {
            upgrade.ApplyUpgrade(player);
            
            // 隐藏升级UI
            UpgradeManager.Instance?.HideUpgradeUI();
            
            // 继续游戏
            GameManager.Instance?.SetGameState(GameManager.GameState.Playing);
        }
    }
} 