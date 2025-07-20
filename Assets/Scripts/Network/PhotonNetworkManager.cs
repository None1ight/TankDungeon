using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;

public class PhotonNetworkManager : MonoBehaviourPunCallbacks, IOnEventCallback
{
    public static PhotonNetworkManager Instance { get; private set; }
    
    [Header("Photon设置")]
    public string gameVersion = "1.0";
    public int maxPlayersPerRoom = 4;
    
    [Header("网络状态")]
    public bool isConnected = false;
    public bool isHost = false;
    public string playerName = "Player";
    
    [Header("房间设置")]
    public string roomName = "TankBattle";
    public RoomOptions roomOptions;
    
    // 网络事件
    public System.Action OnConnectedToServer;
    public System.Action OnRoomJoined;
    public System.Action OnPlayerJoined;
    public System.Action OnPlayerLeft;
    public System.Action<Vector3> OnPlayerSpawned;
    public System.Action<Vector2, float> OnPlayerMoveReceived;
    public System.Action<Vector2> OnPlayerShootReceived;
    public System.Action<int> OnGameStateChanged;
    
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
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializePhoton();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void InitializePhoton()
    {
        // 设置Photon配置
        PhotonNetwork.AutomaticallySyncScene = true;
        PhotonNetwork.GameVersion = gameVersion;
        
        // 设置房间选项
        roomOptions = new RoomOptions
        {
            MaxPlayers = maxPlayersPerRoom,
            IsVisible = true,
            IsOpen = true
        };
        
        Debug.Log("Photon Network Manager initialized");
    }
    
    #region 连接管理
    
    public void ConnectToServer()
    {
        if (!PhotonNetwork.IsConnected)
        {
            PhotonNetwork.ConnectUsingSettings();
            Debug.Log("Connecting to Photon server...");
        }
    }
    
    public void DisconnectFromServer()
    {
        if (PhotonNetwork.IsConnected)
        {
            PhotonNetwork.Disconnect();
        }
    }
    
    public void CreateRoom(string roomName = null)
    {
        if (PhotonNetwork.IsConnected)
        {
            string roomToCreate = roomName ?? this.roomName;
            PhotonNetwork.CreateRoom(roomToCreate, roomOptions);
            Debug.Log($"Creating room: {roomToCreate}");
        }
    }
    
    public void JoinRoom(string roomName = null)
    {
        if (PhotonNetwork.IsConnected)
        {
            string roomToJoin = roomName ?? this.roomName;
            PhotonNetwork.JoinRoom(roomToJoin);
            Debug.Log($"Joining room: {roomToJoin}");
        }
    }
    
    public void JoinRandomRoom()
    {
        if (PhotonNetwork.IsConnected)
        {
            PhotonNetwork.JoinRandomRoom();
            Debug.Log("Joining random room...");
        }
    }
    
    public void LeaveRoom()
    {
        if (PhotonNetwork.InRoom)
        {
            PhotonNetwork.LeaveRoom();
        }
    }
    
    #endregion
    
    #region Photon回调
    
    public override void OnConnectedToMaster()
    {
        isConnected = true;
        Debug.Log("Connected to Photon Master Server");
        OnConnectedToServer?.Invoke();
    }
    
    public override void OnDisconnected(DisconnectCause cause)
    {
        isConnected = false;
        Debug.Log($"Disconnected from Photon: {cause}");
    }
    
