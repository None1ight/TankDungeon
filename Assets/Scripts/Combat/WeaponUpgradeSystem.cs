using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 武器升级系统 - 基于ScriptableObject配置的运行时管理器
/// </summary>
public class WeaponUpgradeSystem : MonoBehaviourPun
{
    // 武器升级事件
    public static event System.Action<string> OnWeaponUpgraded;
    
    [Header("配置数据")]
    [Space(5)]
    [Tooltip("武器数据库配置文件")]
    public WeaponDatabase weaponDatabase;
    
    [Header("运行时数据")]
    [Space(5)]
    [Tooltip("玩家当前拥有的武器ID列表")]
    [SerializeField, ReadOnly] 
    public List<string> ownedWeaponIDs = new List<string>();
    
    [Tooltip("所有可获得的武器（从数据库加载）")]
    [SerializeField, ReadOnly] 
    public List<WeaponData> allWeapons = new List<WeaponData>();
    
    [Header("货币系统")]
    [Space(5)]
    [Tooltip("玩家当前金币")]
    [SerializeField] 
    public int playerCoins = 0;
    
    [Header("调试信息")]
    [Space(5)]
    [SerializeField, ReadOnly] 
    private int ownedWeaponsCount;
    
    [SerializeField, ReadOnly] 
    private int allWeaponsCount;
    
    [SerializeField, ReadOnly]
    private bool isInitialized = false;
    
    public static WeaponUpgradeSystem Instance { get; private set; }
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            
            // 🔥 新增：确保有PhotonView组件用于网络同步
            if (photonView == null)
            {
                gameObject.AddComponent<PhotonView>();
            }
            
            InitializeSystem();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void OnValidate()
    {
        // 更新调试信息
        ownedWeaponsCount = ownedWeaponIDs?.Count ?? 0;
        allWeaponsCount = allWeapons?.Count ?? 0;
    }
    
    /// <summary>
    /// 初始化系统
    /// </summary>
    private void InitializeSystem()
    {
        if (!LoadWeaponDatabase())
        {
            Debug.LogError("武器数据库加载失败！请在Inspector中分配WeaponDatabase。");
            return;
        }
        
        InitializePlayerData();
        SetupStartingWeapons();
        isInitialized = true;
        
        Debug.Log($"武器升级系统初始化完成 - 总武器数: {allWeapons.Count}, 起始武器数: {ownedWeaponIDs.Count}");
    }
    
    /// <summary>
    /// 加载武器数据库
    /// </summary>
    private bool LoadWeaponDatabase()
    {
        if (weaponDatabase == null)
        {
            // 尝试从Resources文件夹加载默认数据库
            weaponDatabase = Resources.Load<WeaponDatabase>("Config/WeaponDatabase");
            
            if (weaponDatabase == null)
            {
                Debug.LogWarning("未找到武器数据库，请创建并分配WeaponDatabase资产");
                return false;
            }
        }
        
        // 验证数据库
        if (!weaponDatabase.ValidateDatabase())
        {
            Debug.LogError("武器数据库验证失败，请检查配置");
            return false;
        }
        
        // 从数据库加载所有武器数据
        allWeapons = weaponDatabase.ToWeaponDataList();
        
        Debug.Log($"成功加载武器数据库: {weaponDatabase.name} - 包含 {allWeapons.Count} 种武器");
        return true;
    }
    
    /// <summary>
    /// 初始化玩家数据
    /// </summary>
    private void InitializePlayerData()
    {
        if (weaponDatabase != null)
        {
            playerCoins = weaponDatabase.initialPlayerCoins;
        }
    }
    
