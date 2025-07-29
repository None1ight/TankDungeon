using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

public class EnemySpawner : MonoBehaviourPun
{
    [Header("敌人生成设置")]
    public GameObject[] enemyPrefabs;
    public Transform[] spawnPoints;
    public float spawnInterval = 3f;
    public int maxEnemiesPerRoom = 5;
    public bool spawnOnStart = true;
    
    [Header("生成控制")]
    public bool isSpawning = false;
    public int currentEnemyCount = 0;
    [Tooltip("总敌人生成数量")]
    public int totalEnemiesSpawned = 0;
    
    //  难度调节区域
    [System.Serializable]
    public class SpawnDifficultySettings
    {
        [Header("生成频率调节")]
        public float spawnIntervalMultiplier = 1f;
        public int maxEnemiesMultiplier = 1;
        public bool enableWaveSpawning = false;
        public int waveSize = 3;
        public float waveInterval = 10f;
        
        [Header("敌人类型调节")]
        public float basicEnemyChance = 0.4f;
        public float fastEnemyChance = 0.3f;
        public float tankEnemyChance = 0.2f;
        public float rangedEnemyChance = 0.1f;
        public float bossEnemyChance = 0.0f;
        
        [Header("特殊生成规则")]
        [Tooltip("是否启用精英敌人")]
        public bool enableEliteEnemies = false;
        [Tooltip("是否启用Boss生成")]
        public bool enableBossSpawning = false;
        [Tooltip("是否启用群体生成")]
        public bool enableGroupSpawning = false;
    }
    
    public SpawnDifficultySettings spawnDifficulty = new SpawnDifficultySettings();
    
    private float lastSpawnTime = 0f;
    private List<GameObject> spawnedEnemies = new List<GameObject>();
    
    // 添加字段
    public int roomID = -1;
    
    private void Start()
    {
        if (spawnOnStart && photonView.IsMine)
        {
            StartSpawning();
        }
    }
    
    private void Update()
    {
        if (isSpawning && photonView.IsMine)
        {
            CheckSpawnConditions();
        }
    }
    
    /// <summary>
    /// 开始生成
    /// </summary>
    [PunRPC]
    public void StartSpawning()
    {
        isSpawning = true;
        lastSpawnTime = Time.time;
        Debug.Log("敌人生成器开始工作");
    }
    
    /// <summary>
    /// 停止生成
    /// </summary>
    [PunRPC]
    public void StopSpawning()
    {
        isSpawning = false;
        Debug.Log("敌人生成器停止工作");
    }
    
    /// <summary>
    /// 检查生成条件
    /// </summary>
    private void CheckSpawnConditions()
    {
        if (Time.time - lastSpawnTime >= spawnInterval * spawnDifficulty.spawnIntervalMultiplier)
        {
            if (currentEnemyCount < maxEnemiesPerRoom * spawnDifficulty.maxEnemiesMultiplier)
            {
                SpawnEnemy();
                lastSpawnTime = Time.time;
            }
        }
    }
    
    /// <summary>
    /// 生成敌人
    /// </summary>
    [PunRPC]
    public void SpawnEnemy()
    {
        if (!photonView.IsMine) return;
        
        GameObject enemyPrefab = SelectEnemyPrefab();
        Transform spawnPoint = SelectSpawnPoint();
        
        if (enemyPrefab != null && spawnPoint != null)
        {
            GameObject enemy = PhotonNetwork.Instantiate(enemyPrefab.name, spawnPoint.position, spawnPoint.rotation);
            
            if (enemy != null)
            {
                spawnedEnemies.Add(enemy);
                currentEnemyCount++;
                totalEnemiesSpawned++;
                
                // 应用难度设置到生成的敌人
                NetworkEnemy networkEnemy = enemy.GetComponent<NetworkEnemy>();
                if (networkEnemy != null)
                {
                    // 设置房间ID
                    networkEnemy.spawnRoomID = roomID;
                    
                    // 应用难度设置
                    ApplyDifficultyToEnemy(networkEnemy);
                    
                    // 注册敌人到特定房间
                    if (roomID >= 0 && EnemyManager.Instance != null)
                    {
                        EnemyManager.Instance.RegisterEnemyToRoom(networkEnemy, roomID);
                    }
                }
                
                Debug.Log($"生成敌人: {enemy.name}, 房间ID: {roomID}, 当前敌人数量: {currentEnemyCount}");
            }
        }
    }
    
