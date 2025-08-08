using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 敌人掉落系统 - 处理敌人死亡后的物品掉落，包括武器、升级和金币
/// 支持联网游戏中的掉落同步
/// </summary>
public class EnemyDropSystem : MonoBehaviourPun
{
    [Header("掉落设置")]
    public float baseDropChance = 0.2f; // 基础掉落率
    public float levelDropBonus = 0.02f; // 每级敌人额外增加的掉落率
    public float eliteDropMultiplier = 1.5f; // 精英敌人掉落率倍数
    public float bossDropMultiplier = 3f; // Boss掉落率倍数
    public float upgradeDropChance = 0.7f; // 升级掉落相对于武器的几率
    
    [Header("武器掉落")]
    public float weaponDropWeight = 0.3f; // 武器掉落权重
    public bool canDropSpecialWeapons = false; // 是否可以掉落特殊武器
    
    [Header("掉落预制体")]
    public GameObject weaponDropPrefab; // 武器掉落预制体
    public GameObject upgradeDropPrefab; // 升级掉落预制体
    public GameObject coinDropPrefab; // 金币掉落预制体
    public GameObject healthDropPrefab; // 生命掉落预制体
    
    [Header("金币掉落")]
    public int minCoinDrop = 5; // 最小金币掉落
    public int maxCoinDrop = 20; // 最大金币掉落
    public float coinDropChance = 0.5f; // 金币掉落概率
    
    [Header("生命掉落")]
    public float healthDropChance = 0.1f; // 生命掉落概率
    public float healthDropAmount = 20f; // 生命掉落量
    
    // 添加敌人类型特定掉落配置 - 在Inspector中可见
    [Header("敌人类型掉落配置")]
    [SerializeField] private DropProfile basicEnemyProfile = new DropProfile
    {
        dropChanceMultiplier = 1f,
        weaponDropBonus = 0f,
        upgradeDropBonus = 0f,
        coinMin = 0,
        coinMax = 5,
        healthDropBonus = 0f
    };
    
    [SerializeField] private DropProfile fastEnemyProfile = new DropProfile
    {
        dropChanceMultiplier = 1.2f,
        weaponDropBonus = 0.05f,
        upgradeDropBonus = 0.1f,
        coinMin = 3,
        coinMax = 8,
        healthDropBonus = 0.05f
    };
    
    [SerializeField] private DropProfile tankEnemyProfile = new DropProfile
    {
        dropChanceMultiplier = 1.5f,
        weaponDropBonus = 0.1f,
        upgradeDropBonus = 0.15f,
        coinMin = 5,
        coinMax = 15,
        healthDropBonus = 0.1f
    };
    
    [SerializeField] private DropProfile rangedEnemyProfile = new DropProfile
    {
        dropChanceMultiplier = 1.3f,
        weaponDropBonus = 0.15f,
        upgradeDropBonus = 0.2f,
        coinMin = 8,
        coinMax = 12,
        healthDropBonus = 0.05f
    };
    
    [SerializeField] private DropProfile bossEnemyProfile = new DropProfile
    {
        dropChanceMultiplier = 3f,
        weaponDropBonus = 0.3f,
        upgradeDropBonus = 0.5f,
        coinMin = 30,
        coinMax = 100,
        healthDropBonus = 0.5f
    };

    [Header("调试")]
    public bool showDropCalculations = false; // 显示掉落计算详情
    public bool guaranteedDropForTesting = true; // 测试模式：保证掉落
    
    private Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();
    private Dictionary<NetworkEnemy.EnemyType, DropProfile> dropProfiles = new Dictionary<NetworkEnemy.EnemyType, DropProfile>();
    
    public static EnemyDropSystem Instance { get; private set; }
    
    [System.Serializable]
    public class DropProfile
    {
        [Header("掉落倍率")]
        [Range(0f, 5f)]
        [Tooltip("掉落概率倍数")]
        public float dropChanceMultiplier = 1f;
        
        [Header("掉落加成")]
        [Range(0f, 1f)]
        [Tooltip("武器掉落概率加成")]
        public float weaponDropBonus = 0f;
        
        [Range(0f, 1f)]
        [Tooltip("升级掉落概率加成")]
        public float upgradeDropBonus = 0f;
        
        [Range(0f, 1f)]
        [Tooltip("生命掉落概率加成")]
        public float healthDropBonus = 0f;
        
        [Header("金币掉落范围")]
        [Tooltip("最小金币数量")]
        public float coinMin = 0;
        
        [Tooltip("最大金币数量")]
        public float coinMax = 0;
    }
    
    /// <summary>
    /// 掉落数据结构 - 用于主机计算并同步给所有客户端
    /// </summary>
    [System.Serializable]
    public class DropData
    {
        public bool shouldDropItem;      // 是否掉落道具
        public bool isWeapon;           // 是否为武器（false为升级）
        public string itemID;           // 道具ID
        public bool shouldDropCoin;     // 是否掉落金币
        public int coinAmount;          // 金币数量
        public bool shouldDropHealth;   // 是否掉落生命
    }
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
        