    /// <summary>
    /// 设置起始武器
    /// </summary>
    private void SetupStartingWeapons()
    {
        if (weaponDatabase == null) return;
        
        // 清空当前拥有的武器
        ownedWeaponIDs.Clear();
        
        // 获取起始武器列表
        var startingWeaponData = weaponDatabase.GetStartingWeaponDataList();
        
        if (startingWeaponData.Count == 0)
        {
            Debug.LogWarning("数据库中没有配置起始武器，尝试给予第一把可用武器");
            
            // 如果没有起始武器，给予第一把可用武器
            if (allWeapons.Count > 0)
            {
                UnlockWeapon(allWeapons[0].weaponID);
            }
        }
        else
        {
            // 解锁所有起始武器
            foreach (var weaponData in startingWeaponData)
            {
                UnlockWeapon(weaponData.weaponID);
            }
        }
        
        Debug.Log($"设置起始武器完成，玩家获得 {ownedWeaponIDs.Count} 把武器");
    }
    
    /// <summary>
    /// 解锁武器
    /// </summary>
    public bool UnlockWeapon(string weaponID)
    {
        var weapon = GetWeaponData(weaponID);
        if (weapon == null) 
        {
            Debug.LogWarning($"未找到武器ID: {weaponID}");
            return false;
        }
        
        if (!IsWeaponOwned(weaponID))
        {
            ownedWeaponIDs.Add(weaponID);
            weapon.isObtained = true;
            
            Debug.Log($"解锁武器: {weapon.weaponName}");
            
            // 🔥 修复：移除武器解锁同步RPC
            // 玩家拥有的武器应该是独立的，不应该同步给其他玩家
            Debug.Log($"[武器解锁] 本地玩家解锁武器 (不同步给其他玩家)");
            
            // 原本的错误代码：会导致全队都解锁相同武器
            // if (PhotonNetwork.IsConnected && photonView != null)
            // {
            //     photonView.RPC("SyncWeaponUnlock", RpcTarget.Others, weaponID);
            // }
            
            // 通知武器系统装备新武器
            var weaponSystem = FindObjectOfType<WeaponSystem>();
            if (weaponSystem != null)
            {
                weaponSystem.OnWeaponUnlocked(weaponID);
            }
            
            // 通知UI系统显示武器解锁
            var debugUI = FindObjectOfType<WeaponSystemDebugUI>();
            if (debugUI != null)
            {
                debugUI.ShowWeaponUnlockedNotification(weapon.weaponName);
            }
            
            return true;
        }
        
        Debug.Log($"武器 {weapon.weaponName} 已经拥有");
        return false;
    }
    
    /// <summary>
    /// 🔥 新增：同步武器解锁RPC
    /// </summary>
    // [PunRPC] // 移除武器升级同步RPC，升级现在只影响本地玩家
    // private void SyncWeaponUpgrade(string weaponID, string upgradeName, int newLevel, int newCoinAmount)
    // {
    //     Debug.Log($"[网络同步] 接收武器升级: {weaponID} - {upgradeName} 等级 {newLevel}");
    //     
    //     var weapon = GetWeaponData(weaponID);
    //     if (weapon != null)
    //     {
    //         var upgrade = weapon.availableUpgrades.Find(u => u.upgradeName == upgradeName);
    //         if (upgrade != null)
    //         {
    //             upgrade.upgradeLevel = newLevel;
    //             upgrade.isObtained = true;
    //             playerCoins = newCoinAmount; // 同步金币状态
    //             
    //             // 触发武器升级事件
    //             TriggerWeaponUpgradeEvent(weaponID);
    //             
    //             Debug.Log($"[网络同步] 武器升级已应用: {weapon.weaponName} - {upgradeName} (等级 {newLevel})");
    //         }
    //     }
    // }
    
    /// <summary>
    /// 检查武器是否已拥有
    /// </summary>
    public bool IsWeaponOwned(string weaponID)
    {
        return ownedWeaponIDs.Contains(weaponID);
    }
    