    /// <summary>
    /// 选择敌人预制体
    /// </summary>
    private GameObject SelectEnemyPrefab()
    {
        if (enemyPrefabs == null || enemyPrefabs.Length == 0)
        {
            Debug.LogWarning("没有配置敌人预制体！");
            return null;
        }
        
        float randomValue = Random.Range(0f, 1f);
        float cumulativeChance = 0f;
        
        // 根据难度设置选择敌人类型
        if (randomValue < spawnDifficulty.basicEnemyChance)
        {
            return GetEnemyPrefabByType(NetworkEnemy.EnemyType.Basic);
        }
        cumulativeChance += spawnDifficulty.basicEnemyChance;
        
        if (randomValue < cumulativeChance + spawnDifficulty.fastEnemyChance)
        {
            return GetEnemyPrefabByType(NetworkEnemy.EnemyType.Fast);
        }
        cumulativeChance += spawnDifficulty.fastEnemyChance;
        
        if (randomValue < cumulativeChance + spawnDifficulty.tankEnemyChance)
        {
            return GetEnemyPrefabByType(NetworkEnemy.EnemyType.Tank);
        }
        cumulativeChance += spawnDifficulty.tankEnemyChance;
        
        if (randomValue < cumulativeChance + spawnDifficulty.rangedEnemyChance)
        {
            return GetEnemyPrefabByType(NetworkEnemy.EnemyType.Ranged);
        }
        cumulativeChance += spawnDifficulty.rangedEnemyChance;
        
        if (randomValue < cumulativeChance + spawnDifficulty.bossEnemyChance)
        {
            return GetEnemyPrefabByType(NetworkEnemy.EnemyType.Boss);
        }
        
        // 默认返回基础敌人
        return GetEnemyPrefabByType(NetworkEnemy.EnemyType.Basic);
    }
    
    /// <summary>
    /// 根据类型获取敌人预制体
    /// </summary>
    private GameObject GetEnemyPrefabByType(NetworkEnemy.EnemyType type)
    {
        foreach (GameObject prefab in enemyPrefabs)
        {
            NetworkEnemy enemy = prefab.GetComponent<NetworkEnemy>();
            if (enemy != null && enemy.enemyType == type)
            {
                return prefab;
            }
        }
        
        // 如果没找到指定类型，返回第一个
        return enemyPrefabs[0];
    }
    
    /// <summary>
    /// 选择生成点
    /// </summary>
    private Transform SelectSpawnPoint()
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("没有配置生成点！");
            return transform;
        }
        
        return spawnPoints[Random.Range(0, spawnPoints.Length)];
    }
    
    /// <summary>
    /// 应用难度设置到敌人
    /// </summary>
    private void ApplyDifficultyToEnemy(NetworkEnemy enemy)
    {
        // 这里可以根据当前关卡、玩家等级等动态调整难度
        int currentLevel = GameManager.Instance?.currentLevel ?? 1;
        
        // 根据关卡调整难度
        enemy.difficultySettings.healthMultiplier = 1f + (currentLevel - 1) * 0.2f;
        enemy.difficultySettings.damageMultiplier = 1f + (currentLevel - 1) * 0.15f;
        enemy.difficultySettings.speedMultiplier = 1f + (currentLevel - 1) * 0.1f;
        
        // 应用设置
        enemy.ApplyDifficultySettings();
    }
    
    /// <summary>
    /// 清理死亡的敌人
    /// </summary>
    /// <param name="enemy"> 死亡的敌人 </param>
    public void RemoveDeadEnemy(GameObject enemy)
    {
        if (spawnedEnemies.Contains(enemy))
        {
            spawnedEnemies.Remove(enemy);
            currentEnemyCount--;
        }
    }
    
    /// <summary>
    /// 清理所有敌人
    /// </summary>
    [PunRPC]
    public void ClearAllEnemies()
    {
        foreach (GameObject enemy in spawnedEnemies)
        {
            if (enemy != null)
            {
                PhotonNetwork.Destroy(enemy);
            }
        }
        
        spawnedEnemies.Clear();
        currentEnemyCount = 0;
    }
    
    /// <summary>
    /// 设置难度
    /// </summary>
    /// <param name="healthMultiplier"> 生命值倍率 </param>
    /// <param name="damageMultiplier"> 伤害倍率 </param>
    /// <param name="speedMultiplier"> 速度倍率 </param>
    [PunRPC]
    public void SetDifficulty(float healthMultiplier, float damageMultiplier, float speedMultiplier)
    {
        spawnDifficulty.spawnIntervalMultiplier = 1f / healthMultiplier; // 生命值越高，生成越慢
        //TODO: 其他难度设置...
    }
} 