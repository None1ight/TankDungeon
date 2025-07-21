using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;

public class SimpleNetworkManager : MonoBehaviour
{
    public static SimpleNetworkManager Instance { get; private set; }
    
    [Header("网络设置")]
    public string gameVersion = "1.0";
    public int maxPlayersPerRoom = 4;
    
    [Header("网络状态")]
    public bool isConnected = false;
    public bool isHost = false;
    public string playerName = "Player";
    
    [Header("房间设置")]
    public string roomName = "TankBattle";
    
    // 网络事件
    public Action OnConnectedToServer;
    public Action OnJoinedRoom;
    public Action OnPlayerJoined;
    public Action OnPlayerLeft;
    public Action<Vector3> OnPlayerSpawned;
    public Action<Vector2, float> OnPlayerMoveReceived;
    public Action<Vector2> OnPlayerShootReceived;
    public Action<int> OnGameStateChanged;
    
    // 自定义事件代码
    public enum EventCodes
    {
        PlayerMove = 1,
        PlayerShoot = 2,
        GameStateChange = 3,
        DungeonGenerated = 4,
        PlayerSpawn = 5,
        DoorStateChange = 6,
        HiddenRoomDiscovered = 7
    }
    
    // 模拟网络数据
    private Dictionary<int, NetworkPlayerData> networkPlayers = new Dictionary<int, NetworkPlayerData>();
    private int localPlayerID = 1;
    private int nextPlayerID = 2;
    
    [System.Serializable]
    public class NetworkPlayerData
    {
        public int playerID;
        public Vector3 position;
        public Quaternion rotation;
        public float turretRotation;
        public bool isAlive;
        public string playerName;
        
        public NetworkPlayerData(int id, string name)
        {
            playerID = id;
            playerName = name;
            position = Vector3.zero;
            rotation = Quaternion.identity;
            turretRotation = 0f;
            isAlive = true;
        }
    }
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeNetwork();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void InitializeNetwork()
    {
        Debug.Log("Simple Network Manager initialized");
        
        // 模拟本地玩家
        NetworkPlayerData localPlayer = new NetworkPlayerData(localPlayerID, playerName);
        networkPlayers[localPlayerID] = localPlayer;
    }
    
    #region 连接管理
    
    public void ConnectToServer()
    {
        if (!isConnected)
        {
            StartCoroutine(SimulateConnection());
        }
    }
    
    private IEnumerator SimulateConnection()
    {
        Debug.Log("Connecting to server...");
        yield return new WaitForSeconds(1f);
        
        isConnected = true;
        Debug.Log("Connected to server");
        OnConnectedToServer?.Invoke();
    }
    
    public void DisconnectFromServer()
    {
        if (isConnected)
        {
            isConnected = false;
            networkPlayers.Clear();
            Debug.Log("Disconnected from server");
        }
    }
    
    public void CreateRoom(string roomName = null)
    {
        if (isConnected)
        {
            string roomToCreate = roomName ?? this.roomName;
            StartCoroutine(SimulateCreateRoom(roomToCreate));
        }
    }
    
    private IEnumerator SimulateCreateRoom(string roomName)
    {
        Debug.Log($"Creating room: {roomName}");
        yield return new WaitForSeconds(0.5f);
        
        isHost = true;
        Debug.Log($"Room created: {roomName}");
        OnJoinedRoom?.Invoke();
        
        // 如果是主机，生成地牢
        if (isHost)
        {
            GenerateDungeonOnServer();
        }
    }
    
    public void JoinRoom(string roomName = null)
    {
        if (isConnected)
        {
            string roomToJoin = roomName ?? this.roomName;
            StartCoroutine(SimulateJoinRoom(roomToJoin));
        }
    }
    
    private IEnumerator SimulateJoinRoom(string roomName)
    {
        Debug.Log($"Joining room: {roomName}");
        yield return new WaitForSeconds(0.5f);
        
        isHost = false;
        Debug.Log($"Joined room: {roomName}");
        OnJoinedRoom?.Invoke();
        
        // 模拟其他玩家加入
        SimulatePlayerJoin();
    }
    
    public void JoinRandomRoom()
    {
        if (isConnected)
        {
            StartCoroutine(SimulateJoinRandomRoom());
        }
    }
    
    private IEnumerator SimulateJoinRandomRoom()
    {
        Debug.Log("Joining random room...");
        yield return new WaitForSeconds(0.5f);
        
        isHost = false;
        Debug.Log("Joined random room");
        OnJoinedRoom?.Invoke();
        
        // 模拟其他玩家加入
        SimulatePlayerJoin();
    }
    
    public void LeaveRoom()
    {
        if (isConnected)
        {
            isHost = false;
            Debug.Log("Left room");
        }
    }
    
    #endregion
    
    #region 模拟网络功能
    
    private void SimulatePlayerJoin()
    {
        // 模拟其他玩家加入
        StartCoroutine(SimulateOtherPlayers());
    }
    
