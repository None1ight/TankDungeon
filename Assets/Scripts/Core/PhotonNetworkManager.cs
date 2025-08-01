using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;
using System.Collections.Generic;
using System;


public class PhotonNetworkManager : MonoBehaviourPun, IConnectionCallbacks, IMatchmakingCallbacks, ILobbyCallbacks, IInRoomCallbacks
{
    public static PhotonNetworkManager Instance;

    [Header("网络设置")]
    [SerializeField] private string gameVersion = "1.0";
    [SerializeField] private int maxPlayersPerRoom = 4;
    [SerializeField] private string defaultRoomName = "TankBattle";

    [Header("玩家预制体")]
    public GameObject playerPrefab;

    [Header("网络状态")]
    public bool isConnecting = false;
    public bool autoConnect = true;

    // 事件
    public System.Action OnConnectedToMasterEvent;
    public System.Action OnDisconnectedFromMasterEvent;
    public System.Action OnJoinedRoomEvent;
    public System.Action OnLeftRoomEvent;
    public System.Action<Player> OnPlayerEnteredRoomEvent;
    public System.Action<Player> OnPlayerLeftRoomEvent;
    public System.Action<int> OnGameStateChanged;
    public System.Action<Vector3> OnPlayerSpawned;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            
            // 网络性能优化配置
            ConfigureNetworkSettings();
            
            // 确保PhotonNetwork设置正确
            PhotonNetwork.AutomaticallySyncScene = true;
            
            // 注册预制体
            RegisterPrefabs();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // ✅ 新增：网络性能优化配置
    private void ConfigureNetworkSettings()
    {
        // 设置发送频率（降低发送频率以减少网络拥塞）
        PhotonNetwork.SendRate = 15; // 从默认20降低到15
        PhotonNetwork.SerializationRate = 10; // 从默认20降低到10
        
        // 启用数据压缩
        PhotonNetwork.UseRpcMonoBehaviourCache = true;
        
        // 设置网络延迟模拟（仅用于测试，生产环境应注释掉）
        // PhotonNetwork.IsMessageQueueRunning = true;
        
        Debug.Log("网络优化配置已应用 - SendRate: 15, SerializationRate: 10");
    }

    private void Start()
    {
        if (autoConnect && !PhotonNetwork.IsConnected)
        {
            ConnectToPhoton();
        }
    }

    #region 连接管理
    public void ConnectToPhoton()
    {
        if (PhotonNetwork.IsConnected) return;

        isConnecting = true;
        PhotonNetwork.GameVersion = gameVersion;
        PhotonNetwork.ConnectUsingSettings();

        Debug.Log("正在连接到Photon服务器...");
    }

    public void DisconnectFromPhoton()
    {
        PhotonNetwork.Disconnect();
    }
    #endregion

    #region 房间管理
    public void CreateRoom(string roomName = null)
    {
        if (!PhotonNetwork.IsConnectedAndReady) return;

        if (string.IsNullOrEmpty(roomName))
            roomName = defaultRoomName + "_" + UnityEngine.Random.Range(1000, 9999);

        RoomOptions roomOptions = new RoomOptions
        {
            MaxPlayers = maxPlayersPerRoom,
            IsVisible = true,
            IsOpen = true
        };

        PhotonNetwork.CreateRoom(roomName, roomOptions);
        Debug.Log($"正在创建房间: {roomName}");
    }

    public void JoinRoom(string roomName)
    {
        if (!PhotonNetwork.IsConnectedAndReady) return;

        PhotonNetwork.JoinRoom(roomName);
        Debug.Log($"正在加入房间: {roomName}");
    }

    public void JoinRandomRoom()
    {
        if (!PhotonNetwork.IsConnectedAndReady) return;

        PhotonNetwork.JoinRandomRoom();
        Debug.Log("正在加入随机房间...");
    }

    public void LeaveRoom()
    {
        if (PhotonNetwork.InRoom)
        {
            PhotonNetwork.LeaveRoom();
        }
    }
    #endregion