        InitializeDropProfiles();
    }
    
    /// <summary>
    /// 初始化掉落配置 - 从Inspector配置中读取
    /// </summary>
    private void InitializeDropProfiles()
    {
        // 从Inspector中的配置赋值到字典
        dropProfiles[NetworkEnemy.EnemyType.Basic] = basicEnemyProfile;
        dropProfiles[NetworkEnemy.EnemyType.Fast] = fastEnemyProfile;
        dropProfiles[NetworkEnemy.EnemyType.Tank] = tankEnemyProfile;
        dropProfiles[NetworkEnemy.EnemyType.Ranged] = rangedEnemyProfile;
        dropProfiles[NetworkEnemy.EnemyType.Boss] = bossEnemyProfile;
        
        Debug.Log("掉落配置已从Inspector加载完成");
    }
    
    // 添加运行时更新配置的方法
    [ContextMenu("更新掉落配置")]
    public void UpdateDropProfiles()
    {
        InitializeDropProfiles();
        Debug.Log("掉落配置已更新");
    }
    
    // 添加重置为默认值的方法
    [ContextMenu("重置为默认配置")]
    public void ResetToDefaultProfiles()
    {
        basicEnemyProfile = new DropProfile
        { 
            dropChanceMultiplier = 1f,
            weaponDropBonus = 0f,
            upgradeDropBonus = 0f,
            coinMin = 0,
            coinMax = 5,
            healthDropBonus = 0f
        };
        
        fastEnemyProfile = new DropProfile
        { 
            dropChanceMultiplier = 1.2f,
            weaponDropBonus = 0.05f,
            upgradeDropBonus = 0.1f,
            coinMin = 3,
            coinMax = 8,
            healthDropBonus = 0.05f
        };
        
        tankEnemyProfile = new DropProfile
        { 
            dropChanceMultiplier = 1.5f,
            weaponDropBonus = 0.1f,
            upgradeDropBonus = 0.15f,
            coinMin = 5,
            coinMax = 15,
            healthDropBonus = 0.1f
        };
        
        rangedEnemyProfile = new DropProfile
        { 
            dropChanceMultiplier = 1.3f,
            weaponDropBonus = 0.15f,
            upgradeDropBonus = 0.2f,
            coinMin = 8,
            coinMax = 12,
            healthDropBonus = 0.05f
        };
        
        bossEnemyProfile = new DropProfile
        { 
            dropChanceMultiplier = 3f,
            weaponDropBonus = 0.3f,
            upgradeDropBonus = 0.5f,
            coinMin = 30,
            coinMax = 100,
            healthDropBonus = 0.5f
        };
        
        InitializeDropProfiles();
        Debug.Log("掉落配置已重置为默认值");
    }
    
    /// <summary>
    /// 主要掉落处理入口 - 由敌人调用
    /// </summary>
    public void ProcessEnemyDrop(NetworkEnemy enemy)
    {
        // 非主机不处理掉落逻辑
        if (!PhotonNetwork.IsMasterClient) return;
        
        int enemyViewID = enemy.photonView.ViewID;
        int enemyLevel = enemy.enemyLevel;
        NetworkEnemy.EnemyType enemyType = enemy.enemyType;
        bool isElite = enemy.isEliteEnemy;
        Vector3 dropPosition = enemy.transform.position;
        
        // 主机预先计算掉落内容
        DropData dropData = CalculateDropData(enemyLevel, enemyType, isElite);
        
        // 调用RPC通知所有客户端，包含具体掉落内容
        photonView.RPC("GenerateDropsRPC", RpcTarget.All, 
                      enemyViewID, enemyLevel, (int)enemyType, isElite, 
                      dropPosition.x, dropPosition.y,
                      dropData.shouldDropItem, dropData.isWeapon, dropData.itemID,
                      dropData.shouldDropCoin, dropData.coinAmount,
                      dropData.shouldDropHealth);
    }
    
    /// <summary>
    /// 主机计算掉落数据
    /// </summary>
    private DropData CalculateDropData(int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        DropData dropData = new DropData();
        
        // 计算道具掉落
        float dropChance = CalculateDropChance(enemyLevel, enemyType, isElite);
        dropData.shouldDropItem = guaranteedDropForTesting || Random.value <= dropChance;
        
        if (dropData.shouldDropItem)
        {
            // 决定掉落武器还是升级
            dropData.isWeapon = Random.value > upgradeDropChance;
            // itemID留空，让客户端根据类型和种子随机生成具体道具
            dropData.itemID = "";
        }
        
        // 计算金币掉落
        dropData.shouldDropCoin = guaranteedDropForTesting || Random.value <= coinDropChance;
        if (dropData.shouldDropCoin)
        {
            dropData.coinAmount = CalculateCoinAmount(enemyLevel, enemyType, isElite);
        }
        
        // 计算生命掉落
        float healthChance = healthDropChance * (isElite ? 2 : 1);
        dropData.shouldDropHealth = guaranteedDropForTesting || Random.value <= healthChance;
        
        Debug.Log($"[主机掉落计算] 道具:{dropData.shouldDropItem}({dropData.itemID}), 金币:{dropData.shouldDropCoin}({dropData.coinAmount}), 生命:{dropData.shouldDropHealth}");
        
        return dropData;
    }
    
    /// <summary>
    /// 生成掉落物的RPC方法，在所有客户端执行
    /// </summary>
    [PunRPC]
    private void GenerateDropsRPC(int enemyViewID, int enemyLevel, int enemyTypeInt, 
                                bool isElite, float posX, float posY,
                                bool shouldDropItem, bool isWeapon, string itemID,
                                bool shouldDropCoin, int coinAmount,
                                bool shouldDropHealth)
    {
        // 重建掉落位置
        Vector3 dropPosition = new Vector3(posX, posY, 0);
        NetworkEnemy.EnemyType enemyType = (NetworkEnemy.EnemyType)enemyTypeInt;
        
        Debug.Log($"[掉落RPC] 收到统一掉落请求: 敌人等级={enemyLevel}, 类型={enemyType}, 精英={isElite}, 位置={dropPosition}");
        Debug.Log($"[掉落RPC] 掉落内容: 道具={shouldDropItem}({(isWeapon ? "武器" : "升级")}), 金币={shouldDropCoin}({coinAmount}), 生命={shouldDropHealth}");
        
        // 根据主机决定的内容生成掉落物
        if (shouldDropItem)
        {
            if (isWeapon)
            {
                Debug.Log("[掉落RPC] 生成武器掉落物");
                GenerateWeaponDropLocal(dropPosition, enemyLevel, enemyType, isElite);
            }
            else
            {
                Debug.Log("[掉落RPC] 生成升级掉落物");
                GenerateUpgradeDropLocal(dropPosition, enemyLevel, enemyType, isElite);
            }
        }
        
        // 生成金币掉落
        if (shouldDropCoin)
        {
            Debug.Log($"[掉落RPC] 生成金币掉落物: {coinAmount}");
            GenerateCoinDropLocal(dropPosition, coinAmount);
        }
        
        // 生成生命掉落
        if (shouldDropHealth)
        {
            Debug.Log("[掉落RPC] 生成生命掉落物");
            GenerateHealthDropLocal(dropPosition);
        }
        
        // 所有客户端都显示掉落特效
        PlayDropEffect(dropPosition, enemyType, isElite);
    }
    
    /// <summary>
    /// 计算掉落几率
    /// </summary>
    private float CalculateDropChance(int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        // 基础掉落率 + 等级加成
        float chance = baseDropChance + (enemyLevel * levelDropBonus);
        
        // 应用敌人类型加成
        if (dropProfiles.ContainsKey(enemyType))
        {
            chance *= dropProfiles[enemyType].dropChanceMultiplier;
        }
        
        // 精英加成
        if (isElite)
        {
            chance *= eliteDropMultiplier;
        }
        
        // 应用全局难度设置
        if (EnemyManager.Instance != null)
        {
            chance *= EnemyManager.Instance.globalDifficulty.dropRateMultiplier;
        }
        
        // 保证掉落率在合理范围内
        chance = Mathf.Clamp(chance, 0.01f, 1f);
        
        if (showDropCalculations)
        {
            Debug.Log($"掉落计算 - 等级:{enemyLevel} 类型:{enemyType} 精英:{isElite} 最终几率:{chance:P2}");
        }
        
        return chance;
    }
    
    /// <summary>
    /// 生成主要掉落物（武器或升级）
    /// </summary>
    private void GenerateDropItem(Vector3 position, int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        // 决定掉落武器还是升级配件
        bool dropWeapon = Random.value > upgradeDropChance;
        
        if (dropWeapon)
        {
            GenerateWeaponDrop(position, enemyLevel, enemyType, isElite);
        }
        else
        {
            GenerateUpgradeDrop(position, enemyLevel, enemyType, isElite);
        }
    }
    
    /// <summary>
    /// 生成武器掉落
    /// </summary>
    private void GenerateWeaponDrop(Vector3 position, int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        // 筛选可以掉落的武器
        List<WeaponData> possibleWeapons = new List<WeaponData>();
        
        foreach (var weapon in WeaponUpgradeSystem.Instance.allWeapons)
        {
            // 只考虑未拥有的武器且来源为敌人掉落
            if (!WeaponUpgradeSystem.Instance.IsWeaponOwned(weapon.weaponID) && 
                (weapon.source == WeaponSource.EnemyDrop || 
                (weapon.source == WeaponSource.BossDrop && enemyType == NetworkEnemy.EnemyType.Boss)))
            {
                // 使用掉落率作为权重
                float weight = weapon.dropRate;
                
                // Boss敌人的武器掉落加成
                if (enemyType == NetworkEnemy.EnemyType.Boss && weapon.source == WeaponSource.BossDrop)
                {
                    weight *= 3;
                }
                
                // 添加多次以增加权重
                for (int i = 0; i < Mathf.CeilToInt(weight * 100); i++)
                {
                    possibleWeapons.Add(weapon);
                }
            }
        }
        
        // 如果有可掉落武器，随机选择一个
        if (possibleWeapons.Count > 0)
        {
            WeaponData selectedWeapon = possibleWeapons[Random.Range(0, possibleWeapons.Count)];
            
            // 创建武器掉落物体
            if (weaponDropPrefab != null)
            {
                // 使用Photon网络实例化
                object[] instantiateData = new object[] 
                { 
                    selectedWeapon.weaponID,
                    "weapon"
                };
                
                GameObject dropObj = PhotonNetwork.Instantiate(
                    weaponDropPrefab.name, 
                    position, 
                    Quaternion.identity,
                    0,
                    instantiateData
                );
                
                // 记录调试信息
                Debug.Log($"掉落武器: {selectedWeapon.weaponName} 位置: {position}");
            }
            else
            {
                // 直接给予武器（备用方案）
                WeaponUpgradeSystem.Instance.UnlockWeapon(selectedWeapon.weaponID);
                Debug.Log($"直接解锁武器(预制体缺失): {selectedWeapon.weaponName}");
            }
        }
        else if (showDropCalculations)
        {
            Debug.Log("没有可掉落的武器");
        }
    }
    
    /// <summary>
    /// 生成升级掉落
    /// </summary>
    private void GenerateUpgradeDrop(Vector3 position, int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        // 筛选可升级的配件
        List<UpgradeCandidate> possibleUpgrades = new List<UpgradeCandidate>();
        
        foreach (var weapon in WeaponUpgradeSystem.Instance.GetOwnedWeapons())
        {
            foreach (var upgrade in weapon.availableUpgrades)
            {
                // 只考虑未达到最大等级的升级配件
                if (upgrade.upgradeLevel < upgrade.maxLevel && 
                    (upgrade.source == UpgradeSource.EnemyDrop || 
                    (upgrade.source == UpgradeSource.BossDrop && enemyType == NetworkEnemy.EnemyType.Boss)))
                {
                    float weight = upgrade.dropRate;
                    
                    // Boss敌人的升级掉落加成
                    if (enemyType == NetworkEnemy.EnemyType.Boss && upgrade.source == UpgradeSource.BossDrop)
                    {
                        weight *= 3;
                    }
                    
                    // 添加多次以增加权重
                    for (int i = 0; i < Mathf.CeilToInt(weight * 100); i++)
                    {
                        possibleUpgrades.Add(new UpgradeCandidate { 
                            weapon = weapon, 
                            upgrade = upgrade 
                        });
                    }
                }
            }
        }
        
        // 如果有可升级配件，随机选择一个
        if (possibleUpgrades.Count > 0)
        {
            var selected = possibleUpgrades[Random.Range(0, possibleUpgrades.Count)];
            
            // 创建升级配件掉落物体
            if (upgradeDropPrefab != null)
            {
                // 使用Photon网络实例化
                object[] instantiateData = new object[] 
                { 
                    selected.weapon.weaponID,
                    selected.upgrade.upgradeName,
                    "upgrade"
                };
                
                GameObject dropObj = PhotonNetwork.Instantiate(
                    upgradeDropPrefab.name, 
                    position, 
                    Quaternion.identity,
                    0,
                    instantiateData
                );
                
                // 记录调试信息
                Debug.Log($"掉落升级: {selected.weapon.weaponName} - {selected.upgrade.upgradeName} 位置: {position}");
            }
            else
            {
                // 直接给予升级（备用方案）
                selected.upgrade.upgradeLevel++;
                selected.upgrade.isObtained = true;
                Debug.Log($"直接升级(预制体缺失): {selected.weapon.weaponName} - {selected.upgrade.upgradeName} 等级: {selected.upgrade.upgradeLevel}");
                
                // 触发武器升级事件
                WeaponUpgradeSystem.TriggerWeaponUpgradeEvent(selected.weapon.weaponID);
            }
        }
        else if (showDropCalculations)
        {
            Debug.Log("没有可掉落的升级配件");
        }
    }
    
    /// <summary>
    /// 生成金币掉落
    /// </summary>
    private void GenerateCoinDrop(Vector3 position, int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        // 计算掉落金币量
        int minCoins = minCoinDrop;
        int maxCoins = maxCoinDrop;
        
        // 应用敌人类型的金币加成
        if (dropProfiles.ContainsKey(enemyType))
        {
            minCoins += Mathf.RoundToInt(dropProfiles[enemyType].coinMin);
            maxCoins += Mathf.RoundToInt(dropProfiles[enemyType].coinMax);
        }
        
        // 精英敌人的金币加成
        if (isElite)
        {
            minCoins = Mathf.RoundToInt(minCoins * 1.5f);
            maxCoins = Mathf.RoundToInt(maxCoins * 1.5f);
        }
        
        // 应用等级加成
        minCoins += enemyLevel * 2;
        maxCoins += enemyLevel * 5;
        
        int coinAmount = Random.Range(minCoins, maxCoins + 1);
        
        // 创建金币掉落物体
        if (coinDropPrefab != null)
        {
            // 使用Photon网络实例化
            object[] instantiateData = new object[] 
            { 
                coinAmount,
                "coin"
            };
            
            GameObject coinObj = PhotonNetwork.Instantiate(
                coinDropPrefab.name, 
                position, 
                Quaternion.identity,
                0,
                instantiateData
            );
            
            Debug.Log($"掉落金币: {coinAmount} 位置: {position}");
        }
        else
        {
            // 直接给予金币（备用方案）
            WeaponUpgradeSystem.Instance?.AddCoins(coinAmount);
            Debug.Log($"直接添加金币(预制体缺失): {coinAmount}");
        }
    }
    
    /// <summary>
    /// 生成生命值掉落
    /// </summary>
    private void GenerateHealthDrop(Vector3 position)
    {
        if (healthDropPrefab != null)
        {
            // 使用Photon网络实例化
            object[] instantiateData = new object[] 
            { 
                healthDropAmount,
                "health"
            };
            
            GameObject healthObj = PhotonNetwork.Instantiate(
                healthDropPrefab.name, 
                position, 
                Quaternion.identity,
                0,
                instantiateData
            );
            
            Debug.Log($"掉落生命值: {healthDropAmount} 位置: {position}");
        }
    }
    
    /// <summary>
    /// 播放掉落特效
    /// </summary>
    private void PlayDropEffect(Vector3 position, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        // 创建掉落特效
        if (EffectManager.Instance != null)
        {
            if (enemyType == NetworkEnemy.EnemyType.Boss)
            {
                // Boss掉落特效
                EffectManager.Instance.PlayExplosionEffect(position, 2f);
            }
            else if (isElite)
            {
                // 精英掉落特效
                EffectManager.Instance.PlayExplosionEffect(position, 1.5f);
            }
            else
            {
                // 普通掉落特效
                EffectManager.Instance.PlayImpactEffect(position, Vector3.up, ImpactType.Critical);
            }
        }
    }
    
    /// <summary>
    /// 处理拾取武器
    /// </summary>
    public void HandleWeaponPickup(string weaponID, GameObject pickupObject)
    {
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponUpgradeSystem.Instance.UnlockWeapon(weaponID);
            
            // 播放拾取特效和声音
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayRandomPowerUpSound();
            }
            
            if (EffectManager.Instance != null)
            {
                EffectManager.Instance.PlayUpgradeEffect(pickupObject.transform);
            }
            
            // 如果是主机，则销毁掉落物
            if (PhotonNetwork.IsMasterClient && pickupObject != null && pickupObject.GetComponent<PhotonView>() != null)
            {
                PhotonNetwork.Destroy(pickupObject);
            }
            
            Debug.Log($"拾取武器: {weaponID}");
        }
    }
    
    /// <summary>
    /// 处理拾取升级
    /// </summary>
    public void HandleUpgradePickup(string weaponID, string upgradeName, GameObject pickupObject)
    {
        if (WeaponUpgradeSystem.Instance != null)
        {
            var weapon = WeaponUpgradeSystem.Instance.GetWeaponData(weaponID);
            if (weapon != null)
            {
                var upgrade = weapon.availableUpgrades.Find(u => u.upgradeName == upgradeName);
                if (upgrade != null)
                {
                    upgrade.upgradeLevel++;
                    upgrade.isObtained = true;
                    
                    // 播放拾取特效和声音
                    if (AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlayRandomUpgradeSound();
                    }
                    
                    if (EffectManager.Instance != null)
                    {
                        EffectManager.Instance.PlayUpgradeEffect(pickupObject.transform);
                    }
                    
                    // 如果是主机，则销毁掉落物
                    if (PhotonNetwork.IsMasterClient && pickupObject != null && pickupObject.GetComponent<PhotonView>() != null)
                    {
                        PhotonNetwork.Destroy(pickupObject);
                    }
                    
                    Debug.Log($"拾取升级: {weapon.weaponName} - {upgradeName} 等级: {upgrade.upgradeLevel}");
                    
                    // 触发武器升级事件
                    WeaponUpgradeSystem.TriggerWeaponUpgradeEvent(weaponID);
                }
            }
        }
    }
    
    /// <summary>
    /// 处理拾取金币
    /// </summary>
    public void HandleCoinPickup(int amount, GameObject pickupObject)
    {
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponUpgradeSystem.Instance.AddCoins(amount);
            
            // 播放拾取特效和声音
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("Coin");
            }
            
            // 掉落物对象会自己处理销毁逻辑，这里不再重复销毁
            
            Debug.Log($"拾取金币: {amount}");
        }
    }
    
    /// <summary>
    /// 处理拾取生命值
    /// </summary>
    public void HandleHealthPickup(float amount, GameObject pickupObject, GameObject player)
    {
        PlayerStats playerStats = player.GetComponent<PlayerStats>();
        if (playerStats != null)
        {
            playerStats.RestoreHealth(amount);
            
            // 播放拾取特效和声音
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("Health");
            }
            
            // 掉落物对象会自己处理销毁逻辑，这里不再重复销毁
            
            Debug.Log($"拾取生命: {amount}");
        }
    }
    
    /// <summary>
    /// 拾取候选结构
    /// </summary>
    private class UpgradeCandidate
    {
        public WeaponData weapon;
        public WeaponUpgrade upgrade;
    }
    
    #region 本地掉落物生成方法（每个客户端独立生成）
    
    /// <summary>
    /// 本地生成主要掉落物（武器或升级）
    /// </summary>
    private void GenerateDropItemLocal(Vector3 position, int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        // 决定掉落武器还是升级配件
        bool dropWeapon = Random.value > upgradeDropChance;
        
        if (dropWeapon)
        {
            GenerateWeaponDropLocal(position, enemyLevel, enemyType, isElite);
        }
        else
        {
            GenerateUpgradeDropLocal(position, enemyLevel, enemyType, isElite);
        }
    }
    
    /// <summary>
    /// 本地生成武器掉落
    /// </summary>
    private void GenerateWeaponDropLocal(Vector3 position, int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        Debug.Log($"[武器掉落生成] 开始生成武器掉落物");
        
        if (WeaponUpgradeSystem.Instance == null)
        {
            Debug.LogError("[武器掉落生成] WeaponUpgradeSystem.Instance为空！请确保场景中有WeaponUpgradeSystem组件！");
            return;
        }
        
        if (weaponDropPrefab == null)
        {
            // 尝试从Resources加载
            weaponDropPrefab = Resources.Load<GameObject>("Prefabs/DropItem/WeaponDropItem");
            if (weaponDropPrefab == null)
            {
                Debug.LogError("[武器掉落生成] weaponDropPrefab为空且无法从Resources加载！");
                return;
            }
            Debug.Log("[武器掉落生成] 从Resources加载了武器掉落预制体");
        }
        
        if (WeaponUpgradeSystem.Instance.allWeapons == null)
        {
            Debug.LogError("[武器掉落生成] allWeapons列表为空！");
            return;
        }
        
        Debug.Log($"[武器掉落生成] 可用武器数量: {WeaponUpgradeSystem.Instance.allWeapons.Count}");
        
        // 筛选可以掉落的武器
        List<WeaponData> possibleWeapons = new List<WeaponData>();
        
        foreach (var weapon in WeaponUpgradeSystem.Instance.allWeapons)
        {
            if (weapon != null)
            {
                Debug.Log($"[武器掉落生成] 添加武器: {weapon.weaponName} (ID: {weapon.weaponID})");
                possibleWeapons.Add(weapon);
            }
        }
        
        Debug.Log($"[武器掉落生成] 筛选后可用武器数量: {possibleWeapons.Count}");
        
        if (possibleWeapons.Count > 0)
        {
            WeaponData selectedWeapon = possibleWeapons[Random.Range(0, possibleWeapons.Count)];
            Debug.Log($"[武器掉落生成] 选择武器: {selectedWeapon.weaponName} (ID: {selectedWeapon.weaponID})");
            
            // 本地实例化武器掉落物
            GameObject dropObj = Instantiate(weaponDropPrefab, position, Quaternion.identity);
            Debug.Log($"[掉落生成] 武器掉落物实例化完成: {dropObj.name} 位置: {position}");
            
            // 设置武器信息
            WeaponDropItem dropItem = dropObj.GetComponent<WeaponDropItem>();
            if (dropItem != null)
            {
                Debug.Log($"[掉落生成] 找到WeaponDropItem组件，设置武器ID: {selectedWeapon.weaponID}");
                dropItem.SetWeaponID(selectedWeapon.weaponID);
                
                // 检查碰撞器设置
                Collider2D collider = dropObj.GetComponent<Collider2D>();
                if (collider != null)
                {
                    Debug.Log($"[掉落生成] 碰撞器状态: enabled={collider.enabled}, isTrigger={collider.isTrigger}");
                }
                else
                {
                    Debug.LogError("[掉落生成] 武器掉落物缺少Collider2D组件！");
                }
            }
            else
            {
                Debug.LogError("[掉落生成] 武器掉落物缺少WeaponDropItem组件！");
            }
            
            Debug.Log($"本地生成武器掉落: {selectedWeapon.weaponName} 位置: {position}");
        }
        else
        {
            Debug.LogWarning("[武器掉落生成] 没有可用的武器进行掉落！");
        }
    }
    
    /// <summary>
    /// 本地生成升级掉落
    /// </summary>
    private void GenerateUpgradeDropLocal(Vector3 position, int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        if (WeaponUpgradeSystem.Instance == null) return;
        
        if (upgradeDropPrefab == null)
        {
            upgradeDropPrefab = Resources.Load<GameObject>("Prefabs/DropItem/UpgradeDropItem");
            if (upgradeDropPrefab == null)
            {
                Debug.LogError("[升级掉落生成] upgradeDropPrefab为空且无法从Resources加载！");
                return;
            }
        }
        
        // 简化升级掉落逻辑，随机选择一个可用的升级
        List<UpgradeCandidate> upgradeCandidates = new List<UpgradeCandidate>();
        
        // 从所有武器中随机选择升级
        foreach (var weapon in WeaponUpgradeSystem.Instance.allWeapons)
        {
            if (weapon != null && weapon.availableUpgrades != null)
            {
                foreach (var upgrade in weapon.availableUpgrades)
                {
                    upgradeCandidates.Add(new UpgradeCandidate
                    {
                        weapon = weapon,
                        upgrade = upgrade
                    });
                }
            }
        }
        
        if (upgradeCandidates.Count > 0)
        {
            UpgradeCandidate selected = upgradeCandidates[Random.Range(0, upgradeCandidates.Count)];
            
            // 本地实例化升级掉落物
            GameObject dropObj = Instantiate(upgradeDropPrefab, position, Quaternion.identity);
            
            // 设置升级信息
            UpgradeDropItem dropItem = dropObj.GetComponent<UpgradeDropItem>();
            if (dropItem != null)
            {
                dropItem.SetUpgradeInfo(selected.weapon.weaponID, selected.upgrade.upgradeName);
            }
            
            Debug.Log($"本地生成升级掉落: {selected.upgrade.upgradeName} 位置: {position}");
        }
    }
    
    /// <summary>
    /// 本地生成金币掉落
    /// </summary>
    private void GenerateCoinDropLocal(Vector3 position, int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        if (coinDropPrefab == null)
        {
            coinDropPrefab = Resources.Load<GameObject>("Prefabs/DropItem/CoinDrop");
            if (coinDropPrefab == null)
            {
                Debug.LogError("[金币掉落生成] coinDropPrefab为空且无法从Resources加载！");
                return;
            }
        }
        
        // 计算金币数量
        int coinAmount = CalculateCoinAmount(enemyLevel, enemyType, isElite);
        
        // 本地实例化金币掉落物
        GameObject coinObj = Instantiate(coinDropPrefab, position, Quaternion.identity);
        Debug.Log($"[掉落生成] 金币掉落物实例化完成: {coinObj.name} 位置: {position}");
        
        // 设置金币数量
        CoinDropItem coinItem = coinObj.GetComponent<CoinDropItem>();
        if (coinItem != null)
        {
            Debug.Log($"[掉落生成] 找到CoinDropItem组件，设置金币数量: {coinAmount}");
            coinItem.SetCoinAmount(coinAmount);
            
            // 检查碰撞器设置
            Collider2D collider = coinObj.GetComponent<Collider2D>();
            if (collider != null)
            {
                Debug.Log($"[掉落生成] 碰撞器状态: enabled={collider.enabled}, isTrigger={collider.isTrigger}");
            }
            else
            {
                Debug.LogError("[掉落生成] 金币掉落物缺少Collider2D组件！");
            }
        }
        else
        {
            Debug.LogError("[掉落生成] 金币掉落物缺少CoinDropItem组件！");
        }
        
        Debug.Log($"本地生成金币掉落: {coinAmount} 位置: {position}");
    }
    
    /// <summary>
    /// 本地生成金币掉落（指定数量）
    /// </summary>
    private void GenerateCoinDropLocal(Vector3 position, int coinAmount)
    {
        if (coinDropPrefab == null)
        {
            coinDropPrefab = Resources.Load<GameObject>("Prefabs/DropItem/CoinDrop");
            if (coinDropPrefab == null)
            {
                Debug.LogError("[金币掉落生成] coinDropPrefab为空且无法从Resources加载！");
                return;
            }
        }
        
        // 本地实例化金币掉落物
        GameObject coinObj = Instantiate(coinDropPrefab, position, Quaternion.identity);
        Debug.Log($"[掉落生成] 金币掉落物实例化完成: {coinObj.name} 位置: {position}");
        
        // 设置金币数量
        CoinDropItem coinItem = coinObj.GetComponent<CoinDropItem>();
        if (coinItem != null)
        {
            Debug.Log($"[掉落生成] 找到CoinDropItem组件，设置金币数量: {coinAmount}");
            coinItem.SetCoinAmount(coinAmount);
        }
        else
        {
            Debug.LogError("[掉落生成] 金币掉落物缺少CoinDropItem组件！");
        }
        
        Debug.Log($"本地生成金币掉落: {coinAmount} 位置: {position}");
    }
    
    /// <summary>
    /// 本地生成生命掉落
    /// </summary>
    private void GenerateHealthDropLocal(Vector3 position)
    {
        if (healthDropPrefab == null)
        {
            healthDropPrefab = Resources.Load<GameObject>("Prefabs/DropItem/HealthDropItem");
            if (healthDropPrefab == null)
            {
                Debug.LogError("[生命掉落生成] healthDropPrefab为空且无法从Resources加载！");
                return;
            }
        }
        
        // 本地实例化生命掉落物
        GameObject healthObj = Instantiate(healthDropPrefab, position, Quaternion.identity);
        
        Debug.Log($"本地生成生命掉落: {healthDropAmount} 位置: {position}");
    }
    
    /// <summary>
    /// 计算金币掉落数量
    /// </summary>
    private int CalculateCoinAmount(int enemyLevel, NetworkEnemy.EnemyType enemyType, bool isElite)
    {
        // 获取对应敌人类型的掉落配置
        DropProfile profile = dropProfiles.ContainsKey(enemyType) ? dropProfiles[enemyType] : new DropProfile();
        
        // 基础金币数量
        float minCoin = Mathf.Max(profile.coinMin, minCoinDrop);
        float maxCoin = Mathf.Min(profile.coinMax > 0 ? profile.coinMax : maxCoinDrop, maxCoinDrop);
        
        // 根据敌人等级调整
        minCoin *= (1f + enemyLevel * 0.1f);
        maxCoin *= (1f + enemyLevel * 0.1f);
        
        // 精英敌人额外奖励
        if (isElite)
        {
            minCoin *= 1.5f;
            maxCoin *= 2f;
        }
        
        int coinAmount = Mathf.RoundToInt(Random.Range(minCoin, maxCoin));
        
        // 应用道具的掉落率加成
        float dropMultiplier = ItemManager.Instance?.GetDropRateMultiplier() ?? 1f;
        if (dropMultiplier > 1f)
        {
            coinAmount = Mathf.RoundToInt(coinAmount * dropMultiplier);
            Debug.Log($"掉落率加成应用: 原始 × {dropMultiplier:F2} = {coinAmount}");
        }
        
        return Mathf.Max(coinAmount, 1); // 至少1个金币
    }
    
    #endregion
    
    #region 本地拾取处理方法
    
    /// <summary>
    /// 本地金币拾取处理
    /// </summary>
    public void HandleCoinPickupLocal(int amount)
    {
        // 统一使用WeaponUpgradeSystem管理金币
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponUpgradeSystem.Instance.AddCoins(amount);
            
            // 播放拾取音效
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("Coin");
            }
            
            Debug.Log($"本地拾取金币: {amount}，当前总金币: {WeaponUpgradeSystem.Instance.playerCoins}");
        }
        else
        {
            Debug.LogWarning("WeaponUpgradeSystem未初始化，无法添加金币");
        }
    }
    
    /// <summary>
    /// 本地武器拾取处理
    /// </summary>
    public void HandleWeaponPickupLocal(string weaponID)
    {
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponUpgradeSystem.Instance.UnlockWeapon(weaponID);
            Debug.Log($"本地拾取武器: {weaponID}");
        }
    }
    
    /// <summary>
    /// 本地升级拾取处理
    /// </summary>
    public void HandleUpgradePickupLocal(string weaponID, string upgradeName)
    {
        // 统一使用WeaponUpgradeSystem管理升级
        if (WeaponUpgradeSystem.Instance != null)
        {
            var weapon = WeaponUpgradeSystem.Instance.GetWeaponData(weaponID);
            if (weapon != null)
            {
                var upgrade = weapon.availableUpgrades.Find(u => u.upgradeName == upgradeName);
                if (upgrade != null)
                {
                    upgrade.upgradeLevel++;
                    upgrade.isObtained = true;
                    
                    // 播放拾取音效
                    if (AudioManager.Instance != null)
                    {
                        AudioManager.Instance.PlayRandomUpgradeSound();
                    }
                    
                    Debug.Log($"本地拾取升级: {weapon.weaponName} - {upgradeName} 等级: {upgrade.upgradeLevel}");
                    
                    // 触发武器升级事件
                    WeaponUpgradeSystem.TriggerWeaponUpgradeEvent(weaponID);
                }
                else
                {
                    Debug.LogWarning($"未找到升级配件: {upgradeName} for weapon {weaponID}");
                }
            }
            else
            {
                Debug.LogWarning($"未找到武器: {weaponID}");
            }
        }
        else
        {
            Debug.LogWarning("WeaponUpgradeSystem未初始化，无法应用升级");
        }
    }
    
    /// <summary>
    /// 本地生命拾取处理
    /// </summary>
    public void HandleHealthPickupLocal(float amount)
    {
        // 查找本地玩家
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        PlayerStats localPlayerStats = null;
        
        foreach (GameObject player in players)
        {
            PlayerStats stats = player.GetComponent<PlayerStats>();
            if (stats != null)
            {
                // 检查是否是本地玩家
                PhotonView photonView = stats.GetComponent<PhotonView>();
                if (photonView != null)
                {
                    // 网络模式：检查是否是本地控制的玩家
                    if (photonView.IsMine)
                    {
                        localPlayerStats = stats;
                        break;
                    }
                }
                else
                {
                    // 单人模式：第一个找到的玩家就是本地玩家
                    localPlayerStats = stats;
                    break;
                }
            }
        }
        
        if (localPlayerStats != null)
        {
            localPlayerStats.RestoreHealth(amount);
            
            // 播放拾取音效
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySound("Health");
            }
            
            Debug.Log($"本地拾取生命: {amount}，玩家当前生命值: {localPlayerStats.currentHealth}/{localPlayerStats.maxHealth}");
        }
        else
        {
            Debug.LogWarning("未找到本地玩家，无法恢复生命值");
        }
    }
    
    /// <summary>
    /// 测试统一掉落系统
    /// </summary>
    [ContextMenu("测试统一掉落系统")]
    public void TestUnifiedDropSystem()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Debug.LogWarning("只有主机可以测试掉落系统");
            return;
        }
        
        Debug.Log("=== 测试统一掉落系统 ===");
        
        // 模拟敌人数据
        int testEnemyLevel = 3;
        NetworkEnemy.EnemyType testEnemyType = NetworkEnemy.EnemyType.Basic;
        bool testIsElite = false;
        Vector3 testPosition = transform.position + Vector3.right * 2f;
        
        // 计算掉落数据
        DropData dropData = CalculateDropData(testEnemyLevel, testEnemyType, testIsElite);
        
        Debug.Log($"掉落测试结果:");
        Debug.Log($"  道具掉落: {dropData.shouldDropItem} ({(dropData.isWeapon ? "武器" : "升级")})");
        Debug.Log($"  金币掉落: {dropData.shouldDropCoin} (数量: {dropData.coinAmount})");
        Debug.Log($"  生命掉落: {dropData.shouldDropHealth}");
        
        // 执行掉落RPC
        photonView.RPC("GenerateDropsRPC", RpcTarget.All, 
                      999, testEnemyLevel, (int)testEnemyType, testIsElite, 
                      testPosition.x, testPosition.y,
                      dropData.shouldDropItem, dropData.isWeapon, dropData.itemID,
                      dropData.shouldDropCoin, dropData.coinAmount,
                      dropData.shouldDropHealth);
        
        Debug.Log("=== 掉落测试完成 ===");
    }
    
    #endregion
}
