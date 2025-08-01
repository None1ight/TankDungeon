using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

public class EnemyManager : MonoBehaviourPun
{
    public static EnemyManager Instance { get; private set; }
    
    [Header("敌人管理设置")]
    public List<NetworkEnemy> activeEnemies = new List<NetworkEnemy>();
    public List<RoomEnemyController> roomControllers = new List<RoomEnemyController>();
    
    [Header("全局难度配置")]
    public EnemyDifficultyConfig globalDifficultyConfig;
    
    //  全局难度设置（保留兼容性）
    [System.Serializable]
    public class GlobalDifficultySettings
    {
        [Header("基础难度")]
        public int currentLevel = 1;
        public float globalHealthMultiplier = 1f;
        public float globalDamageMultiplier = 1f;
        public float globalSpeedMultiplier = 1f;
        
        [Header("特殊事件")]
        public bool enableBossEvents = false;
        public bool enableEliteEvents = false;
        public bool enableHordeEvents = false;
        
        [Header("AI增强")]
        public bool enableGroupTactics = false;// 启用群体战术  
        public bool enableRetreatBehavior = false;// 启用撤退行为
        public bool enableFlankingBehavior = false;// 启用侧翼行为
        
        [Header("奖励调节")]
        public float experienceMultiplier = 1f;
        public float dropRateMultiplier = 1f;
        public bool enableRareDrops = false;
    }
    
    public GlobalDifficultySettings globalDifficulty = new GlobalDifficultySettings();
    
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
    }
    
    private void Start()
    {
        // 注册敌人死亡事件
        GameManager.OnGameStateChanged += OnGameStateChanged;
    }
    
    /// <summary>
    /// 注册活跃敌人
    /// </summary>
    /// <param name="enemy"> 活跃敌人 </param>
    public void RegisterEnemy(NetworkEnemy enemy)
    {
        if (!activeEnemies.Contains(enemy))
        {
            activeEnemies.Add(enemy);
            Debug.Log($"注册敌人: {enemy.name}, 当前敌人数量: {activeEnemies.Count}");
        }
    }
    
    /// <summary>
    /// 注销敌人
    /// </summary>
    /// <param name="enemy"> 敌人 </param>
    public void UnregisterEnemy(NetworkEnemy enemy)
    {
        if (activeEnemies.Contains(enemy))
        {
            activeEnemies.Remove(enemy);
            Debug.Log($"注销敌人: {enemy.name}, 当前敌人数量: {activeEnemies.Count}");
        }
    }
    
    /// <summary>
    /// 注册房间敌人控制器
    /// </summary>
    /// <param name="roomController"> 房间敌人控制器 </param>
    public void RegisterRoomController(RoomEnemyController roomController)
    {
        if (!roomControllers.Contains(roomController))
        {
            roomControllers.Add(roomController);
            // Debug.Log($"注册房间敌人控制器: 房间 {roomController.roomID}");
        }
    }
    
    /// <summary>
    /// 注销房间敌人控制器
    /// </summary>
    /// <param name="roomController"> 房间敌人控制器 </param>
    public void UnregisterRoomController(RoomEnemyController roomController)
    {
        if (roomControllers.Contains(roomController))
        {
            roomControllers.Remove(roomController);
            // Debug.Log($"注销房间敌人控制器: 房间 {roomController.roomID}");
        }
    }
    
    /// <summary>
    /// 更新全局难度
    /// </summary>
    /// <param name="level"> 关卡 </param>
    [PunRPC]
    public void UpdateGlobalDifficulty(int level)
    {
        globalDifficulty.currentLevel = level;
        
        // 根据关卡调整全局难度
        globalDifficulty.globalHealthMultiplier = 1f + (level - 1) * 0.3f;
        globalDifficulty.globalDamageMultiplier = 1f + (level - 1) * 0.2f;
        globalDifficulty.globalSpeedMultiplier = 1f + (level - 1) * 0.1f;
        
        // 应用难度到所有活跃敌人
        ApplyGlobalDifficultyToAllEnemies();
        
        Debug.Log($"更新全局难度 - 关卡: {level}, 生命值倍数: {globalDifficulty.globalHealthMultiplier}");
    }
    
    /// <summary>
    /// 为所有敌人应用全局难度 （兼容旧系统）
    /// </summary>
#pragma warning disable CS0618 // 保留向后兼容性，推荐使用 EnemyDifficultyConfig 系统
    private void ApplyGlobalDifficultyToAllEnemies()
    {
        foreach (NetworkEnemy enemy in activeEnemies)
        {
            if (enemy != null)
            {
                enemy.difficultySettings.healthMultiplier *= globalDifficulty.globalHealthMultiplier;
                enemy.difficultySettings.damageMultiplier *= globalDifficulty.globalDamageMultiplier;
                enemy.difficultySettings.speedMultiplier *= globalDifficulty.globalSpeedMultiplier;
                
                enemy.ApplyDifficultySettings();
            }
        }
    }
