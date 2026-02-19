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

            // 注册 Photon 回调，确保房间与断线事件能正常派发给订阅方
            PhotonNetwork.AddCallbackTarget(this);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            PhotonNetwork.RemoveCallbackTarget(this);
            Instance = null;
        }
    }

    // ✅ 优化：网络性能配置（专为PhotonTransformView同步优化）
    private void ConfigureNetworkSettings()
    {
        // 🚀 为PhotonTransformView优化的网络频率设置
        PhotonNetwork.SendRate = 30; // 提升到30Hz，确保位置同步流畅
        PhotonNetwork.SerializationRate = 25; // 提升到25Hz，匹配位置同步需求
        
        // 启用数据压缩和缓存优化
        PhotonNetwork.UseRpcMonoBehaviourCache = true;
        
        // 设置网络延迟模拟（仅用于测试，生产环境应注释掉）
        // PhotonNetwork.IsMessageQueueRunning = true;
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
    }

    public void DisconnectFromPhoton()
    {
        PhotonNetwork.Disconnect();
    }
    #endregion

    #region 房间管理
    public bool IsReadyForMatchmaking
    {
        get
        {
            return PhotonNetwork.IsConnectedAndReady
                && PhotonNetwork.Server == ServerConnection.MasterServer;
        }
    }

    public void CreateRoom(string roomName = null)
    {
        if (!IsReadyForMatchmaking)
        {
            return;
        }

        if (string.IsNullOrEmpty(roomName))
            roomName = defaultRoomName + "_" + UnityEngine.Random.Range(1000, 9999);

        RoomOptions roomOptions = new RoomOptions
        {
            MaxPlayers = maxPlayersPerRoom,
            IsVisible = true,
            IsOpen = true
        };

        PhotonNetwork.CreateRoom(roomName, roomOptions);
    }

    public void JoinRoom(string roomName)
    {
        if (!IsReadyForMatchmaking)
        {
            return;
        }

        PhotonNetwork.JoinRoom(roomName);
    }

    public void JoinRandomRoom()
    {
        if (!IsReadyForMatchmaking)
        {
            return;
        }

        PhotonNetwork.JoinRandomRoom();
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
            return;
        }

        // 获取预制体名称和路径
        string prefabName = playerPrefab.name.Trim();
        string resourcePath = GetResourcePath(playerPrefab);
        Vector3 spawnPosition = GetRandomSpawnPosition();
        
        Debug.Log($"尝试生成玩家: 资源路径={resourcePath}, 位置={spawnPosition}");
        
        try
        {
            // 每个玩家生成自己的坦克
            GameObject player = PhotonNetwork.Instantiate(resourcePath, spawnPosition, Quaternion.identity);
            
            if (player != null)
            {
                Debug.Log($"玩家生成成功: {player.name}");
                hasSpawnedInThisSession = true; // 设置生成标记
                SetupPlayer(player);
            }
            else
            {
                Debug.LogError($"玩家生成失败，PhotonNetwork.Instantiate返回null。资源路径: {resourcePath}");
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


    public void SendGameState(GameManager.GameState state)
    {
        if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC("SyncGameState", RpcTarget.All, (int)state);
        }
    }

    #endregion

    #region Photon回调接口实现
    public void OnConnected()
    {
    }

    public void OnConnectedToMaster()
    {
        isConnecting = false;
        OnConnectedToMasterEvent?.Invoke();

        // 自动加入大厅（仅在位于主服务器且尚未加入大厅时发起）
        if (PhotonNetwork.NetworkClientState == ClientState.ConnectedToMasterServer)
        {
            PhotonNetwork.JoinLobby();
        }
    }

    public void OnDisconnected(DisconnectCause cause)
    {
        isConnecting = false;
        OnDisconnectedFromMasterEvent?.Invoke();
    }

    public void OnRegionListReceived(RegionHandler regionHandler)
    {
    }

    public void OnCustomAuthenticationResponse(Dictionary<string, object> data)
    {
    }

    public void OnCustomAuthenticationFailed(string debugMessage)
    {
        Debug.LogError($"自定义认证失败: {debugMessage}");
    }

    public void OnCreatedRoom()
    {
    }

    // 修改OnJoinedRoom方法，移除自动生成
    public void OnJoinedRoom()
    {
        OnJoinedRoomEvent?.Invoke();

        // 移除自动生成，改为在游戏开始时生成
        // if (PhotonNetwork.IsMasterClient)
        // {
        //     SpawnPlayer();
        // }
    }

    public void OnLeftRoom()
    {
        OnLeftRoomEvent?.Invoke();
        
        // 重置生成标记
        hasSpawnedInThisSession = false;
    }

    public void OnCreateRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"创建房间失败: {message} (代码: {returnCode})");
    }

    public void OnJoinRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"加入房间失败: {message} (代码: {returnCode})");
    }

    public void OnJoinRandomFailed(short returnCode, string message)
    {
        Debug.LogWarning($"加入随机房间失败: {message} (代码: {returnCode})");
    }

    // 修改OnPlayerEnteredRoom方法，新玩家加入时由主机生成
    public void OnPlayerEnteredRoom(Player newPlayer)
    {
        OnPlayerEnteredRoomEvent?.Invoke(newPlayer);
        
        // 移除为新玩家生成的逻辑，让每个玩家自己生成
        // if (PhotonNetwork.IsMasterClient && newPlayer.ActorNumber != PhotonNetwork.LocalPlayer.ActorNumber)
        // {
        //     StartCoroutine(SpawnPlayerForNewPlayer(newPlayer.ActorNumber));
        // }
    }

    public void OnPlayerLeftRoom(Player otherPlayer)
    {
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
    }

    public void OnLeftLobby()
    {
    }

    public void OnFriendListUpdate(List<FriendInfo> friendList)
    {
        // 好友列表更新时的处理
    }

    public void OnMasterClientSwitched(Player newMasterClient)
    {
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
            // 检查预制体是否在Resources文件夹中
            string resourcePath = GetResourcePath(playerPrefab);
            
            // 验证预制体是否可以加载
            GameObject testPrefab = Resources.Load<GameObject>(resourcePath);
            if (testPrefab == null)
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
        // 运行时根据预制体名称确定正确的Resources路径
        string prefabName = prefab.name;
        
        // 针对特定预制体的路径映射
        if (prefabName == "TankPlayer")
        {
            return "Prefabs/Player/TankPlayer";
        }
        
        // 默认情况下尝试常见的路径
        return prefabName;
#endif
    }

    // 修改备用生成方法
    private void TryAlternativeSpawnMethod(string prefabName, Vector3 spawnPosition)
    {
        string[] alternativePaths = {
            prefabName,                         // 直接使用名称
            $"Prefabs/Player/{prefabName}",     // 标准玩家路径
            $"Player/{prefabName}",             // 简化玩家路径
            $"Prefabs/{prefabName}",            // 通用预制体路径
        };
        
        foreach (string path in alternativePaths)
        {
            try
            {
                Debug.Log($"尝试备用路径: {path}");
                GameObject player = PhotonNetwork.Instantiate(path, spawnPosition, Quaternion.identity);
                if (player != null)
                {
                    Debug.Log($"备用路径生成成功: {path}");
                    hasSpawnedInThisSession = true;
                    SetupPlayer(player);
                    return;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"备用路径 {path} 失败: {e.Message}");
            }
        }
        
        Debug.LogError("所有生成方法都失败了，请检查TankPlayer预制体是否正确配置");
    }

    /// <summary>
    /// 设置玩家
    /// </summary>
    /// <param name="player"> 玩家 </param>
    private void SetupPlayer(GameObject player)
    {
        if (player == null)
        {
            Debug.LogError("SetupPlayer: 传入的player对象为null");
            return;
        }
        
        PlayerController playerController = player.GetComponent<PlayerController>();
        if (playerController != null)
        {
            playerController.playerID = PhotonNetwork.LocalPlayer.ActorNumber;
            Debug.Log($"玩家设置完成: ID={playerController.playerID}");
        }
        else
        {
            Debug.LogWarning($"玩家对象 {player.name} 没有PlayerController组件");
        }
        
        // 新增：尝试初始化名字UI
        try
        {
            var nameUi = player.GetComponentInChildren<PlayerNameUI>(true);
            if (nameUi != null)
            {
                nameUi.InitializeName();
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"初始化玩家名字UI失败: {e.Message}");
        }
        
        try
        {
            OnPlayerSpawned?.Invoke(player.transform.position);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"OnPlayerSpawned事件调用失败: {e.Message}");
        }
    }

    // 生成标记
    private bool hasSpawnedInThisSession = false;
} 