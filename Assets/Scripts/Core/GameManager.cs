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
    
    [Header("分数系统")]
    public int currentScore = 0;
    public int scorePerEnemy = 100;
    public int scorePerLevel = 1000;
    
    [Header("游戏状态")]
    public GameState currentGameState = GameState.MainMenu;
    
    [Header("玩家管理")]
    public List<PlayerController> activePlayers = new List<PlayerController>();
    
    [Header("地牢生成")]
    public DungeonGenerator dungeonGenerator;
    
    [Header("武器系统")]
    public WeaponSystemManager weaponSystemManager;
    public BulletPrefabManager bulletPrefabManager;
    
    // 事件
    public static event Action<GameState> OnGameStateChanged;
    public static event Action<int> OnScoreChanged;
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
        Upgrading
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

        // Debug.Log($"游戏状态从 {oldState} 变更为 {newState}");
        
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
                Time.timeScale = 0f;
                break;
            case GameState.GameOver:
                Time.timeScale = 0f;
                OnGameOver?.Invoke();
                break;
            case GameState.Victory:
                Time.timeScale = 0f;
                OnVictory?.Invoke();
                break;
            case GameState.Upgrading:
                Time.timeScale = 0f;
                OnWeaponUpgradeTime?.Invoke(); // 改为武器升级事件
                break;
        }

        OnGameStateChanged?.Invoke(newState);
    }

    /// <summary>
    /// 开始新游戏
    /// </summary>
    /// <param name="multiplayer">是否是多人游戏</param>
    public void StartNewGame(bool multiplayer = false)
    {
        isMultiplayer = multiplayer;
        
        // 【修复】重置单人模式PlayerID计数器
        if (!multiplayer)
        {
            PlayerController.ResetSinglePlayerIDCounter();

        }
        
        Debug.Log($"开始新游戏 - 是否多人模式: {multiplayer}, PhotonView存在: {photonView != null}");
        
        // 设置游戏状态为加载中
        if (isMultiplayer && photonView != null && photonView.IsMine)
        {
            photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Loading);
            photonView.RPC("SetLevel", RpcTarget.All, 1);
            photonView.RPC("SetScore", RpcTarget.All, 0);
        }
        else if (!isMultiplayer)
        {
            // 单机模式直接设置
            SetGameStateLocal(GameState.Loading);
            SetLevelLocal(1);
            SetScoreLocal(0);
        }
        
        // 🔥 修复地牢生成同步问题
        if (isMultiplayer)
        {
            // 多人模式：只有主客户端生成地牢并同步
            if (PhotonNetwork.IsMasterClient && dungeonGenerator != null)
            {
                // Debug.Log("[主客户端] 开始生成地牢并同步给所有客户端");
                
                // 生成唯一的随机种子
                int dungeonSeed = UnityEngine.Random.Range(1000, 999999);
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
        if (isMultiplayer && photonView != null && photonView.IsMine)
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
        if (isMultiplayer && photonView != null && photonView.IsMine)
        {
            photonView.RPC("AddScore", RpcTarget.All, scorePerLevel);
            photonView.RPC("SetLevel", RpcTarget.All, currentLevel + 1);
            
            if (currentLevel < maxLevel)
            {
                photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Upgrading);
            }
            else
            {
                photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Victory);
            }
        }
        
        // 生成下一关地牢
        if (dungeonGenerator != null)
        {
            dungeonGenerator.GenerateDungeon(currentLevel);
        }
    }

    public void PauseGame()
    {
        if (photonView.IsMine && currentGameState == GameState.Playing)
        {
            photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Paused);
        }
    }

    public void ResumeGame()
    {
        if (photonView.IsMine && currentGameState == GameState.Paused)
        {
            photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Playing);
        }
    }

    public void CompleteUpgrade()
    {
        if (photonView.IsMine)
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
        Debug.Log($"[客户端] 接收到地牢种子: {seed}, 关卡: {level}");
        
        // 使用相同的种子生成地牢
        UnityEngine.Random.InitState(seed);
        
        if (dungeonGenerator != null)
        {
            dungeonGenerator.GenerateDungeon(level);
            Debug.Log($"[客户端] 使用种子 {seed} 生成地牢完成");
        }
        else
        {
            Debug.LogError("[客户端] DungeonGenerator 未找到！");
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

    #region 分数系统
    [PunRPC]
    public void SetScore(int newScore)
    {
        currentScore = newScore;
        OnScoreChanged?.Invoke(currentScore);
    }

    [PunRPC]
    public void AddScore(int points)
    {
        currentScore += points;
        OnScoreChanged?.Invoke(currentScore);
    }

    [PunRPC]
    public void SetLevel(int newLevel)
    {
        currentLevel = newLevel;
        OnLevelChanged?.Invoke(currentLevel);
    }

    public void EnemyKilled()
    {
        if (photonView.IsMine)
        {
            photonView.RPC("AddScore", RpcTarget.All, scorePerEnemy);
        }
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

        if (alivePlayers == 0)
        {
            if (photonView.IsMine)
            {
                photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.GameOver);
            }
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
            LoadNextLevel();
        }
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
        }
    }

    /// <summary>
    /// 本地设置游戏状态（单机模式）
    /// </summary>
    private void SetGameStateLocal(GameState newState)
    {
        currentGameState = newState;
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
    /// 本地设置分数（单机模式）
    /// </summary>
    private void SetScoreLocal(int score)
    {
        currentScore = score;
        OnScoreChanged?.Invoke(score);
    }
} 