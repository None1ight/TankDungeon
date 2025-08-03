using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 武器系统统一管理器
/// 负责初始化和协调所有武器相关的系统
/// </summary>
public class WeaponSystemManager : MonoBehaviour
{
    public static WeaponSystemManager Instance { get; private set; }
    
    [Header("武器系统组件")]
    public WeaponUpgradeSystem weaponUpgradeSystem;
    public WeaponShopSystem weaponShopSystem;
    public BulletPrefabManager bulletPrefabManager;
    
    [Header("初始化设置")]
    public bool enableTestMode = false;
    public int startingCoins = 100;
    public bool unlockStartingWeapons = true;
    public List<string> startingWeaponIDs = new List<string> { "pistol_standard" };
    
    [Header("武器数据配置")]
    public bool autoCreateWeaponData = true;
    
    private bool isInitialized = false;
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            //DontDestroyOnLoad(gameObject);
            Debug.Log("WeaponSystemManager 初始化");
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }
    
    private void Start()
    {
        InitializeWeaponSystem();
    }
    
    /// <summary>
    /// 初始化整个武器系统
    /// </summary>
    public void InitializeWeaponSystem()
    {
        if (isInitialized) return;
        
        Debug.Log("=== 开始初始化武器系统 ===");
        
        // 等待其他管理器初始化
        StartCoroutine(InitializeSystemCoroutine());
    }
    
    private System.Collections.IEnumerator InitializeSystemCoroutine()
    {
        // 等待一帧确保所有Awake完成
        yield return null;
        
        // 1. 确保武器升级系统存在
        if (weaponUpgradeSystem == null)
        {
            weaponUpgradeSystem = FindObjectOfType<WeaponUpgradeSystem>();
            if (weaponUpgradeSystem == null)
            {
                GameObject upgradeSystemObj = new GameObject("WeaponUpgradeSystem");
                upgradeSystemObj.transform.SetParent(transform);
                weaponUpgradeSystem = upgradeSystemObj.AddComponent<WeaponUpgradeSystem>();
                Debug.Log("自动创建 WeaponUpgradeSystem");
            }
        }
        
        // 2. 确保武器商店系统存在
        if (weaponShopSystem == null)
        {
            weaponShopSystem = FindObjectOfType<WeaponShopSystem>();
            if (weaponShopSystem == null)
            {
                GameObject shopSystemObj = new GameObject("WeaponShopSystem");
                shopSystemObj.transform.SetParent(transform);
                weaponShopSystem = shopSystemObj.AddComponent<WeaponShopSystem>();
                Debug.Log("自动创建 WeaponShopSystem");
            }
        }
        
        // 3. 确保子弹预制体管理器存在
        if (bulletPrefabManager == null)
        {
            bulletPrefabManager = FindObjectOfType<BulletPrefabManager>();
            if (bulletPrefabManager == null)
            {
                // 先检查GameManager是否已经创建了
                if (GameManager.Instance != null && GameManager.Instance.bulletPrefabManager != null)
                {
                    bulletPrefabManager = GameManager.Instance.bulletPrefabManager;
                }
                else
                {
                    GameObject bulletManagerObj = new GameObject("BulletPrefabManager");
                    bulletManagerObj.transform.SetParent(transform);
                    bulletPrefabManager = bulletManagerObj.AddComponent<BulletPrefabManager>();
                    Debug.Log("WeaponSystemManager自动创建 BulletPrefabManager");
                }
            }
        }
        
        // 等待系统组件初始化
        yield return new WaitForFixedUpdate();
        
        // 4. 创建武器数据
        if (autoCreateWeaponData)
        {
            CreateDefaultWeaponData();
        }
        
        // 5. 为武器配置子弹预制体
        SetupWeaponBulletPrefabs();
        
        // 6. 设置起始状态
        SetupInitialState();
        
        // 7. 为现有玩家添加武器系统
        SetupExistingPlayers();
        
        isInitialized = true;
        Debug.Log("=== 武器系统初始化完成 ===");
    }
    
    /// <summary>
    /// 创建默认武器数据
    /// </summary>
    private void CreateDefaultWeaponData()
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        // 如果武器升级系统已经有武器数据，就不重新创建了
        if (WeaponUpgradeSystem.Instance.allWeapons.Count > 0)
        {
            Debug.Log($"武器数据已存在，共 {WeaponUpgradeSystem.Instance.allWeapons.Count} 种武器");
            return;
        }
        
        // 尝试从WeaponDatabase加载数据
        if (WeaponUpgradeSystem.Instance.weaponDatabase != null)
        {
            WeaponUpgradeSystem.Instance.allWeapons = WeaponUpgradeSystem.Instance.weaponDatabase.ToWeaponDataList();
            Debug.Log($"从武器数据库加载了 {WeaponUpgradeSystem.Instance.allWeapons.Count} 种武器");
            return;
        }
        
        // 如果没有数据库，创建简单的默认武器
        CreateBasicDefaultWeapons();
    }
    
    /// <summary>
    /// 创建基础默认武器（当没有数据库时使用）
    /// </summary>
    private void CreateBasicDefaultWeapons()
    {
        WeaponUpgradeSystem.Instance.allWeapons.Clear();
        WeaponUpgradeSystem.Instance.allWeapons.Add(new WeaponData
        {
            weaponName = "标准手枪",
            weaponID = "pistol_standard",
            weaponType = WeaponType.Pistol,
            bulletSpeed = 12f,
            bulletDamage = 25f,
            fireRate = 0.3f,
            maxAmmo = 15,
            reloadTime = 1.5f,
            moveSpeedMultiplier = 1f,
            aimingSpeedMultiplier = 0.8f,
            bulletLifetime = 3f,
            destroyOnWallHit = true,
            isObtained = false,
            source = WeaponSource.StartingWeapon,
            cost = 0,
            dropRate = 0f,
            availableUpgrades = new List<WeaponUpgrade>()
        });
        
        Debug.Log($"创建了基础默认武器，共 {WeaponUpgradeSystem.Instance.allWeapons.Count} 种");
    }
    
    /// <summary>
    /// 为武器配置子弹预制体
    /// </summary>
    private void SetupWeaponBulletPrefabs()
    {
        if (WeaponUpgradeSystem.Instance == null || BulletPrefabManager.Instance == null)
        {
            Debug.LogWarning("武器升级系统或子弹管理器未初始化，跳过子弹预制体配置");
            return;
        }
        
        int configuredCount = 0;
        foreach (var weapon in WeaponUpgradeSystem.Instance.allWeapons)
        {
            if (weapon.bulletPrefab == null)
            {
                weapon.bulletPrefab = BulletPrefabManager.Instance.GetBulletPrefab(weapon.weaponType, weapon.weaponID);
                configuredCount++;
            }
        }
        
        Debug.Log($"为 {configuredCount} 种武器配置了子弹预制体");
    }
    
    /// <summary>
    /// 设置初始状态
    /// </summary>
    private void SetupInitialState()
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        // 添加起始金币
        WeaponUpgradeSystem.Instance.AddCoins(startingCoins);
        
        // 解锁起始武器
        if (unlockStartingWeapons)
        {
            foreach (string weaponID in startingWeaponIDs)
            {
                WeaponUpgradeSystem.Instance.UnlockWeapon(weaponID);
            }
        }
        
        Debug.Log($"设置起始金币: {startingCoins}, 解锁武器: {startingWeaponIDs.Count}个");
    }
    
    /// <summary>
    /// 为现有玩家设置武器系统
    /// </summary>
    private void SetupExistingPlayers()
    {
        var players = FindObjectsOfType<PlayerController>();
        foreach (var player in players)
        {
            SetupPlayerWeaponSystem(player);
        }
        
        Debug.Log($"为 {players.Length} 个玩家设置武器系统");
    }
    
    /// <summary>
    /// 为单个玩家设置武器系统
    /// </summary>
    public void SetupPlayerWeaponSystem(PlayerController player)
    {
        if (player == null) return;
        
        // 检查是否已有WeaponSystem组件
        WeaponSystem weaponSystem = player.GetComponent<WeaponSystem>();
        if (weaponSystem == null)
        {
            weaponSystem = player.gameObject.AddComponent<WeaponSystem>();
            Debug.Log($"为玩家 {player.playerID} 添加 WeaponSystem 组件");
        }
        
        // 在PlayerController中设置weaponSystem引用
        if (player.weaponSystem == null)
        {
            player.weaponSystem = weaponSystem;
            Debug.Log($"为玩家 {player.playerID} 设置 weaponSystem 引用");
        }
    }
    
    /// <summary>
    /// 当新玩家生成时调用
    /// </summary>
    public void OnPlayerSpawned(PlayerController player)
    {
        SetupPlayerWeaponSystem(player);
    }
    
    /// <summary>
    /// 获取系统状态信息
    /// </summary>
    public string GetSystemStatus()
    {
        string status = "=== 武器系统状态 ===\n";
        status += $"初始化完成: {isInitialized}\n";
        status += $"WeaponUpgradeSystem: {(WeaponUpgradeSystem.Instance != null ? "✓" : "✗")}\n";
        status += $"WeaponShopSystem: {(WeaponShopSystem.Instance != null ? "✓" : "✗")}\n";
        status += $"BulletPrefabManager: {(BulletPrefabManager.Instance != null ? "✓" : "✗")}\n";
        
        if (WeaponUpgradeSystem.Instance != null)
        {
            status += $"可用武器: {WeaponUpgradeSystem.Instance.allWeapons.Count}\n";
            status += $"已拥有武器: {WeaponUpgradeSystem.Instance.ownedWeaponIDs.Count}\n";
            status += $"玩家金币: {WeaponUpgradeSystem.Instance.playerCoins}\n";
        }
        
        var players = FindObjectsOfType<PlayerController>();
        status += $"玩家数量: {players.Length}\n";
        foreach (var player in players)
        {
            bool hasWeaponSystem = player.GetComponent<WeaponSystem>() != null;
            bool hasReference = player.weaponSystem != null;
            status += $"  玩家{player.playerID}: WeaponSystem组件={hasWeaponSystem}, 引用={hasReference}\n";
        }
        
        return status;
    }
    
    /// <summary>
    /// 重置武器系统（用于测试）
    /// </summary>
    [ContextMenu("重置武器系统")]
    public void ResetWeaponSystem()
    {
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponUpgradeSystem.Instance.ownedWeaponIDs.Clear();
            WeaponUpgradeSystem.Instance.playerCoins = 0;
        }
        
        isInitialized = false;
        InitializeWeaponSystem();
    }
    
    /// <summary>
    /// 启用测试模式
    /// </summary>
    [ContextMenu("启用测试模式")]
    public void EnableTestMode()
    {
        enableTestMode = true;
        
        if (WeaponUpgradeSystem.Instance != null)
        {
            // 解锁所有武器
            foreach (var weapon in WeaponUpgradeSystem.Instance.allWeapons)
            {
                WeaponUpgradeSystem.Instance.UnlockWeapon(weapon.weaponID);
            }
            
            // 添加大量金币
            WeaponUpgradeSystem.Instance.AddCoins(10000);
        }
        
        Debug.Log("测试模式已启用");
    }
} 