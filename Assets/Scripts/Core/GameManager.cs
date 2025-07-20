using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    
    [Header("游戏设置")]
    public int currentLevel = 1;
    public int maxPlayers = 2;
    public bool isMultiplayer = false;
    
    [Header("游戏状态")]
    public GameState currentGameState = GameState.MainMenu;
    
    [Header("玩家管理")]
    public List<PlayerController> activePlayers = new List<PlayerController>();
    
    [Header("地牢生成")]
    public DungeonGenerator dungeonGenerator;
    
    public enum GameState
    {
        MainMenu,
        Loading,
        Playing,
        Paused,
        GameOver,
        Victory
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
        
        // 注册网络事件
        if (PhotonNetworkManager.Instance != null)
        {
            PhotonNetworkManager.Instance.OnGameStateChanged += OnGameStateChanged;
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
    
    public void StartNewGame(bool multiplayer = false)
    {
        isMultiplayer = multiplayer;
        currentLevel = 1;
        SetGameState(GameState.Loading);
        
        // 生成新地牢
        if (dungeonGenerator != null)
        {
            dungeonGenerator.GenerateDungeon(currentLevel);
        }
        
        SetGameState(GameState.Playing);
    }
    
    public void LoadNextLevel()
    {
        currentLevel++;
        SetGameState(GameState.Loading);
        
        // 生成下一关地牢
        if (dungeonGenerator != null)
        {
            dungeonGenerator.GenerateDungeon(currentLevel);
        }
        
        SetGameState(GameState.Playing);
    }
    
    public void SetGameState(GameState newState)
    {
        currentGameState = newState;
        
        switch (newState)
        {
            case GameState.MainMenu:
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
                break;
            case GameState.Victory:
                Time.timeScale = 0f;
                break;
        }
    }
    
    public void RegisterPlayer(PlayerController player)
    {
        if (!activePlayers.Contains(player))
        {
            activePlayers.Add(player);
        }
    }
    
    public void UnregisterPlayer(PlayerController player)
    {
        if (activePlayers.Contains(player))
        {
            activePlayers.Remove(player);
        }
    }
    
    public void CheckGameOver()
    {
        if (activePlayers.Count == 0)
        {
            SetGameState(GameState.GameOver);
        }
    }
    
    public void CheckVictory()
    {
        // 检查是否所有玩家都到达终点
        bool allPlayersAtEnd = true;
        foreach (var player in activePlayers)
        {
            if (!player.HasReachedEnd)
            {
                allPlayersAtEnd = false;
                break;
            }
        }
        
        if (allPlayersAtEnd)
        {
            SetGameState(GameState.Victory);
        }
    }
    
    #region 网络事件处理
    
    private void OnGameStateChanged(int gameState)
    {
        GameState newState = (GameState)gameState;
        SetGameState(newState);
    }
    
    private void OnPlayerSpawned(Vector3 position)
    {
        // 网络玩家生成
        Debug.Log($"Network player spawned at {position}");
        
        // 这里可以添加玩家生成逻辑
        // 例如：生成玩家预制体、设置位置等
    }
    
    #endregion
    
    private void OnDestroy()
    {
        // 注销网络事件
        if (PhotonNetworkManager.Instance != null)
        {
            PhotonNetworkManager.Instance.OnGameStateChanged -= OnGameStateChanged;
            PhotonNetworkManager.Instance.OnPlayerSpawned -= OnPlayerSpawned;
        }
    }
} 