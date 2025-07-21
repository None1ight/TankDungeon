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
    
    // 事件
    public static event Action<GameState> OnGameStateChanged;
    public static event Action<int> OnScoreChanged;
    public static event Action<int> OnLevelChanged;
    public static event Action OnGameOver;
    public static event Action OnVictory;
    public static event Action OnUpgradeTime;
    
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

        Debug.Log($"游戏状态从 {oldState} 变更为 {newState}");
        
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
                OnUpgradeTime?.Invoke();
                break;
        }

        OnGameStateChanged?.Invoke(newState);
    }

    public void StartNewGame(bool multiplayer = false)
    {
        isMultiplayer = multiplayer;
        
        if (photonView.IsMine)
        {
            photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Loading);
            photonView.RPC("SetLevel", RpcTarget.All, 1);
            photonView.RPC("SetScore", RpcTarget.All, 0);
        }
        
        // 生成新地牢
        if (dungeonGenerator != null)
        {
            dungeonGenerator.GenerateDungeon(currentLevel);
        }
        
        if (photonView.IsMine)
        {
            photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Playing);
        }
    }

    public void LoadNextLevel()
    {
        if (photonView.IsMine)
        {
            if (currentLevel < maxLevel)
            {
                photonView.RPC("AddScore", RpcTarget.All, scorePerLevel);
                photonView.RPC("SetLevel", RpcTarget.All, currentLevel + 1);
                
                // 触发升级选择
                photonView.RPC("SetGameState", RpcTarget.All, (int)GameState.Upgrading);
            }
            else
            {
                // 游戏胜利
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
            foreach (var player in activePlayers)
            {
                if (player != null && player.photonView != null && player.photonView.IsMine)
                {
                    return player;
                }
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
} 