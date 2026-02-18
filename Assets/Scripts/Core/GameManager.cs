using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.Pun;
using System;

public class GameManager : MonoBehaviourPun
{
    public static GameManager Instance { get; private set; }
    
    [Header("游戏设置")]
    public int currentLevel = 1;
    public int maxLevel = 10;
    public int maxPlayers = 4;
    public bool isMultiplayer = false;
    
    [Header("游戏状态")]
    public GameState currentGameState = GameState.MainMenu;
    
    [Header("玩家管理")]
    public List<PlayerController> activePlayers = new List<PlayerController>();
    
    // 主机玩家追踪
    private int originalHostActorNumber = -1;
    
    [Header("地牢生成")]
    public DungeonGenerator dungeonGenerator;
    
    [Header("武器系统")]
    public WeaponSystemManager weaponSystemManager;
    public BulletPrefabManager bulletPrefabManager;
    
    [Header("性能管理")]
    public FrameRateManager frameRateManager;
    
    // 事件
    public static event Action<GameState> OnGameStateChanged;
    public static event Action<int> OnLevelChanged;
    public static event Action OnGameOver;
    public static event Action OnVictory;
    // 已修改 - 原OnUpgradeTime事件改为武器升级事件
    public static event Action OnWeaponUpgradeTime;
    
    public enum GameState
    {
        MainMenu,
        Loading,
        Playing,
        Paused,
        GameOver,
        Victory,
        Upgrading,
        WaitingForHost // 新增状态：等待主机加载下一关
    }
    
    private void Awake()
    {
        // 单例模式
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
        InitializeGame();
        
        // 订阅玩家事件
        PlayerStats.OnPlayerDied += OnPlayerDied;
        
        // 注册网络事件
        if (PhotonNetworkManager.Instance != null)
        {
            PhotonNetworkManager.Instance.OnGameStateChanged += OnNetworkGameStateChanged;
            PhotonNetworkManager.Instance.OnPlayerSpawned += OnPlayerSpawned;
            PhotonNetworkManager.Instance.OnPlayerLeftRoomEvent += OnPlayerLeftRoom;
        }
    }
    
    private void InitializeGame()
    {
        // 初始化地牢生成器
        if (dungeonGenerator == null)
        {
            dungeonGenerator = FindObjectOfType<DungeonGenerator>();
        }
        
        // 初始化子弹预制体管理器
        if (bulletPrefabManager == null)
        {
            bulletPrefabManager = FindObjectOfType<BulletPrefabManager>();
            if (bulletPrefabManager == null)
            {
                GameObject bulletManagerObj = new GameObject("BulletPrefabManager");
                bulletManagerObj.transform.SetParent(transform);
                bulletPrefabManager = bulletManagerObj.AddComponent<BulletPrefabManager>();
                Debug.Log("自动创建 BulletPrefabManager");
            }
        }
        
        // 初始化武器系统管理器
        if (weaponSystemManager == null)
        {
            weaponSystemManager = FindObjectOfType<WeaponSystemManager>();
            if (weaponSystemManager == null)
            {
                GameObject weaponManagerObj = new GameObject("WeaponSystemManager");
                weaponManagerObj.transform.SetParent(transform);
                weaponSystemManager = weaponManagerObj.AddComponent<WeaponSystemManager>();
                Debug.Log("自动创建 WeaponSystemManager");
            }
        }
        
        // 初始化帧率管理器
        if (frameRateManager == null)
        {
            frameRateManager = FindObjectOfType<FrameRateManager>();
            if (frameRateManager == null)
            {
                GameObject frameRateManagerObj = new GameObject("FrameRateManager");
                frameRateManagerObj.transform.SetParent(transform);
                frameRateManager = frameRateManagerObj.AddComponent<FrameRateManager>();
                Debug.Log("自动创建 FrameRateManager - 帧率锁定在75fps");
            }
        }
        
        // 设置游戏状态
        SetGameState(GameState.MainMenu);
    }