    #region 玩家管理
    // 修改SpawnPlayer方法，让每个玩家都生成自己的坦克
    public void SpawnPlayer()
    {
        Debug.Log("PhotonNetworkManager: 开始生成玩家");
        
        if (!PhotonNetwork.InRoom)
        {
            Debug.LogError("不在房间中，无法生成玩家");
            return;
        }
        
        if (playerPrefab == null)
        {
            Debug.LogError("玩家预制体未设置");
            return;
        }

        // 检查是否已经生成过
        if (hasSpawnedInThisSession)
        {
            Debug.Log("本次会话已经生成过玩家，跳过重复生成");
            return;
        }

        // 每个客户端都生成自己的玩家，不限制只有主机生成
        Debug.Log($"玩家 {PhotonNetwork.LocalPlayer.ActorNumber} 开始生成自己的坦克");

        // 获取预制体名称和路径
        string prefabName = playerPrefab.name.Trim();
        string resourcePath = GetResourcePath(playerPrefab);
        
        Debug.Log($"生成预制体: '{prefabName}'");
        Debug.Log($"资源路径: '{resourcePath}'");

        Vector3 spawnPosition = GetRandomSpawnPosition();
        Debug.Log($"生成位置: {spawnPosition}");
        
        try
        {
            // 每个玩家生成自己的坦克
            GameObject player = PhotonNetwork.Instantiate(resourcePath, spawnPosition, Quaternion.identity);
            
            if (player != null)
            {
                hasSpawnedInThisSession = true; // 设置生成标记
                SetupPlayer(player);
            }
            else
            {
                Debug.LogError("玩家生成失败");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"生成玩家时发生错误: {e.Message}");
            TryAlternativeSpawnMethod(prefabName, spawnPosition);
        }
    }

    private Vector3 GetRandomSpawnPosition()
    {
        // 获取随机生成位置
        if (GameManager.Instance != null && GameManager.Instance.dungeonGenerator != null)
        {
            // 从地牢生成器获取起始房间位置
            return Vector3.zero; // 临时返回原点
        }

        return new Vector3(UnityEngine.Random.Range(-5f, 5f), UnityEngine.Random.Range(-5f, 5f), 0);
    }
    #endregion

    #region 网络同步
    [PunRPC]
    public void SyncGameState(int gameState)
    {
        OnGameStateChanged?.Invoke(gameState);
    }

    [PunRPC]
    public void SyncPlayerAbility(int playerActorNumber, string abilityName, int abilityType, float value)
    {
        // 找到对应的玩家并应用能力
        PlayerController[] players = FindObjectsOfType<PlayerController>();
        foreach (var player in players)
        {
            if (player.photonView.Owner.ActorNumber == playerActorNumber)
            {
                PlayerStats stats = player.GetComponent<PlayerStats>();
                if (stats != null)
                {
                    stats.ApplyAbilityStats(abilityName, abilityType, value);
                }
                break;
            }
        }
    }