    public override void OnJoinedRoom()
    {
        isHost = PhotonNetwork.IsMasterClient;
        Debug.Log($"Joined room: {PhotonNetwork.CurrentRoom.Name}");
        
        OnRoomJoined?.Invoke();
        
        // 如果是主机，生成地牢
        if (isHost)
        {
            GenerateDungeonOnServer();
        }
    }
    
    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log($"Player joined: {newPlayer.NickName}");
        OnPlayerJoined?.Invoke();
    }
    
    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log($"Player left: {otherPlayer.NickName}");
        OnPlayerLeft?.Invoke();
    }
    
    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        isHost = PhotonNetwork.IsMasterClient;
        Debug.Log($"Master client switched to: {newMasterClient.NickName}");
        
        // 如果新主机，重新生成地牢
        if (isHost)
        {
            GenerateDungeonOnServer();
        }
    }
    
    #endregion
    
    #region 自定义事件处理
    
    public void OnEvent(EventData photonEvent)
    {
        EventCodes eventCode = (EventCodes)photonEvent.Code;
        
        switch (eventCode)
        {
            case EventCodes.PlayerMove:
                HandlePlayerMove(photonEvent);
                break;
            case EventCodes.PlayerShoot:
                HandlePlayerShoot(photonEvent);
                break;
            case EventCodes.GameStateChange:
                HandleGameStateChange(photonEvent);
                break;
            case EventCodes.DungeonGenerated:
                HandleDungeonGenerated(photonEvent);
                break;
            case EventCodes.PlayerSpawn:
                HandlePlayerSpawn(photonEvent);
                break;
            case EventCodes.DoorStateChange:
                HandleDoorStateChange(photonEvent);
                break;
            case EventCodes.HiddenRoomDiscovered:
                HandleHiddenRoomDiscovered(photonEvent);
                break;
        }
    }
    
    private void HandlePlayerMove(EventData photonEvent)
    {
        object[] data = (object[])photonEvent.CustomData;
        int playerID = (int)data[0];
        Vector2 position = (Vector2)data[1];
        float rotation = (float)data[2];
        
        OnPlayerMoveReceived?.Invoke(position, rotation);
    }
    
    private void HandlePlayerShoot(EventData photonEvent)
    {
        object[] data = (object[])photonEvent.CustomData;
        int playerID = (int)data[0];
        Vector2 direction = (Vector2)data[1];
        
        OnPlayerShootReceived?.Invoke(direction);
    }
    
    private void HandleGameStateChange(EventData photonEvent)
    {
        object[] data = (object[])photonEvent.CustomData;
        int gameState = (int)data[0];
        
        OnGameStateChanged?.Invoke(gameState);
    }
    
    private void HandleDungeonGenerated(EventData photonEvent)
    {
        object[] data = (object[])photonEvent.CustomData;
        int level = (int)data[0];
        
        // 客户端生成地牢
        DungeonGenerator dungeonGenerator = FindObjectOfType<DungeonGenerator>();
        if (dungeonGenerator != null)
        {
            dungeonGenerator.GenerateDungeon(level);
        }
    }
    
    private void HandlePlayerSpawn(EventData photonEvent)
    {
        object[] data = (object[])photonEvent.CustomData;
        int playerID = (int)data[0];
        Vector3 position = (Vector3)data[1];
        
        OnPlayerSpawned?.Invoke(position);
    }
    
    private void HandleDoorStateChange(EventData photonEvent)
    {
        object[] data = (object[])photonEvent.CustomData;
        Vector2Int doorPos = (Vector2Int)data[0];
        int doorState = (int)data[1];
        
        // 更新门状态
        DungeonGenerator dungeonGenerator = FindObjectOfType<DungeonGenerator>();
        if (dungeonGenerator != null)
        {
            // 这里需要实现门状态更新逻辑
        }
    }
    
    private void HandleHiddenRoomDiscovered(EventData photonEvent)
    {
        object[] data = (object[])photonEvent.CustomData;
        Vector2Int roomPos = (Vector2Int)data[0];
        
        // 发现隐藏房间
        DungeonGenerator dungeonGenerator = FindObjectOfType<DungeonGenerator>();
        if (dungeonGenerator != null)
        {
            // 这里需要实现隐藏房间发现逻辑
        }
    }
    
    #endregion
    
    #region 发送网络事件
    
    public void SendPlayerMove(Vector2 position, float rotation)
    {
        if (PhotonNetwork.InRoom)
        {
            object[] data = { PhotonNetwork.LocalPlayer.ActorNumber, position, rotation };
            PhotonNetwork.RaiseEvent((byte)EventCodes.PlayerMove, data, RaiseEventOptions.Default, SendOptions.SendReliable);
        }
    }
    
    public void SendPlayerShoot(Vector2 direction)
    {
        if (PhotonNetwork.InRoom)
        {
            object[] data = { PhotonNetwork.LocalPlayer.ActorNumber, direction };
            PhotonNetwork.RaiseEvent((byte)EventCodes.PlayerShoot, data, RaiseEventOptions.Default, SendOptions.SendReliable);
        }
    }
    
    public void SendGameStateChange(GameManager.GameState state)
    {
        if (PhotonNetwork.InRoom && isHost)
        {
            object[] data = { (int)state };
            PhotonNetwork.RaiseEvent((byte)EventCodes.GameStateChange, data, RaiseEventOptions.Default, SendOptions.SendReliable);
        }
    }
    
    public void SendDungeonGenerated(int level)
    {
        if (PhotonNetwork.InRoom && isHost)
        {
            object[] data = { level };
            PhotonNetwork.RaiseEvent((byte)EventCodes.DungeonGenerated, data, RaiseEventOptions.Default, SendOptions.SendReliable);
        }
    }
    
    public void SendPlayerSpawn(int playerID, Vector3 position)
    {
        if (PhotonNetwork.InRoom && isHost)
        {
            object[] data = { playerID, position };
            PhotonNetwork.RaiseEvent((byte)EventCodes.PlayerSpawn, data, RaiseEventOptions.Default, SendOptions.SendReliable);
        }
    }
    
    public void SendDoorStateChange(Vector2Int doorPos, DungeonGenerator.DoorState state)
    {
        if (PhotonNetwork.InRoom && isHost)
        {
            object[] data = { doorPos, (int)state };
            PhotonNetwork.RaiseEvent((byte)EventCodes.DoorStateChange, data, RaiseEventOptions.Default, SendOptions.SendReliable);
        }
    }
    
    public void SendHiddenRoomDiscovered(Vector2Int roomPos)
    {
        if (PhotonNetwork.InRoom && isHost)
        {
            object[] data = { roomPos };
            PhotonNetwork.RaiseEvent((byte)EventCodes.HiddenRoomDiscovered, data, RaiseEventOptions.Default, SendOptions.SendReliable);
        }
    }
    
    #endregion
    
    #region 服务器逻辑
    
    private void GenerateDungeonOnServer()
    {
        if (isHost)
        {
            DungeonGenerator dungeonGenerator = FindObjectOfType<DungeonGenerator>();
            if (dungeonGenerator != null)
            {
                int currentLevel = GameManager.Instance?.currentLevel ?? 1;
                
                // 服务器生成地牢
                dungeonGenerator.GenerateDungeon(currentLevel);
                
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
    
    public bool IsMasterClient()
    {
        return PhotonNetwork.IsMasterClient;
    }
    
    public int GetPlayerCount()
    {
        return PhotonNetwork.CurrentRoom?.PlayerCount ?? 0;
    }
    
    public Player[] GetPlayers()
    {
        return PhotonNetwork.PlayerList;
    }
    
    public Player GetLocalPlayer()
    {
        return PhotonNetwork.LocalPlayer;
    }
    
    public int GetLocalPlayerID()
    {
        return PhotonNetwork.LocalPlayer.ActorNumber;
    }
    
    #endregion
    
    private void OnDestroy()
    {
        DisconnectFromServer();
    }
} 