    private IEnumerator SimulateOtherPlayers()
    {
        yield return new WaitForSeconds(1f);
        
        // 添加模拟玩家
        for (int i = 0; i < 2; i++)
        {
            int playerID = nextPlayerID++;
            string playerName = $"Player_{playerID}";
            
            NetworkPlayerData playerData = new NetworkPlayerData(playerID, playerName);
            networkPlayers[playerID] = playerData;
            
            Debug.Log($"Player joined: {playerName}");
            OnPlayerJoined?.Invoke();
            
            yield return new WaitForSeconds(0.5f);
        }
    }
    
    #endregion
    
    #region 发送网络事件
    
    public void SendPlayerMove(Vector2 position, float rotation)
    {
        if (isConnected)
        {
            // 更新本地玩家数据
            if (networkPlayers.ContainsKey(localPlayerID))
            {
                networkPlayers[localPlayerID].position = new Vector3(position.x, position.y, 0);
                networkPlayers[localPlayerID].rotation = Quaternion.Euler(0, 0, rotation);
            }
            
            // 模拟网络延迟
            StartCoroutine(SimulateNetworkDelay(() => {
                OnPlayerMoveReceived?.Invoke(position, rotation);
            }));
        }
    }
    
    public void SendPlayerShoot(Vector2 direction)
    {
        if (isConnected)
        {
            // 模拟网络延迟
            StartCoroutine(SimulateNetworkDelay(() => {
                OnPlayerShootReceived?.Invoke(direction);
            }));
        }
    }
    
    public void SendGameStateChange(GameManager.GameState state)
    {
        if (isConnected && isHost)
        {
            // 模拟网络延迟
            StartCoroutine(SimulateNetworkDelay(() => {
                OnGameStateChanged?.Invoke((int)state);
            }));
        }
    }
    
    public void SendDungeonGenerated(int level)
    {
        if (isConnected && isHost)
        {
            // 模拟网络延迟
            StartCoroutine(SimulateNetworkDelay(() => {
                // 客户端生成地牢
                DungeonGenerator dungeonGen = FindObjectOfType<DungeonGenerator>();
                if (dungeonGen != null)
                {
                    dungeonGen.GenerateDungeon(level);
                }
            }));
        }
    }
    
    public void SendPlayerSpawn(int playerID, Vector3 position)
    {
        if (isConnected && isHost)
        {
            // 模拟网络延迟
            StartCoroutine(SimulateNetworkDelay(() => {
                OnPlayerSpawned?.Invoke(position);
            }));
        }
    }
    
    public void SendDoorStateChange(Vector2Int doorPos, int state)
    {
        if (isConnected && isHost)
        {
            // 模拟网络延迟
            StartCoroutine(SimulateNetworkDelay(() => {
                // 更新门状态
                DungeonGenerator dungeonGen = FindObjectOfType<DungeonGenerator>();
                if (dungeonGen != null)
                {
                    // 这里需要实现门状态更新逻辑
                }
            }));
        }
    }
    
    public void SendHiddenRoomDiscovered(Vector2Int roomPos)
    {
        if (isConnected && isHost)
        {
            // 模拟网络延迟
            StartCoroutine(SimulateNetworkDelay(() => {
                // 发现隐藏房间
                DungeonGenerator dungeonGen = FindObjectOfType<DungeonGenerator>();
                if (dungeonGen != null)
                {
                    // 这里需要实现隐藏房间发现逻辑
                }
            }));
        }
    }
    
    #endregion
    
    #region 服务器逻辑
    
    private void GenerateDungeonOnServer()
    {
        if (isHost)
        {
            DungeonGenerator dungeonGen = FindObjectOfType<DungeonGenerator>();
            if (dungeonGen != null)
            {
                int currentLevel = GameManager.Instance?.currentLevel ?? 1;
                
                // 服务器生成地牢
                dungeonGen.GenerateDungeon(currentLevel);
                
                // 通知所有客户端
                SendDungeonGenerated(currentLevel);
                
                Debug.Log("Dungeon generated on server");
            }
        }
    }
    
    public void SpawnPlayerOnServer(int playerID, Vector3 position)
    {
        if (isHost)
        {
            // 服务器生成玩家
            SendPlayerSpawn(playerID, position);
        }
    }
    
    #endregion
    
    #region 工具方法
    
    private IEnumerator SimulateNetworkDelay(Action callback)
    {
        // 模拟网络延迟 (50-150ms)
        float delay = UnityEngine.Random.Range(0.05f, 0.15f);
        yield return new WaitForSeconds(delay);
        callback?.Invoke();
    }
    
    public bool IsMasterClient()
    {
        return isHost;
    }
    
    public int GetPlayerCount()
    {
        return networkPlayers.Count;
    }
    
    public NetworkPlayerData[] GetPlayers()
    {
        NetworkPlayerData[] players = new NetworkPlayerData[networkPlayers.Count];
        networkPlayers.Values.CopyTo(players, 0);
        return players;
    }
    
    public NetworkPlayerData GetLocalPlayer()
    {
        return networkPlayers.ContainsKey(localPlayerID) ? networkPlayers[localPlayerID] : null;
    }
    
    public int GetLocalPlayerID()
    {
        return localPlayerID;
    }
    
    public NetworkPlayerData GetPlayer(int playerID)
    {
        return networkPlayers.ContainsKey(playerID) ? networkPlayers[playerID] : null;
    }
    
    #endregion
    
    private void OnDestroy()
    {
        DisconnectFromServer();
    }
} 