    /// <summary>
    /// 购买武器升级
    /// </summary>
    public bool PurchaseUpgrade(string weaponID, string upgradeName)
    {
        var weapon = GetOwnedWeaponData(weaponID);
        if (weapon == null) 
        {
            Debug.LogWarning($"玩家未拥有武器: {weaponID}");
            return false;
        }
        
        var upgrade = weapon.availableUpgrades.Find(u => u.upgradeName == upgradeName);
        if (upgrade == null) 
        {
            Debug.LogWarning($"未找到升级配件: {upgradeName}");
            return false;
        }
        
        // 检查是否已达到最大等级
        if (upgrade.upgradeLevel >= upgrade.maxLevel) 
        {
            Debug.LogWarning($"升级配件已达最大等级: {upgradeName}");
            return false;
        }
        
        // 检查货币是否足够
        int upgradeCost = upgrade.GetUpgradeCost(upgrade.upgradeLevel);
        if (playerCoins < upgradeCost) 
        {
            Debug.LogWarning($"金币不足，需要 {upgradeCost}，当前只有 {playerCoins}");
            return false;
        }
        
        // 购买升级
        playerCoins -= upgradeCost;
        upgrade.upgradeLevel++;
        upgrade.isObtained = true;
        
        Debug.Log($"购买升级: {weapon.weaponName} - {upgrade.upgradeName} (等级 {upgrade.upgradeLevel})");
        
        // 🔥 修复：移除武器升级同步RPC
        // 武器升级属性应该只影响本地玩家，不应该同步给其他玩家
        Debug.Log($"[武器升级] 本地玩家升级完成 (不同步给其他玩家)");
        
        // 原本的错误代码：会导致全队都获得相同升级
        // if (PhotonNetwork.IsConnected && photonView != null)
        // {
        //     photonView.RPC("SyncWeaponUpgrade", RpcTarget.Others, weaponID, upgradeName, upgrade.upgradeLevel, playerCoins);
        // }
        
        // 触发武器升级事件
        TriggerWeaponUpgradeEvent(weaponID);
        
        return true;
    }
    
    /// <summary>
    /// 🔥 新增：同步武器升级RPC
    /// </summary>
              // [PunRPC] // 移除武器解锁同步RPC，解锁现在只影响本地玩家
     // private void SyncWeaponUnlock(string weaponID)
     // {
     //     Debug.Log($"[网络同步] 接收武器解锁: {weaponID}");
     //     
     //     var weapon = GetWeaponData(weaponID);
     //     if (weapon != null && !IsWeaponOwned(weaponID))
     //     {
     //         ownedWeaponIDs.Add(weaponID);
     //         weapon.isObtained = true;
     //         
     //         // 通知武器系统装备新武器
     //         var weaponSystem = FindObjectOfType<WeaponSystem>();
     //         if (weaponSystem != null)
     //         {
     //             weaponSystem.OnWeaponUnlocked(weaponID);
     //         }
     //         
     //         Debug.Log($"[网络同步] 武器解锁已应用: {weapon.weaponName}");
     //     }
     // }
    
    /// <summary>
    /// 获得随机武器或升级（怪物掉落）
    /// </summary>
    public void RollRandomDrop(bool isBoss = false)
    {
        if (weaponDatabase == null) return;
        
        float dropChance = weaponDatabase.baseDropChance;
        if (isBoss) dropChance *= weaponDatabase.bossDropMultiplier;
        
        if (Random.value > dropChance) return; // 掉落失败
        
        List<object> availableDrops = new List<object>();
        
        // 添加未拥有的武器到掉落池
        foreach (var weapon in allWeapons)
        {
            if (!weapon.isObtained && weapon.source == WeaponSource.EnemyDrop)
            {
                int entries = Mathf.RoundToInt(weapon.dropRate * 100);
                for (int i = 0; i < entries; i++)
                {
                    availableDrops.Add(weapon.weaponID);
                }
            }
        }
        
        // 添加已拥有武器的升级配件到掉落池
        foreach (string weaponID in ownedWeaponIDs)
        {
            var weapon = GetWeaponData(weaponID);
            if (weapon != null)
            {
                foreach (var upgrade in weapon.availableUpgrades)
                {
                    if (upgrade.upgradeLevel < upgrade.maxLevel && upgrade.source == UpgradeSource.EnemyDrop)
                    {
                        int entries = Mathf.RoundToInt(upgrade.dropRate * 100);
                        for (int i = 0; i < entries; i++)
                        {
                            availableDrops.Add(new { weaponID, upgrade });
                        }
                    }
                }
            }
        }
        
        // 随机选择掉落
        if (availableDrops.Count > 0)
        {
            var randomDrop = availableDrops[Random.Range(0, availableDrops.Count)];
            
            if (randomDrop is string weaponID)
            {
                UnlockWeapon(weaponID);
            }
            else
            {
                // 使用反射安全地获取匿名类型的属性
                var dropType = randomDrop.GetType();
                var weaponIDProperty = dropType.GetProperty("weaponID");
                var upgradeProperty = dropType.GetProperty("upgrade");
                
                if (weaponIDProperty != null && upgradeProperty != null)
                {
                    string wID = (string)weaponIDProperty.GetValue(randomDrop);
                    WeaponUpgrade u = (WeaponUpgrade)upgradeProperty.GetValue(randomDrop);
                    
                    u.upgradeLevel++;
                    u.isObtained = true;
                    
                    var w = GetWeaponData(wID);
                    Debug.Log($"🎁 获得升级: {w?.weaponName} - {u.upgradeName} (等级 {u.upgradeLevel})");
                }
            }
        }
    }
    
