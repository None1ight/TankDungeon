using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// ✅ 网络优化：此类已废弃，请使用PhotonNetworkManager
// 为避免网络管理器冲突，此类现在默认禁用
[System.Obsolete("使用PhotonNetworkManager替代此类以避免网络冲突")]
public class NetworkManager : MonoBehaviour
{
    public static NetworkManager Instance { get; private set; }
    
    [Header("⚠️ 已废弃 - 使用PhotonNetworkManager")]
    [Header("网络设置")]
    public string serverAddress = "localhost";
    public int serverPort = 7777;
    public int maxConnections = 4;
    
    [Header("玩家预制体")]
    public GameObject playerPrefab;
    public GameObject[] tankPrefabs;
    
    [Header("网络状态")]
    public bool isConnected = false;
    public bool isHost = false;
    public string playerName = "Player";
    
    // ✅ 新增：控制是否启用此管理器
    [Header("废弃控制")]
    public bool forceEnable = false; // 强制启用（仅用于调试）
    
    // 网络事件
    public System.Action OnConnected;
    public System.Action OnDisconnected;
    public System.Action<GameObject> OnPlayerSpawned;
    public System.Action<GameObject> OnPlayerDespawned;
    
    private Dictionary<int, GameObject> connectedPlayers = new Dictionary<int, GameObject>();
    private int localPlayerID = -1;
    
    private void Awake()
    {
        // ✅ 网络优化：防止冲突，默认禁用
        if (!forceEnable)
        {
            Debug.LogWarning("NetworkManager已被禁用以避免与PhotonNetworkManager冲突。如需启用，请设置forceEnable=true");
            enabled = false;
            return;
        }
        
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeNetwork();
            Debug.LogWarning("⚠️ NetworkManager已启用，但建议使用PhotonNetworkManager");
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void InitializeNetwork()
    {
        // 初始化网络系统
        Debug.Log("Network Manager initialized");
    }
    
    public void StartHost()
    {
        if (isConnected) return;
        
        isHost = true;
        isConnected = true;
        localPlayerID = 0;
        
        // 模拟服务器启动
        Debug.Log("Started as Host");
        
        // 生成本地玩家
        SpawnLocalPlayer();
        
        OnConnected?.Invoke();
    }
    
    public void ConnectToServer(string address)
    {
        if (isConnected) return;
        
        serverAddress = address;
        isConnected = true;
        localPlayerID = 1; // 假设是第二个玩家
        
        // 模拟连接到服务器
        Debug.Log($"Connecting to server: {serverAddress}");
        
        // 生成本地玩家
        SpawnLocalPlayer();
        
        OnConnected?.Invoke();
    }
    
    public void Disconnect()
    {
        isConnected = false;
        isHost = false;
        localPlayerID = -1;
        
        // 清理玩家
        foreach (var player in connectedPlayers.Values)
        {
            if (player != null)
            {
                Destroy(player);
            }
        }
        connectedPlayers.Clear();
        
        OnDisconnected?.Invoke();
        Debug.Log("Disconnected from server");
    }
    
    private void SpawnLocalPlayer()
    {
        Vector3 spawnPosition = GetRandomSpawnPosition();
        GameObject player = Instantiate(playerPrefab, spawnPosition, Quaternion.identity);
        
        // 设置玩家信息
        PlayerController playerController = player.GetComponent<PlayerController>();
        if (playerController != null)
        {
            playerController.playerID = localPlayerID;
        }
        
        connectedPlayers[localPlayerID] = player;
        OnPlayerSpawned?.Invoke(player);
        
        Debug.Log($"Local player spawned with ID: {localPlayerID}");
    }
    
    // 模拟网络消息发送
    public void SendPlayerMove(Vector2 position, float rotation)
    {
        if (!isConnected) return;
        
        // 模拟网络同步
        if (isHost)
        {
            // 作为主机，直接更新所有客户端
            UpdatePlayerPosition(localPlayerID, position, rotation);
        }
        else
        {
            // 作为客户端，发送到服务器
            Debug.Log($"Sending move to server: {position}, {rotation}");
        }
    }
    
    public void SendPlayerShoot(Vector2 direction)
    {
        if (!isConnected) return;
        
        // 模拟网络同步
        if (isHost)
        {
            // 作为主机，直接处理射击
            HandlePlayerShoot(localPlayerID, direction);
        }
        else
        {
            // 作为客户端，发送到服务器
            Debug.Log($"Sending shoot to server: {direction}");
        }
    }
    
    public void SendGameState(GameManager.GameState state)
    {
        if (!isConnected) return;
        
        // 模拟网络同步
        Debug.Log($"Sending game state to server: {state}");
    }
    
    // 模拟网络消息处理
    private void UpdatePlayerPosition(int playerID, Vector2 position, float rotation)
    {
        if (connectedPlayers.ContainsKey(playerID))
        {
            GameObject player = connectedPlayers[playerID];
            if (player != null)
            {
                // 更新玩家位置
                player.transform.position = new Vector3(position.x, position.y, 0);
                player.transform.rotation = Quaternion.Euler(0, 0, rotation);
            }
        }
    }
    
    private void HandlePlayerShoot(int playerID, Vector2 direction)
    {
        if (connectedPlayers.ContainsKey(playerID))
        {
            GameObject player = connectedPlayers[playerID];
            if (player != null)
            {
                PlayerController playerController = player.GetComponent<PlayerController>();
                if (playerController != null)
                {
                    // Note: Fire() is now an RPC method, but this is legacy code
                    // In the real game, use photonView.RPC("Fire", RpcTarget.All)
                    Debug.Log($"Player {playerID} fired a shot");
                }
            }
        }
    }
    
    // 工具方法
    private Vector3 GetRandomSpawnPosition()
    {
        // 获取随机生成位置
        if (GameManager.Instance != null && GameManager.Instance.dungeonGenerator != null)
        {
            // 从地牢生成器获取起始房间位置
            return Vector3.zero; // 临时返回
        }
        
        return new Vector3(Random.Range(-5f, 5f), Random.Range(-5f, 5f), 0);
    }
    
    // 模拟添加远程玩家（用于测试）
    public void AddRemotePlayer(int playerID)
    {
        if (connectedPlayers.ContainsKey(playerID)) return;
        
        Vector3 spawnPosition = GetRandomSpawnPosition();
        GameObject player = Instantiate(playerPrefab, spawnPosition, Quaternion.identity);
        
        PlayerController playerController = player.GetComponent<PlayerController>();
        if (playerController != null)
        {
            playerController.playerID = playerID;
        }
        
        connectedPlayers[playerID] = player;
        OnPlayerSpawned?.Invoke(player);
        
        Debug.Log($"Remote player added with ID: {playerID}");
    }
    
    // 获取连接的玩家数量
    public int GetConnectedPlayerCount()
    {
        return connectedPlayers.Count;
    }
    
    // 检查是否是本地玩家
    public bool IsLocalPlayer(int playerID)
    {
        return playerID == localPlayerID;
    }
    
    private void OnDestroy()
    {
        Disconnect();
    }
}

// 简化的网络消息结构
[System.Serializable]
public class NetworkMessage
{
    public int messageType;
    public string data;
}

public static class MessageTypes
{
    public const int PlayerSpawn = 1000;
    public const int PlayerMove = 1001;
    public const int PlayerShoot = 1002;
    public const int GameState = 1003;
} 