    public void SendGameState(GameManager.GameState state)
    {
        if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("SyncGameState", RpcTarget.All, (int)state);
        }
    }

    public void SendPlayerAbility(int playerActorNumber, string abilityName, AbilityType abilityType, float value)
    {
        if (PhotonNetwork.InRoom)
        {
            photonView.RPC("SyncPlayerAbility", RpcTarget.All, playerActorNumber, abilityName, (int)abilityType, value);
        }
    }
    #endregion

    #region Photon回调接口实现
    public void OnConnected()
    {
        Debug.Log("已连接到Photon服务器");
    }

    public void OnConnectedToMaster()
    {
        isConnecting = false;
        Debug.Log("已连接到Photon主服务器");
        OnConnectedToMasterEvent?.Invoke();

        // 自动加入大厅
        PhotonNetwork.JoinLobby();
    }

    public void OnDisconnected(DisconnectCause cause)
    {
        isConnecting = false;
        Debug.Log($"与Photon服务器断开连接: {cause}");
        OnDisconnectedFromMasterEvent?.Invoke();
    }

    public void OnRegionListReceived(RegionHandler regionHandler)
    {
        Debug.Log("接收到区域列表");
    }

    public void OnCustomAuthenticationResponse(Dictionary<string, object> data)
    {
        Debug.Log("收到自定义认证响应");
    }

    public void OnCustomAuthenticationFailed(string debugMessage)
    {
        Debug.LogError($"自定义认证失败: {debugMessage}");
    }

    public void OnCreatedRoom()
    {
        Debug.Log("房间创建成功");
    }

    // 修改OnJoinedRoom方法，移除自动生成
    public void OnJoinedRoom()
    {
        Debug.Log($"加入房间成功: {PhotonNetwork.CurrentRoom.Name}");
        Debug.Log($"当前房间玩家数: {PhotonNetwork.CurrentRoom.PlayerCount}/{PhotonNetwork.CurrentRoom.MaxPlayers}");
        
        OnJoinedRoomEvent?.Invoke();

        // 移除自动生成，改为在游戏开始时生成
        // if (PhotonNetwork.IsMasterClient)
        // {
        //     SpawnPlayer();
        // }
    }

    public void OnLeftRoom()
    {
        Debug.Log("离开房间");
        OnLeftRoomEvent?.Invoke();
        
        // 重置生成标记
        hasSpawnedInThisSession = false;
    }

    public void OnCreateRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"创建房间失败: {message} (代码: {returnCode})");
        
        // 尝试加入随机房间
        JoinRandomRoom();
    }

    public void OnJoinRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"加入房间失败: {message} (代码: {returnCode})");
        
        // 尝试创建新房间
        CreateRoom();
    }

    public void OnJoinRandomFailed(short returnCode, string message)
    {
        Debug.Log($"加入随机房间失败: {message}，正在创建新房间...");
        
        // 创建新房间
        CreateRoom();
    }

    // 修改OnPlayerEnteredRoom方法，新玩家加入时由主机生成
    public void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log($"玩家 {newPlayer.NickName} 加入了房间");
        OnPlayerEnteredRoomEvent?.Invoke(newPlayer);
        
        // 移除为新玩家生成的逻辑，让每个玩家自己生成
        // if (PhotonNetwork.IsMasterClient && newPlayer.ActorNumber != PhotonNetwork.LocalPlayer.ActorNumber)
        // {
        //     StartCoroutine(SpawnPlayerForNewPlayer(newPlayer.ActorNumber));
        // }
    }

    public void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log($"玩家 {otherPlayer.NickName} 离开了房间");
        OnPlayerLeftRoomEvent?.Invoke(otherPlayer);
    }

    public void OnRoomListUpdate(List<RoomInfo> roomList)
    {
        // 房间列表更新时的处理
    }

    public void OnLobbyStatisticsUpdate(List<TypedLobbyInfo> lobbyStatistics)
    {
        // 大厅统计更新时的处理
    }

    public void OnJoinedLobby()
    {
        Debug.Log("已加入大厅");
    }

    public void OnLeftLobby()
    {
        Debug.Log("已离开大厅");
    }

    public void OnFriendListUpdate(List<FriendInfo> friendList)
    {
        // 好友列表更新时的处理
    }

    public void OnMasterClientSwitched(Player newMasterClient)
    {
        Debug.Log($"主客户端切换为: {newMasterClient.NickName}");
    }

    public void OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable changedProps)
    {
        // 玩家属性更新时的处理
    }

    public void OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesThatChanged)
    {
        // 房间属性更新时的处理
    }
    #endregion

    #region 调试功能
    [ContextMenu("连接到Photon")]
    public void DebugConnect()
    {
        ConnectToPhoton();
    }

    [ContextMenu("创建房间")]
    public void DebugCreateRoom()
    {
        CreateRoom();
    }

    [ContextMenu("加入随机房间")]
    public void DebugJoinRandomRoom()
    {
        JoinRandomRoom();
    }

    [ContextMenu("生成玩家")]
    public void DebugSpawnPlayer()
    {
        SpawnPlayer();
    }

    [ContextMenu("显示网络状态")]
    public void DebugShowNetworkStatus()
    {
        Debug.Log($"网络状态:");
        Debug.Log($"  已连接: {PhotonNetwork.IsConnected}");
        Debug.Log($"  在房间中: {PhotonNetwork.InRoom}");
        Debug.Log($"  是主客户端: {PhotonNetwork.IsMasterClient}");
        if (PhotonNetwork.CurrentRoom != null)
        {
            Debug.Log($"  房间名: {PhotonNetwork.CurrentRoom.Name}");
            Debug.Log($"  玩家数: {PhotonNetwork.CurrentRoom.PlayerCount}/{PhotonNetwork.CurrentRoom.MaxPlayers}");
        }
    }
    #endregion

    /// <summary>
    /// 注册预制体方法
    /// </summary>
    private void RegisterPrefabs()
    {
        if (playerPrefab != null)
        {
            string prefabName = playerPrefab.name.Trim();
            Debug.Log($"注册玩家预制体: {prefabName}");
            
            // 检查预制体是否在Resources文件夹中
            string resourcePath = GetResourcePath(playerPrefab);
            Debug.Log($"预制体资源路径: {resourcePath}");
            
            // 验证预制体是否可以加载
            GameObject testPrefab = Resources.Load<GameObject>(resourcePath);
            if (testPrefab != null)
            {
                Debug.Log($"预制体加载成功: {resourcePath}");
            }
            else
            {
                Debug.LogError($"无法从Resources加载预制体: {resourcePath}");
            }
        }
        else
        {
            Debug.LogError("playerPrefab未设置！");
        }
    }

    /// <summary>
    /// 获取预制体的Resources路径
    /// </summary>
    /// <param name="prefab"> 预制体 </param>
    /// <returns> 资源路径 </returns>
    private string GetResourcePath(GameObject prefab)
    {
#if UNITY_EDITOR
        string assetPath = UnityEditor.AssetDatabase.GetAssetPath(prefab);
        // Debug.Log($"预制体完整路径: {assetPath}");
        
        // 查找"Resources"在路径中的位置
        int resourcesIndex = assetPath.IndexOf("/Resources/");
        if (resourcesIndex != -1)
        {
            // 提取Resources文件夹后的路径，去掉.prefab扩展名
            string resourcePath = assetPath.Substring(resourcesIndex + 11); // "/Resources/" 长度为11
            resourcePath = resourcePath.Replace(".prefab", "");
            return resourcePath;
        }
        else
        {
            Debug.LogError($"预制体不在Resources文件夹中: {assetPath}");
            return prefab.name;
        }
#else
        // 运行时使用预制体名称作为备用方案
        Debug.Log($"运行时使用预制体名称: {prefab.name}");
        return prefab.name;
#endif
    }

    // 修改备用生成方法
    private void TryAlternativeSpawnMethod(string prefabName, Vector3 spawnPosition)
    {
        Debug.Log("尝试备用生成方法...");
        
        try
        {
            // 方法1：直接使用预制体名称
            GameObject player = PhotonNetwork.Instantiate(prefabName, spawnPosition, Quaternion.identity);
            if (player != null)
            {
                Debug.Log("备用方法1成功");
                hasSpawnedInThisSession = true;
                SetupPlayer(player);
                return;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"备用方法1失败: {e.Message}");
        }
        
        Debug.LogError("所有生成方法都失败了");
    }

    /// <summary>
    /// 设置玩家
    /// </summary>
    /// <param name="player"> 玩家 </param>
    private void SetupPlayer(GameObject player)
    {
        PlayerController playerController = player.GetComponent<PlayerController>();
        if (playerController != null)
        {
            playerController.playerID = PhotonNetwork.LocalPlayer.ActorNumber;
            Debug.Log($"玩家设置成功，ID: {PhotonNetwork.LocalPlayer.ActorNumber}");
        }
        
        OnPlayerSpawned?.Invoke(player.transform.position);
    }

    // 生成标记
    private bool hasSpawnedInThisSession = false;
} 