    #region 游戏状态管理
    [PunRPC]
    public void SetGameState(GameState newState)
    {
        if (currentGameState == newState) return;

        GameState oldState = currentGameState;
        currentGameState = newState;

        Debug.Log($"GameManager: 游戏状态从 {oldState} 变更为 {newState}");
        
        switch (newState)
        {
            case GameState.MainMenu:
                Time.timeScale = 1f;
                break;
            case GameState.Loading:
                Time.timeScale = 1f;
                break;
            case GameState.Playing:
                Time.timeScale = 1f;
                break;
            case GameState.Paused:
                // 联机模式下不暂停时间
                if (!isMultiplayer)
                {
                    Time.timeScale = 0f;
                }
                break;
            case GameState.GameOver:
                Debug.Log("GameManager: 进入GameOver状态");
                // 联机模式下不暂停时间
                if (!isMultiplayer)
                {
                    Time.timeScale = 0f;
                }
                OnGameOver?.Invoke();
                break;
            case GameState.Victory:
                // 联机模式下不暂停时间
                if (!isMultiplayer)
                {
                    Time.timeScale = 0f;
                }
                OnVictory?.Invoke();
                break;
            case GameState.Upgrading:
                // 联机模式下不暂停时间
                if (!isMultiplayer)
                {
                    Time.timeScale = 0f;
                }
                OnWeaponUpgradeTime?.Invoke(); // 改为武器升级事件
                break;
            case GameState.WaitingForHost:
                // 联机模式下不暂停时间
                if (!isMultiplayer)
                {
                    Time.timeScale = 0f;
                }
                break;
        }

        Debug.Log($"GameManager: 准备触发OnGameStateChanged事件，订阅者数量: {OnGameStateChanged?.GetInvocationList()?.Length ?? 0}");
        OnGameStateChanged?.Invoke(newState);
    }

    /// <summary>
    /// 开始新游戏
    /// </summary>
    /// <param name="multiplayer">是否是多人游戏</param>
    public void StartNewGame(bool multiplayer = false)
    {
        isMultiplayer = multiplayer;
        
        // 记录原始主机（在多人模式下）
        if (multiplayer && PhotonNetwork.IsConnected)
        {
            originalHostActorNumber = PhotonNetwork.MasterClient.ActorNumber;
        }
        
        // 重置单人模式PlayerID计数器
        if (!multiplayer)
        {
            PlayerController.ResetSinglePlayerIDCounter();

        }
        
        Debug.Log($"开始新游戏 - 是否多人模式: {multiplayer}, PhotonView存在: {photonView != null}");
        
        // 设置游戏状态为加载中
        if (isMultiplayer && PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Loading);
            photonView.RPC("SetLevel", RpcTarget.All, 1);
        }
        else if (!isMultiplayer)
        {
            // 单机模式直接设置
            SetGameStateLocal(GameState.Loading);
            SetLevelLocal(1);
        }
        
        // 修复地牢生成同步问题
        if (isMultiplayer)
        {
            // 多人模式：只有主客户端生成地牢并同步
            if (PhotonNetwork.IsMasterClient && dungeonGenerator != null)
            {
                // Debug.Log("[主客户端] 开始生成地牢并同步给所有客户端");
                
                // 生成唯一的随机种子
                int dungeonSeed = UnityEngine.Random.Range(1, int.MaxValue);
                Debug.Log($"[主客户端] 地牢种子: {dungeonSeed}");
                
                // 将种子同步给所有客户端（包括自己）
                photonView.RPC("SyncDungeonSeed", RpcTarget.All, dungeonSeed, currentLevel);
                
                // 延迟通知地牢生成完成
                StartCoroutine(NotifyDungeonComplete());
            }
            else
            {
                Debug.Log("[客户端] 等待主客户端同步地牢数据...");
                // 客户端等待RPC调用，不执行任何操作
            }
        }
        else
        {
            // 单机模式：直接生成地牢
            if (dungeonGenerator != null)
            {
                dungeonGenerator.GenerateDungeon(currentLevel);
                SetGameState(GameState.Playing);
            }
        }
        