    /// <summary>
    /// 添加货币
    /// </summary>
    public void AddCoins(int amount)
    {
        // 应用道具的金币倍数加成
        float multiplier = ItemManager.Instance?.GetCoinMultiplier() ?? 1f;
        int finalAmount = Mathf.RoundToInt(amount * multiplier);
        
        playerCoins += finalAmount;
        
        // 🔥 修复：移除金币同步RPC
        // 金币应该是每个玩家独立的，不应该同步给其他玩家
        Debug.Log($"[金币系统] 本地玩家获得金币 (不同步给其他玩家)");
        
        // 原本的错误代码：会导致全队金币同步
        // if (PhotonNetwork.IsConnected && photonView != null)
        // {
        //     photonView.RPC("SyncCoins", RpcTarget.Others, playerCoins);
        // }
        
        if (multiplier > 1f)
        {
            Debug.Log($"💰 获得金币: {amount} × {multiplier:F2} = {finalAmount}, 总计: {playerCoins}");
        }
        else
        {
            Debug.Log($"💰 获得金币: {finalAmount}, 总计: {playerCoins}");
        }
    }
    
    /// <summary>
    /// 消耗货币
    /// </summary>
    public bool SpendCoins(int amount)
    {
        if (playerCoins >= amount)
        {
            playerCoins -= amount;
            
            // 🔥 修复：移除金币同步RPC
            // 消费金币也应该只影响本地玩家
            Debug.Log($"[金币系统] 本地玩家消费金币 (不同步给其他玩家)");
            
            // 原本的错误代码：会导致全队金币同步
            // if (PhotonNetwork.IsConnected && photonView != null)
            // {
            //     photonView.RPC("SyncCoins", RpcTarget.Others, playerCoins);
            // }
            
            Debug.Log($"💸 消耗金币: {amount}, 剩余: {playerCoins}");
            return true;
        }
        else
        {
            Debug.LogWarning($"金币不足！需要: {amount}, 当前: {playerCoins}");
            return false;
        }
    }
    
    // [PunRPC] // 移除金币同步RPC，金币现在只影响本地玩家
    // private void SyncCoins(int newCoinAmount)
    // {
    //     playerCoins = newCoinAmount;
    //     Debug.Log($"[网络同步] 金币已同步: {playerCoins}");
    // }
    
    /// <summary>
    /// 检查是否有足够的金币
    /// </summary>
    public bool HasEnoughCoins(int amount)
    {
        return playerCoins >= amount;
    }
    
    /// <summary>
    /// 获取武器数据（包括未拥有的）
    /// </summary>
    public WeaponData GetWeaponData(string weaponID)
    {
        return allWeapons.Find(w => w.weaponID == weaponID);
    }
    
    /// <summary>
    /// 获取已拥有的武器数据
    /// </summary>
    public WeaponData GetOwnedWeaponData(string weaponID)
    {
        if (!IsWeaponOwned(weaponID)) return null;
        return GetWeaponData(weaponID);
    }
    