#pragma warning restore CS0618
    
    /// <summary>
    /// 游戏状态变化处理
    /// </summary>
    /// <param name="newState"> 新状态 </param>
    private void OnGameStateChanged(GameManager.GameState newState)
    {
        switch (newState)
        {
            case GameManager.GameState.Playing:
                // 新系统中房间控制器会根据玩家进入自动处理敌人生成
                Debug.Log("游戏开始，房间控制器将根据玩家进入自动生成敌人");
                break;
                
            case GameManager.GameState.Paused:
            case GameManager.GameState.GameOver:
            case GameManager.GameState.Victory:
                if (photonView.IsMine)
                {
                    // 停止所有房间的敌人生成
                    foreach (RoomEnemyController controller in roomControllers)
                    {
                        if (controller != null)
                        {
                            controller.ClearAllEnemies();
                        }
                    }
                }
                break;
        }
    }
    
    /// <summary>
    /// 获取当前敌人数量
    /// </summary>
    public int GetCurrentEnemyCount()
    {
        return activeEnemies.Count;
    }
    
    /// <summary>
    /// 检查是否所有敌人都被消灭
    /// </summary>
    public bool AreAllEnemiesDefeated()
    {
        return activeEnemies.Count == 0;
    }

    // 添加字段
    private Dictionary<int, List<NetworkEnemy>> enemiesByRoom  = new Dictionary<int, List<NetworkEnemy>>();

    /// <summary>
    /// 按房间ID注册敌人
    /// </summary>
    public void RegisterEnemyToRoom(NetworkEnemy enemy, int roomID)
    {
        if (!enemiesByRoom.ContainsKey(roomID))
        {
            enemiesByRoom[roomID] = new List<NetworkEnemy>();
        }
        
        if (!enemiesByRoom[roomID].Contains(enemy))
        {
            enemiesByRoom[roomID].Add(enemy);
        }
    }

    /// <summary>
    /// 从房间中注销敌人
    /// </summary>
    public void UnregisterEnemyFromRoom(NetworkEnemy enemy, int roomID)
    {
        if (enemiesByRoom.ContainsKey(roomID))
        {
            enemiesByRoom[roomID].Remove(enemy);
            
            // 检查房间是否已清理
            CheckRoomCleared(roomID);
        }
    }

    /// <summary>
    /// 检查指定房间是否已清理
    /// </summary>
    private void CheckRoomCleared(int roomID)
    {
        if (enemiesByRoom.ContainsKey(roomID) && enemiesByRoom[roomID].Count == 0)
        {
            // 通知房间已清理
            if (DungeonManager.Instance != null)
            {
                DungeonRoom room = DungeonManager.Instance.GetRoomByID(roomID);
                if (room != null)
                {
                    room.photonView.RPC("RoomCleared", RpcTarget.All);
                }
            }
        }
    }

    /// <summary>
    /// 获取指定房间的敌人数量
    /// </summary>
    public int GetEnemyCountInRoom(int roomID)
    {
        if (enemiesByRoom.ContainsKey(roomID))
        {
            return enemiesByRoom[roomID].Count;
        }
        return 0;
    }

    /// <summary>
    /// 获取指定房间的所有敌人
    /// </summary>
    public List<NetworkEnemy> GetEnemiesInRoom(int roomID)
    {
        if (enemiesByRoom.ContainsKey(roomID))
        {
            return enemiesByRoom[roomID];
        }
        return new List<NetworkEnemy>();
    }
    
    /// <summary>
    /// 更新全局难度配置
    /// </summary>
    public void UpdateGlobalDifficultyConfig(int level)
    {
        if (globalDifficultyConfig != null)
        {
            globalDifficultyConfig.UpdateDifficultyForLevel(level);
            
            // 应用到所有房间控制器
            foreach (RoomEnemyController controller in roomControllers)
            {
                if (controller != null)
                {
                    controller.UpdateDifficultyConfig(globalDifficultyConfig);
                }
            }
            
            Debug.Log($"更新全局难度配置到等级 {level}");
        }
    }
    
    /// <summary>
    /// 获取房间控制器
    /// </summary>
    public RoomEnemyController GetRoomController(int roomID)
    {
        return roomControllers.Find(controller => controller.roomID == roomID);
    }
    
    /// <summary>
    /// 获取所有已清理的房间数量
    /// </summary>
    public int GetClearedRoomsCount()
    {
        int clearedCount = 0;
        foreach (RoomEnemyController controller in roomControllers)
        {
            if (controller != null && controller.IsRoomCleared())
            {
                clearedCount++;
            }
        }
        return clearedCount;
    }
    
    /// <summary>
    /// 检查所有房间是否已清理
    /// </summary>
    public bool AreAllRoomsCleared()
    {
        foreach (RoomEnemyController controller in roomControllers)
        {
            if (controller != null && !controller.IsRoomCleared() && 
                controller.roomType != RoomEnemyController.RoomType.Start)
            {
                return false;
            }
        }
        return true;
    }
    
    /// <summary>
    /// 强制清理所有房间
    /// </summary>
    [PunRPC]
    public void ClearAllRooms()
    {
        foreach (RoomEnemyController controller in roomControllers)
        {
            if (controller != null)
            {
                controller.ClearAllEnemies();
            }
        }
        
        // 清理活跃敌人列表
        activeEnemies.Clear();
        
        Debug.Log("强制清理所有房间的敌人");
    }
    
    /// <summary>
    /// 通过EnemyManager启动房间敌人生成（用于运行时生成的房间）
    /// </summary>
    [PunRPC]
    public void StartRoomSpawning(int roomID)
    {
        RoomEnemyController controller = GetRoomController(roomID);
        if (controller != null)
        {
            controller.StartEnemySpawning();
            Debug.Log($"通过EnemyManager启动房间 {roomID} 的敌人生成");
        }
        else
        {
            Debug.LogWarning($"无法找到房间 {roomID} 的控制器");
        }
    }
} 