        Debug.Log($"游戏初始化完成 - 关卡: {currentLevel}");
    }

    private IEnumerator ForceSetPlayingState()
    {
        yield return new WaitForSeconds(1f);
        SetGameState(GameState.Playing);
        Debug.Log("强制设置游戏状态为 Playing");
    }

    // 延迟生成玩家（等待地牢生成完成）
    private IEnumerator SpawnPlayersAfterDungeon(bool isMultiplayer)
    {
        // 等待一帧确保地牢生成完成
        yield return new WaitForEndOfFrame();
        
        if (isMultiplayer)
        {
            // 多人模式：通过网络生成玩家
            if (PhotonNetworkManager.Instance != null)
            {
                PhotonNetworkManager.Instance.SpawnPlayer();
            }
            else
            {
                Debug.LogError("PhotonNetworkManager 未找到！无法在多人模式下生成玩家。");
            }
        }
        else
        {
            // 单机模式：直接生成本地玩家
            SpawnLocalPlayer();
        }
        
        // 设置游戏状态为进行中
        if (isMultiplayer && PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Playing);
        }
        else if (!isMultiplayer)
        {
            SetGameStateLocal(GameState.Playing);
        }
    }

    // 单机模式玩家生成
    private void SpawnLocalPlayer()
    {
        // 检查是否有玩家预制体
        if (PhotonNetworkManager.Instance != null && PhotonNetworkManager.Instance.playerPrefab != null)
        {
            Vector3 spawnPosition = GetPlayerSpawnPosition();
            GameObject player = Instantiate(PhotonNetworkManager.Instance.playerPrefab, spawnPosition, Quaternion.identity);
            
            // 设置玩家信息
            PlayerController playerController = player.GetComponent<PlayerController>();
            if (playerController != null)
            {
                playerController.playerID = 1; // 单机模式玩家ID为1
                
                // 禁用网络组件（单机模式不需要）
                NetworkPlayerController networkController = player.GetComponent<NetworkPlayerController>();
                if (networkController != null)
                {
                    networkController.enabled = false;
                }
                
                // 确保启用本地控制
                playerController.enabled = true;
            }
            
            Debug.Log($"单机模式玩家生成成功，位置: {spawnPosition}");
        }
        else
        {
            Debug.LogError("玩家预制体未设置！请在 PhotonNetworkManager 中设置 playerPrefab。");
        }
    }

    // 获取玩家生成位置
    private Vector3 GetPlayerSpawnPosition()
    {
        // 优先从地牢生成器获取起始位置
        if (dungeonGenerator != null)
        {
            // 尝试获取起始房间的位置
            return Vector3.zero; // 这里应该根据你的地牢结构来确定起始位置
        }
        
        // 备用生成位置
        return Vector3.zero;
    }

    /// <summary>
    /// 加载下一关
    /// </summary>
    public void LoadNextLevel()
    {
        Debug.Log($"LoadNextLevel被调用 - 当前关卡: {currentLevel}, 是否多人: {isMultiplayer}, 是否主客户端: {PhotonNetwork.IsMasterClient}");
        
        if (isMultiplayer && PhotonNetwork.IsMasterClient)
        {
            Debug.Log("多人模式：主客户端执行下一关加载");
            // 设置下一关卡
            photonView.RPC("SetLevel", RpcTarget.All, currentLevel + 1);
            
            // 同步下一关加载到所有客户端
            photonView.RPC("OnLoadNextLevel", RpcTarget.All);
            
            // 判断是否达到最大关卡
            if (currentLevel < maxLevel)
            {
                // 继续下一关
                Debug.Log($"继续游戏 - 当前关卡: {currentLevel}/{maxLevel}");
                photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Playing);
            }
            else
            {
                // 达到最大关卡，胜利
                Debug.Log("已达到最大关卡，触发最终胜利");
                photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Victory);
            }
        }
        else if (!isMultiplayer)
        {
            Debug.Log("单机模式：执行下一关加载");
            // 单机模式
            SetLevelLocal(currentLevel + 1);
            
            // 执行本地下一关加载逻辑
            ExecuteLoadNextLevel();
            
            if (currentLevel < maxLevel)
            {
                SetGameStateLocal(GameState.Playing);
            }
            else
            {
                SetGameStateLocal(GameState.Victory);
            }
        }
        else
        {
            Debug.LogWarning("LoadNextLevel被调用但条件不满足 - 可能是非主客户端尝试加载");
        }
    }
    
    /// <summary>
    /// 执行下一关加载的具体逻辑（RPC调用）
    /// </summary>
    [PunRPC]
    void OnLoadNextLevel()
    {
        ExecuteLoadNextLevel();
    }
    
    /// <summary>
    /// 执行下一关加载的核心逻辑
    /// </summary>
    private void ExecuteLoadNextLevel()
    {
        Debug.Log($"开始执行下一关加载 - 关卡: {currentLevel}");
        
        // 1. 关闭Victory面板并恢复游戏UI
        CloseVictoryPanelAndRestoreGameUI();
        
        // 2. 清理EndRoom传送门
        ClearEndRoomPortals();
        
        // 3. 清理当前关卡的敌人
        ClearAllEnemies();
        
        // 4. 重置玩家状态
        ResetAllPlayers();
        
        // 5. 生成新地牢
        GenerateNewDungeon();
        
        // 6. 传送玩家到新地牢起始位置
        TeleportPlayersToStartRoom();
        
        Debug.Log($"下一关加载完成 - 关卡: {currentLevel}");
    }
    
    /// <summary>
    /// 清理所有敌人
    /// </summary>
    private void ClearAllEnemies()
    {
        Debug.Log("开始清理所有敌人");
        
        // 直接销毁所有Enemy标签的对象
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (GameObject enemy in enemies)
        {
            if (enemy != null)
            {
                if (isMultiplayer && enemy.GetComponent<PhotonView>() != null)
                {
                    PhotonNetwork.Destroy(enemy);
                }
                else
                {
                    Destroy(enemy);
                }
            }
        }
        
        Debug.Log($"已清理 {enemies.Length} 个敌人对象");
    }
    
    /// <summary>
    /// 重置所有玩家状态
    /// </summary>
    private void ResetAllPlayers()
    {
        foreach (var player in activePlayers)
        {
            if (player != null)
            {
                // 恢复血量（RestoreToFullHealth已经包含复活逻辑）
                PlayerStats playerStats = player.GetComponent<PlayerStats>();
                if (playerStats != null)
                {
                    playerStats.RestoreToFullHealth();
                }
                
                // 重新启用玩家控制（防止被禁用）
                player.enabled = true;
                
                Debug.Log($"玩家 {player.playerID} 状态已重置");
            }
        }
        
        // 重新应用武器系统
        ReapplyWeaponSystemToPlayers();
    }
    
    /// <summary>
    /// 生成新地牢
    /// </summary>
    private void GenerateNewDungeon()
    {
        if (dungeonGenerator != null)
        {
            // 联机模式下进行种子同步
            if (isMultiplayer)
            {
                // 只有主机生成种子并同步
                if (PhotonNetwork.IsMasterClient)
                {
                    // 生成新的随机种子
                    int dungeonSeed = UnityEngine.Random.Range(1, int.MaxValue);
                    Debug.Log($"[主机] 生成地牢种子: {dungeonSeed}, 关卡: {currentLevel}");
                    
                    // 同步种子到所有客户端
                    photonView.RPC("SyncDungeonSeed", RpcTarget.All, dungeonSeed, currentLevel);
                }
                // 非主机等待种子同步（在SyncDungeonSeed RPC中生成地牢）
            }
            else
            {
                // 单人模式直接生成
                dungeonGenerator.GenerateDungeon(currentLevel);
                Debug.Log($"新地牢已生成 - 关卡: {currentLevel}");
            }
        }
        else
        {
            Debug.LogError("DungeonGenerator未找到，无法生成新地牢");
        }
    }
    
    /// <summary>
    /// 传送所有玩家到新地牢的起始房间
    /// </summary>
    private void TeleportPlayersToStartRoom()
    {
        // 查找起始房间的生成点
        Vector3 spawnPosition = FindStartRoomSpawnPoint();
        
        foreach (var player in activePlayers)
        {
            if (player != null)
            {
                // 传送玩家到起始位置
                player.transform.position = spawnPosition + GetPlayerOffset(player.playerID);
                
                // 重置玩家移动状态
                Rigidbody2D playerRb = player.GetComponent<Rigidbody2D>();
                if (playerRb != null)
                {
                    playerRb.linearVelocity = Vector2.zero;
                    playerRb.angularVelocity = 0f;
                }
                
                Debug.Log($"玩家 {player.playerID} 已传送到起始房间: {player.transform.position}");
            }
        }
    }
    
    /// <summary>
    /// 查找起始房间的生成点
    /// </summary>
    private Vector3 FindStartRoomSpawnPoint()
    {
        // 查找起始房间
        DungeonRoom[] allRooms = FindObjectsOfType<DungeonRoom>();
        foreach (DungeonRoom room in allRooms)
        {
            if (room.isStartRoom)
            {
                return room.transform.position;
            }
        }
        
        // 如果没找到起始房间，返回原点
        Debug.LogWarning("未找到起始房间，使用原点作为生成位置");
        return Vector3.zero;
    }
    
    /// <summary>
    /// 获取玩家偏移位置（避免多人模式下玩家重叠）
    /// </summary>
    private Vector3 GetPlayerOffset(int playerID)
    {
        float offsetDistance = 2f;
        int index = playerID % 4; // 支持最多4个玩家
        
        Vector3[] offsets = {
            Vector3.zero,                           // 玩家1：中心
            Vector3.right * offsetDistance,        // 玩家2：右边
            Vector3.left * offsetDistance,         // 玩家3：左边
            Vector3.up * offsetDistance            // 玩家4：上边
        };
        
        return offsets[index];
    }
    
    /// <summary>
    /// 关闭Victory面板并恢复游戏UI
    /// </summary>
    private void CloseVictoryPanelAndRestoreGameUI()
    {
        if (UIManager.Instance != null)
        {
            // 隐藏所有面板并显示游戏UI
            UIManager.Instance.ShowGameUI();
            Debug.Log("Victory面板已关闭，游戏UI已恢复");
        }
    }
    
    /// <summary>
    /// 清理所有EndRoom传送门
    /// </summary>
    private void ClearEndRoomPortals()
    {
        Debug.Log("开始清理EndRoom传送门");
        
        // 查找所有EndRoomPortal组件
        EndRoomPortal[] portals = FindObjectsOfType<EndRoomPortal>();
        foreach (EndRoomPortal portal in portals)
        {
            if (portal != null)
            {
                if (isMultiplayer && portal.GetComponent<PhotonView>() != null)
                {
                    PhotonNetwork.Destroy(portal.gameObject);
                }
                else
                {
                    Destroy(portal.gameObject);
                }
            }
        }
        
        Debug.Log($"已清理 {portals.Length} 个EndRoom传送门");
    }

    /// <summary>
    /// 重新应用武器系统到所有玩家（确保武器属性保留）
    /// </summary>
    private void ReapplyWeaponSystemToPlayers()
    {
        if (weaponSystemManager != null)
        {
            foreach (var player in activePlayers)
            {
                if (player != null)
                {
                    // 重新设置玩家的武器系统，保留已有的武器和升级
                    weaponSystemManager.OnPlayerSpawned(player);
                    Debug.Log($"玩家 {player.playerID} 武器系统已重新应用");
                }
            }
            
            Debug.Log("所有玩家的武器属性已保留并重新应用");
        }
    }

    public void PauseGame()
    {
        if (PhotonNetwork.IsMasterClient && currentGameState == GameState.Playing)
        {
            photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Paused);
        }
    }

    public void ResumeGame()
    {
        if (PhotonNetwork.IsMasterClient && currentGameState == GameState.Paused)
        {
            photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Playing);
        }
    }

    public void CompleteUpgrade()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Playing);
        }
    }
    #endregion

    #region 地牢生成网络同步
    
    /// <summary>
    /// 同步地牢种子给所有客户端
    /// </summary>
    [PunRPC]
    void SyncDungeonSeed(int seed, int level)
    {
        Debug.Log($"[所有客户端] 接收到地牢种子: {seed}, 关卡: {level}, 是否主机: {PhotonNetwork.IsMasterClient}");
        
        // 地牢生成器会在GenerateDungeon时自动清理现有地牢
        
        // 使用相同的种子生成地牢
        UnityEngine.Random.InitState(seed);
        Debug.Log($"[所有客户端] 已设置随机种子: {seed}, 当前Random.value: {UnityEngine.Random.value}");
        
        if (dungeonGenerator != null)
        {
            dungeonGenerator.GenerateDungeon(level);
            Debug.Log($"[所有客户端] 使用种子 {seed} 生成地牢完成, Random.value测试: {UnityEngine.Random.value}");
        }
        else
        {
            Debug.LogError("[所有客户端] DungeonGenerator 未找到！");
        }
    }
    
    /// <summary>
    /// 通知所有客户端地牢生成完成
    /// </summary>
    [PunRPC]
    void OnDungeonGenerationComplete()
    {
        Debug.Log("地牢生成完成，开始游戏");
        
        // 显示游戏UI
        UIManager.Instance?.ShowGameUI();
        
        // 播放游戏音乐
        AudioManager.Instance?.PlayGameplayMusic();
        
        // 设置游戏状态为进行中
        SetGameState(GameState.Playing);
        
        // 生成玩家
        if (PhotonNetworkManager.Instance != null)
        {
            PhotonNetworkManager.Instance.SpawnPlayer();
        }
    }
    
    /// <summary>
    /// 延迟通知地牢生成完成（给地牢生成一些时间）
    /// </summary>
    private IEnumerator NotifyDungeonComplete()
    {
        // 等待1秒确保所有客户端完成地牢生成
        yield return new WaitForSeconds(1f);
        
        Debug.Log("[主客户端] 通知所有客户端地牢生成完成");
        photonView.RPC("OnDungeonGenerationComplete", RpcTarget.All);
    }
    
    #endregion

    #region 群体传送RPC
    
    /// <summary>
    /// RPC: 触发群体传送
    /// </summary>
    [PunRPC]
    void TriggerGroupTeleport(int targetRoomID, float posX, float posY, float posZ)
    {
        Vector3 targetPosition = new Vector3(posX, posY, posZ);
        Debug.Log($"[GameManager RPC] 接收到群体传送指令 - 目标房间: {targetRoomID}, 位置: {targetPosition}");
        
        // 查找所有RoomTeleporter并执行传送
        RoomTeleporter[] teleporters = FindObjectsOfType<RoomTeleporter>();
        if (teleporters.Length > 0)
        {
            // 使用第一个找到的传送器来执行群体传送
            teleporters[0].StartCoroutine(teleporters[0].ExecuteGroupTeleport(targetRoomID, targetPosition));

            // 调试：触发传送后打印当前房间
            if (DungeonManager.Instance != null && DungeonManager.Instance.currentPlayerRoom != null)
            {
                var cr = DungeonManager.Instance.currentPlayerRoom;
                Debug.Log($"[调试] 传送调用后当前房间(可能未更新): {cr.roomID} ({cr.roomName})");
            }
        }
        else
        {
            Debug.LogError("未找到RoomTeleporter组件，无法执行群体传送");
        }
    }
    
    #endregion

    #region 关卡管理
    [PunRPC]
    public void SetLevel(int newLevel)
    {
        currentLevel = newLevel;
        OnLevelChanged?.Invoke(currentLevel);
    }
    #endregion
    
    public void RegisterPlayer(PlayerController player)
    {
        if (!activePlayers.Contains(player))
        {
            activePlayers.Add(player);
            Debug.Log($"注册玩家: {player.playerID}，当前玩家数: {activePlayers.Count}");
            
            // 通知武器系统管理器设置新玩家的武器系统
            if (weaponSystemManager != null)
            {
                weaponSystemManager.OnPlayerSpawned(player);
            }

            // 调试：注册玩家后打印当前房间
            if (DungeonManager.Instance != null && DungeonManager.Instance.currentPlayerRoom != null)
            {
                var cr = DungeonManager.Instance.currentPlayerRoom;
                Debug.Log($"[调试] 注册玩家后当前房间: {cr.roomID} ({cr.roomName})");
            }
        }
    }
    
    public void UnregisterPlayer(PlayerController player)
    {
        if (activePlayers.Contains(player))
        {
            activePlayers.Remove(player);
            Debug.Log($"注销玩家: {player.playerID}，当前玩家数: {activePlayers.Count}");
        }
    }
    
    public void OnPlayerDied(int playerID)
    {
        Debug.Log($"玩家 {playerID} 死亡");
        CheckGameOver();
    }
    
    public void CheckGameOver()
    {
        if (currentGameState != GameState.Playing) return;

        int alivePlayers = 0;
        foreach (var player in activePlayers)
        {
            if (player != null && player.isAlive)
            {
                alivePlayers++;
            }
        }

        Debug.Log($"CheckGameOver: 存活玩家数量 = {alivePlayers}, 总玩家数量 = {activePlayers.Count}, 是否多人模式 = {isMultiplayer}");

        if (alivePlayers == 0)
        {
            if (isMultiplayer)
            {
                // 多人模式：只有主客户端可以触发GameOver RPC
                if (PhotonNetwork.IsMasterClient)
                {
                    Debug.Log("多人模式：主客户端触发GameOver");
                    photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.GameOver);
                }
                else
                {
                    Debug.Log("多人模式：非主客户端检测到游戏结束，通知主客户端检查");
                    // 非主客户端通知主客户端检查游戏状态
                    photonView.RPC("RequestGameOverCheck", RpcTarget.MasterClient);
                }
            }
            else
            {
                // 单人模式：直接设置本地状态
                Debug.Log("单人模式：直接触发GameOver");
                SetGameStateLocal(GameState.GameOver);
            }
        }
    }
    
    /// <summary>
    /// RPC方法：请求主客户端检查游戏结束条件
    /// </summary>
    [PunRPC]
    public void RequestGameOverCheck()
    {
        Debug.Log("主客户端收到游戏结束检查请求");
        if (PhotonNetwork.IsMasterClient)
        {
            CheckGameOver();
        }
    }
    
    public void CheckVictory()
    {
        if (currentGameState != GameState.Playing) return;
        
        // 检查是否所有玩家都到达终点
        bool allPlayersAtEnd = true;
        foreach (var player in activePlayers)
        {
            if (player != null && player.isAlive && !player.HasReachedEnd)
            {
                allPlayersAtEnd = false;
                break;
            }
        }
        
        if (allPlayersAtEnd && activePlayers.Count > 0)
        {
            if (isMultiplayer)
            {
                // 多人模式：只有主机可以加载下一关
                if (PhotonNetwork.IsMasterClient)
                {
                    Debug.Log("主机玩家触发下一关加载");
                    // 通知所有玩家进入等待状态
                    photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.WaitingForHost);
                    
                    // 延迟一秒后加载下一关，给UI时间显示等待状态
                    StartCoroutine(DelayedLoadNextLevel());
                }
                else
                {
                    Debug.Log("非主机玩家等待主机加载下一关");
                    // 非主机玩家只能等待
                }
            }
            else
            {
                // 单机模式：直接加载下一关
                LoadNextLevel();
            }
        }
    }
    
    /// <summary>
    /// 延迟加载下一关（给UI时间显示等待状态）
    /// </summary>
    private IEnumerator DelayedLoadNextLevel()
    {
        yield return new WaitForSeconds(1f);
        LoadNextLevel();
    }

    public PlayerController GetLocalPlayer()
    {
        if (PhotonNetwork.InRoom)
        {
            // 多人模式：找到PhotonView.IsMine为true的玩家
            foreach (var player in activePlayers)
            {
                if (player != null && player.photonView != null && player.photonView.IsMine)
                {
                    return player;
                }
            }
        }
        else
        {
            // 单机模式：返回第一个活跃玩家
            if (activePlayers.Count > 0)
            {
                return activePlayers[0];
            }
        }
        return null;
    }

    public List<PlayerController> GetAlivePlayers()
    {
        List<PlayerController> alivePlayers = new List<PlayerController>();
        foreach (var player in activePlayers)
        {
            if (player != null && player.isAlive)
            {
                alivePlayers.Add(player);
            }
        }
        return alivePlayers;
    }
    
    #region 网络事件处理
    
    private void OnNetworkGameStateChanged(int gameState)
    {
        GameState newState = (GameState)gameState;
        SetGameState(newState);
    }
    
    private void OnPlayerSpawned(Vector3 position)
    {
        // 网络玩家生成
        Debug.Log($"Network player spawned at {position}");
    }
    
    private void OnPlayerLeftRoom(Photon.Realtime.Player leftPlayer)
    {
        Debug.Log($"玩家 {leftPlayer.NickName} (ID: {leftPlayer.ActorNumber}) 离开了房间");
        
        // 检查是否是多人游戏模式
        if (!isMultiplayer)
        {
            return;
        }
        
        // 检查离开的玩家是否是原始房主
        bool wasOriginalHost = (leftPlayer.ActorNumber == originalHostActorNumber);
        
        if (wasOriginalHost)
        {
            Debug.Log("房主离开房间，直接结束游戏");
            // 房主离开，直接结束游戏
            SetGameState(GameState.GameOver);
        }
    }
    

    
    #endregion

    #region Unity事件
    private void Update()
    {
        // 处理暂停快捷键
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (currentGameState == GameState.Playing)
            {
                PauseGame();
            }
            else if (currentGameState == GameState.Paused)
            {
                ResumeGame();
            }
        }
        
        // 测试用：按F7键测试CheckVictory功能（模拟所有玩家到达终点）
        if (Input.GetKeyDown(KeyCode.F7))
        {
            Debug.Log("测试CheckVictory功能 - 模拟所有玩家到达终点");
            // 调用所有活跃玩家的ReachEnd方法
            foreach (var player in activePlayers)
            {
                if (player != null)
                {
                    player.ReachEnd();
                }
            }
            CheckVictory();
        }
        
        // 测试用：按F8键测试LoadNextLevel功能
        if (Input.GetKeyDown(KeyCode.F8))
        {
            Debug.Log("测试LoadNextLevel功能");
            LoadNextLevel();
        }
        
        // 测试用：按F9键手动触发GameOver
        if (Input.GetKeyDown(KeyCode.F9))
        {
            Debug.Log("手动触发GameOver测试");
            if (isMultiplayer)
            {
                                    if (PhotonNetwork.IsMasterClient)
                    {
                        photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.GameOver);
                    }
            }
            else
            {
                SetGameStateLocal(GameState.GameOver);
            }
        }

    }
    #endregion
    
    private void OnDestroy()
    {
        // 取消订阅事件
        PlayerStats.OnPlayerDied -= OnPlayerDied;
        
        // 注销网络事件
        if (PhotonNetworkManager.Instance != null)
        {
            PhotonNetworkManager.Instance.OnGameStateChanged -= OnNetworkGameStateChanged;
            PhotonNetworkManager.Instance.OnPlayerSpawned -= OnPlayerSpawned;
            PhotonNetworkManager.Instance.OnPlayerLeftRoomEvent -= OnPlayerLeftRoom;
        }
    }

    /// <summary>
    /// 本地设置游戏状态（单机模式）
    /// </summary>
    private void SetGameStateLocal(GameState newState)
    {
        Debug.Log($"GameManager: 本地设置游戏状态为 {newState}");
        currentGameState = newState;
        
        // 处理时间缩放和特殊逻辑
        switch (newState)
        {
            case GameState.GameOver:
                Debug.Log("GameManager: 本地GameOver状态");
                // 联机模式下不暂停时间
                if (!isMultiplayer)
                {
                    Time.timeScale = 0f;
                }
                OnGameOver?.Invoke();
                break;
            case GameState.Victory:
                // 联机模式下不暂停时间
                if (!isMultiplayer)
                {
                    Time.timeScale = 0f;
                }
                OnVictory?.Invoke();
                break;
            case GameState.Paused:
                // 联机模式下不暂停时间
                if (!isMultiplayer)
                {
                    Time.timeScale = 0f;
                }
                break;
            case GameState.Upgrading:
                // 联机模式下不暂停时间
                if (!isMultiplayer)
                {
                    Time.timeScale = 0f;
                }
                OnWeaponUpgradeTime?.Invoke();
                break;
            case GameState.WaitingForHost:
                // 联机模式下不暂停时间
                if (!isMultiplayer)
                {
                    Time.timeScale = 0f;
                }
                break;
            default:
                Time.timeScale = 1f;
                break;
        }
        
        Debug.Log($"GameManager: 本地触发OnGameStateChanged事件，订阅者数量: {OnGameStateChanged?.GetInvocationList()?.Length ?? 0}");
        OnGameStateChanged?.Invoke(newState);
    }

    /// <summary>
    /// 本地设置等级（单机模式）
    /// </summary>
    private void SetLevelLocal(int level)
    {
        currentLevel = level;
        OnLevelChanged?.Invoke(level);
    }

    /// <summary>
    /// 通过GameManager发送箱子销毁的全局RPC
    /// </summary>
    public void DestroyBoxAtPosition(Vector3 position)
    {
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView != null && photonView.ViewID != 0)
        {
            Debug.Log($"[GameManager] 🚀 发送全局箱子销毁RPC - 位置: {position}");
            try
            {
                photonView.RPC("DestroyBoxAtPositionRPC", RpcTarget.Others, 
                    position.x, position.y, position.z);
                Debug.Log("[GameManager] ✅ 全局RPC发送成功");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[GameManager] ❌ 全局RPC发送失败: {e.Message}");
            }
        }
        else
        {
            Debug.LogWarning("[GameManager] ⚠️ 无法发送全局RPC，PhotonView无效");
        }
    }

    /// <summary>
    /// 客户端接收箱子销毁位置的全局RPC
    /// </summary>
    [PunRPC]
    private void DestroyBoxAtPositionRPC(float x, float y, float z)
    {
        Vector3 targetPosition = new Vector3(x, y, z);
        Debug.Log($"[GameManager] ✅ 客户端收到箱子销毁全局RPC - 位置: {targetPosition}");
        
        // 查找该位置附近的箱子并销毁
        DestructibleCrate[] allCrates = FindObjectsOfType<DestructibleCrate>();
        foreach (var crate in allCrates)
        {
            if (Vector3.Distance(crate.transform.position, targetPosition) < 0.1f && !crate.isDestroyed)
            {
                Debug.Log($"[GameManager] 🎯 找到匹配位置的箱子: {crate.name}");
                crate.ClientReceiveDestroyCommand();
                break;
            }
        }
    }

} 