    /// <summary>
    /// 获取所有已拥有的武器数据
    /// </summary>
    public List<WeaponData> GetOwnedWeapons()
    {
        List<WeaponData> ownedWeapons = new List<WeaponData>();
        foreach (string weaponID in ownedWeaponIDs)
        {
            var weapon = GetWeaponData(weaponID);
            if (weapon != null && weapon.isObtained)
            {
                ownedWeapons.Add(weapon);
            }
        }
        return ownedWeapons;
    }
    
    /// <summary>
    /// 获取武器的当前移动速度倍数
    /// </summary>
    public float GetWeaponMoveSpeedMultiplier(string weaponID, bool isAiming = false)
    {
        var weapon = GetWeaponData(weaponID);
        if (weapon == null) return 1f;
        
        float multiplier = isAiming ? weapon.aimingSpeedMultiplier : weapon.moveSpeedMultiplier;
        
        // 可以添加升级影响移动速度的逻辑
        foreach (var upgrade in weapon.availableUpgrades)
        {
            if (upgrade.isObtained && upgrade.upgradeLevel > 0)
            {
                // 这里可以添加影响移动速度的升级配件
                // multiplier += upgrade.moveSpeedBonus * upgrade.upgradeLevel;
            }
        }
        
        return multiplier;
    }
    
    /// <summary>
    /// 重新加载数据库（编辑器用）
    /// </summary>
    [ContextMenu("重新加载武器数据库")]
    public void ReloadDatabase()
    {
        if (Application.isPlaying)
        {
            InitializeSystem();
        }
        else
        {
            Debug.Log("请在运行时使用此功能");
        }
    }
    
    /// <summary>
    /// 获取系统状态信息
    /// </summary>
    public string GetSystemStatus()
    {
        string status = "=== 武器升级系统状态 ===\n";
        status += $"初始化状态: {(isInitialized ? "✅" : "❌")}\n";
        status += $"数据库: {(weaponDatabase ? weaponDatabase.name : "未分配")}\n";
        status += $"总武器数: {allWeapons.Count}\n";
        status += $"拥有武器数: {ownedWeaponIDs.Count}\n";
        status += $"玩家金币: {playerCoins}\n";
        
        if (weaponDatabase != null)
        {
            status += "\n" + weaponDatabase.GetDatabaseStats();
        }
        
        return status;
    }
    
    /// <summary>
    /// 测试模式：解锁所有武器
    /// </summary>
    [ContextMenu("测试：解锁所有武器")]
    public void UnlockAllWeapons()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("请在运行时使用此功能");
            return;
        }
        
        foreach (var weapon in allWeapons)
        {
            UnlockWeapon(weapon.weaponID);
        }
        
        Debug.Log($"测试模式：已解锁所有 {allWeapons.Count} 种武器");
    }
    
    /// <summary>
    /// 测试模式：添加大量金币
    /// </summary>
    [ContextMenu("测试：添加金币")]
    public void AddTestCoins()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("请在运行时使用此功能");
            return;
        }
        
        AddCoins(10000);
    }
    
    /// <summary>
    /// 测试模式：重置所有数据
    /// </summary>
    [ContextMenu("测试：重置系统")]
    public void ResetSystem()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("请在运行时使用此功能");
            return;
        }
        
        ownedWeaponIDs.Clear();
        playerCoins = 0;
        
        // 重置所有武器状态
        foreach (var weapon in allWeapons)
        {
            weapon.isObtained = false;
            foreach (var upgrade in weapon.availableUpgrades)
            {
                upgrade.isObtained = false;
                upgrade.upgradeLevel = 0;
            }
        }
        
        InitializeSystem();
        Debug.Log("系统已重置");
    }
    
    /// <summary>
    /// 触发武器升级事件（供外部系统调用）
    /// </summary>
    public static void TriggerWeaponUpgradeEvent(string weaponID)
    {
        OnWeaponUpgraded?.Invoke(weaponID);
    }
}
