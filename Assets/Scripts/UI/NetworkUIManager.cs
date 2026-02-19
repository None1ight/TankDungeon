using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Realtime;
using Photon.Pun;
using System.Linq;

public class NetworkUIManager : MonoBehaviourPun, IConnectionCallbacks, IMatchmakingCallbacks, ILobbyCallbacks, IInRoomCallbacks
{
    [Header("连接界面")]
    public GameObject connectionPanel;
    public Button connectButton;
    public Button disconnectButton;
    public Text connectionStatusText;

    [Header("房间界面")]
    public GameObject roomPanel;
    public Button createRoomButton;
    public Button joinRoomButton;
    public Button joinRandomButton;
    public InputField roomNameInput;
    public Text roomStatusText;

    // 新增：房间操作状态管理
    private bool isJoiningRoom = false;
    private bool isCreatingRoom = false;
    private Coroutine joinRoomCoroutine;

    [Header("游戏房间联机界面")]
    public GameObject gameConnectPanel;
    public Text roomShowNameText;
    public Text playerCountText;
    public Text networkStatusText;
    public Button leaveRoomButton;
    public Button startGameButton;  // 开始游戏/准备按钮
    public Text gameStatusText;     // 游戏状态文本
    public Text buttonText;         // 新增：按钮文本组件

    [Header("玩家列表")]
    public Transform playerListContent;
    public GameObject playerListItemPrefab;

    [Header("设置")]
    public InputField playerNameInput;
    public Slider maxPlayersSlider;
    public Text maxPlayersText;

    private readonly List<GameObject> playerListItems = new();
    private Dictionary<int, bool> playerReadyStates = new Dictionary<int, bool>();  // 存储所有玩家的准备状态

    private void Start()
    {
        InitializeUI();
        SetupEventListeners();
        UpdateUI();

        // 注册Photon回调
        PhotonNetwork.AddCallbackTarget(this);

    }

    private void Awake()
    {
        // 删除所有photonView相关代码，让Unity自动处理
    }

    private void OnDestroy()
    {
        // 重置所有房间操作状态
        ResetAllRoomStates();
        
        // 取消注册Photon回调
        PhotonNetwork.RemoveCallbackTarget(this);
    }

    private void InitializeUI()
    {
        // 设置默认值
        if (playerNameInput != null)
        {
            playerNameInput.text = PhotonNetwork.NickName ?? "Player";
        }

        if (maxPlayersSlider != null)
        {
            maxPlayersSlider.value = 4;
            UpdateMaxPlayersText();
        }

        // 初始状态：不显示任何面板，等待用户操作
        hasUserInitiatedConnection = false;
        HideAllPanels();
    }

    private void SetupEventListeners()
    {
        // 连接按钮
        if (connectButton != null)
        {
            connectButton.onClick.AddListener(ConnectToServer);
        }

        if (disconnectButton != null)
        {
            disconnectButton.onClick.AddListener(DisconnectFromServer);
        }

        // 房间按钮
        if (createRoomButton != null)
        {
            createRoomButton.onClick.AddListener(CreateRoom);
        }

        if (joinRoomButton != null)
        {
            joinRoomButton.onClick.AddListener(JoinRoom);
        }

        if (joinRandomButton != null)
        {
            joinRandomButton.onClick.AddListener(JoinRandomRoom);
        }

        if (leaveRoomButton != null)
        {
            leaveRoomButton.onClick.AddListener(LeaveRoom);
        }

        // 修改：开始游戏/准备按钮事件
        if (startGameButton != null)
        {
            startGameButton.onClick.AddListener(OnStartGameButtonClicked);
        }

        // 输入字段
        if (playerNameInput != null)
        {
            playerNameInput.onValueChanged.AddListener(OnPlayerNameChanged);
        }

        if (maxPlayersSlider != null)
        {
            maxPlayersSlider.onValueChanged.AddListener(OnMaxPlayersChanged);
        }
    }

    #region 网络操作

    private bool IsReadyForMatchmaking
    {
        get
        {
            return PhotonNetwork.IsConnectedAndReady
                && PhotonNetwork.Server == ServerConnection.MasterServer;
        }
    }

    public void ConnectToServer()
    {
        hasUserInitiatedConnection = true;

        // 在连接前确保把输入框的昵称同步到 PhotonNetwork.NickName
        if (playerNameInput != null)
        {
            string enteredName = string.IsNullOrWhiteSpace(playerNameInput.text) ? null : playerNameInput.text.Trim();
            PhotonNetwork.NickName = string.IsNullOrEmpty(enteredName)
                ? ($"Player {UnityEngine.Random.Range(1000, 9999)}")
                : enteredName;
        }

        if (IsReadyForMatchmaking && !PhotonNetwork.InRoom)
        {
            ShowRoomPanel();
            return;
        }

        if (!PhotonNetwork.IsConnected)
        {
            // 使用PhotonNetworkManager进行连接
            if (PhotonNetworkManager.Instance != null)
            {
                PhotonNetworkManager.Instance.ConnectToPhoton();
            }
            else
            {
                PhotonNetwork.ConnectUsingSettings();
            }

            UpdateConnectionStatus("正在连接...");
        }
        else if (!PhotonNetwork.InRoom)
        {
            UpdateConnectionStatus("正在连接主服务器...");
        }
    }

    public void DisconnectFromServer()
    {
        hasUserInitiatedConnection = false;
        gameStarted = false;
        hasSpawnedPlayer = false;
        ResetAllRoomStates();

        if (PhotonNetwork.IsConnected)
        {
            PhotonNetwork.Disconnect();
            ShowConnectionPanel();
        }
    }

    public void CreateRoom()
    {
        // 防止重复点击
        if (isCreatingRoom)
        {
            Debug.Log("正在创建房间中，忽略重复点击");
            return;
        }

        // 检查是否已连接到主服务器并就绪（排除 NameServer 测速/切换过渡态）
        if (!IsReadyForMatchmaking)
        {
            UpdateRoomStatus(PhotonNetwork.IsConnected ? "正在连接主服务器，请稍候..." : "请先连接到服务器");
            return;
        }

        // 获取房间设置
        string roomName = roomNameInput?.text ?? "TankBattle";
        if (string.IsNullOrWhiteSpace(roomName))
        {
            UpdateRoomStatus("请输入房间名");
            return;
        }

        int maxPlayers = Mathf.RoundToInt(maxPlayersSlider?.value ?? 4);

        // 开始创建房间
        isCreatingRoom = true;
        UpdateCreateButtonState(false);

        RoomOptions roomOptions = new RoomOptions
        {
            MaxPlayers = maxPlayers,
            IsVisible = true,
            IsOpen = true
        };
        
        if (roomShowNameText != null)
        {
            roomShowNameText.text = roomName;
        }

        bool createSent = PhotonNetwork.CreateRoom(roomName, roomOptions);
        if (!createSent)
        {
            UpdateRoomStatus("创建房间请求发送失败，请稍后重试");
            ResetCreateRoomState();
            return;
        }

        UpdateRoomStatus("正在创建房间...");
    }

    public void JoinRoom()
    {
        // 防止重复点击
        if (isJoiningRoom)
        {
            Debug.Log("正在加入房间中，忽略重复点击");
            return;
        }

        // 获取房间名
        string roomName = roomNameInput?.text ?? "TankBattle";
        if (string.IsNullOrWhiteSpace(roomName))
        {
            UpdateRoomStatus("请输入房间名");
            return;
        }

        // 开始加入房间流程
        isJoiningRoom = true;
        UpdateJoinButtonState(false); // 禁用按钮
        
        // 启动加入房间协程
        if (joinRoomCoroutine != null)
        {
            StopCoroutine(joinRoomCoroutine);
        }
        joinRoomCoroutine = StartCoroutine(JoinRoomProcess(roomName));
    }

    // 新增：加入房间流程协程
    private IEnumerator JoinRoomProcess(string roomName)
    {
        Debug.Log($"开始加入房间流程: {roomName}");
        UpdateRoomStatus("正在处理加入房间请求...");

        // 第一步：确保已连接到主服务器并就绪
        if (!IsReadyForMatchmaking)
        {
            if (!PhotonNetwork.IsConnected)
            {
                Debug.Log("未连接到Photon服务器，开始连接");
                UpdateRoomStatus("正在连接到服务器...");
                ConnectToServer();
            }
            else
            {
                Debug.Log($"等待切换到主服务器，当前状态: Server={PhotonNetwork.Server}, State={PhotonNetwork.NetworkClientState}");
                UpdateRoomStatus("正在连接主服务器...");
            }

            // 等待连接到主服务器完成，最多等待15秒
            float connectTimeout = 15f;
            while (!IsReadyForMatchmaking && connectTimeout > 0f)
            {
                yield return new WaitForSeconds(0.1f);
                connectTimeout -= 0.1f;
            }

            if (!IsReadyForMatchmaking)
            {
                UpdateRoomStatus("连接主服务器失败，请稍后重试");
                ResetJoinRoomState();
                yield break;
            }
        }

        // 第二步：确保在大厅中
        if (!PhotonNetwork.InLobby)
        {
            Debug.Log("未在大厅中，正在加入大厅");
            UpdateRoomStatus("正在加入大厅...");

            if (PhotonNetwork.NetworkClientState != ClientState.JoiningLobby)
            {
                bool joinLobbySent = PhotonNetwork.JoinLobby();
                if (!joinLobbySent)
                {
                    UpdateRoomStatus("加入大厅请求发送失败，请稍后重试");
                    ResetJoinRoomState();
                    yield break;
                }
            }

            // 等待加入大厅，最多等待5秒
            float lobbyTimeout = 5f;
            while (!PhotonNetwork.InLobby && lobbyTimeout > 0f)
            {
                yield return new WaitForSeconds(0.1f);
                lobbyTimeout -= 0.1f;
            }

            if (!PhotonNetwork.InLobby)
            {
                UpdateRoomStatus("加入大厅失败，请稍后重试");
                ResetJoinRoomState();
                yield break;
            }
        }

        // 第三步：加入房间
        Debug.Log($"尝试加入房间: {roomName}");
        UpdateRoomStatus($"正在加入房间 '{roomName}'...");
        
        bool joinResult = PhotonNetwork.JoinRoom(roomName);
        if (!joinResult)
        {
            UpdateRoomStatus("加入房间失败：无法发送请求");
            ResetJoinRoomState();
            yield break;
        }

        // 等待加入房间结果，最多等待8秒
        float joinTimeout = 8f;
        bool joinCompleted = false;
        
        while (joinTimeout > 0 && !joinCompleted)
        {
            if (PhotonNetwork.InRoom)
            {
                // 成功加入房间
                Debug.Log($"成功加入房间: {PhotonNetwork.CurrentRoom.Name}");
                joinCompleted = true;
                break;
            }
            
            yield return new WaitForSeconds(0.1f);
            joinTimeout -= 0.1f;
        }

        if (!joinCompleted)
        {
            UpdateRoomStatus("加入房间超时，请稍后重试");
            ResetJoinRoomState();
        }
        // 如果成功加入，OnJoinedRoom回调会处理后续逻辑
    }

    // 新增：重置加入房间状态
    private void ResetJoinRoomState()
    {
        isJoiningRoom = false;
        UpdateJoinButtonState(true); // 恢复按钮
        
        if (joinRoomCoroutine != null)
        {
            StopCoroutine(joinRoomCoroutine);
            joinRoomCoroutine = null;
        }
    }

    // 新增：重置创建房间状态
    private void ResetCreateRoomState()
    {
        isCreatingRoom = false;
        UpdateCreateButtonState(true); // 恢复按钮
    }

    // 新增：重置所有房间操作状态
    private void ResetAllRoomStates()
    {
        ResetJoinRoomState();
        ResetCreateRoomState();
    }

    // 新增：更新加入按钮状态
    private void UpdateJoinButtonState(bool interactable)
    {
        if (joinRoomButton != null)
        {
            joinRoomButton.interactable = interactable;
            
            // 更新按钮文本
            Text buttonText = joinRoomButton.GetComponentInChildren<Text>();
            if (buttonText != null)
            {
                buttonText.text = interactable ? "加入房间" : "加入中...";
            }
        }
    }

    // 新增：更新创建按钮状态
    private void UpdateCreateButtonState(bool interactable)
    {
        if (createRoomButton != null)
        {
            createRoomButton.interactable = interactable;
            
            // 更新按钮文本
            Text buttonText = createRoomButton.GetComponentInChildren<Text>();
            if (buttonText != null)
            {
                buttonText.text = interactable ? "创建房间" : "创建中...";
            }
        }
    }

    public void JoinRandomRoom()
    {
        if (!IsReadyForMatchmaking)
        {
            UpdateRoomStatus(PhotonNetwork.IsConnected ? "正在连接主服务器，请稍候..." : "请先连接到服务器");
            return;
        }

        if (PhotonNetwork.JoinRandomRoom())
        {
            UpdateRoomStatus("正在加入随机房间...");
        }
        else
        {
            UpdateRoomStatus("加入随机房间失败：无法发送请求");
        }
    }

    public void LeaveRoom()
    {
        if (PhotonNetwork.InRoom)
        {
            PhotonNetwork.LeaveRoom();
            UpdateGameStatus("正在离开房间...");
        }
    }

    #endregion

    #region 事件处理

    // 实现IConnectionCallbacks
    public void OnConnected()
    {
        Debug.Log("已连接到Photon服务器");
    }

    public void OnConnectedToMaster()
    {
        Debug.Log("已连接到Photon主服务器");
        UpdateConnectionStatus("已连接到主服务器");
        ResetCreateRoomState();

        // 若正等待自动加入大厅，避免在 JoiningLobby 过渡态提前展示可操作面板；否则立即切到房间面板
        if (hasUserInitiatedConnection && !gameStarted && IsReadyForMatchmaking)
        {
            ShowRoomPanel();
        }
    }

    public void OnDisconnected(DisconnectCause cause)
    {
        Debug.Log($"与Photon服务器断开连接: {cause}");
        UpdateConnectionStatus("连接断开");
        
        // 重置所有房间操作状态与局内状态，避免掉线重连后被旧状态阻断
        gameStarted = false;
        hasSpawnedPlayer = false;
        ResetAllRoomStates();
        
        if (hasUserInitiatedConnection)
        {
            ShowConnectionPanel();
        }
    }

    /// <summary>
    /// 当接收到区域列表时调用
    /// </summary>
    /// <param name="regionHandler">包含区域信息的处理器</param>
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

    // 实现IMatchmakingCallbacks
    public void OnCreatedRoom()
    {
        Debug.Log("房间创建成功");
        UpdateRoomStatus("房间创建成功");
        
        // 重置创建房间状态
        ResetCreateRoomState();
    }

    public void OnJoinedRoom()
    {
        Debug.Log($"加入房间成功: {PhotonNetwork.CurrentRoom.Name}");
        UpdateRoomStatus($"已加入房间: {PhotonNetwork.CurrentRoom.Name}");
        
        // 新增：同步房间名字给所有玩家
        if (roomShowNameText != null)
        {
            roomShowNameText.text = PhotonNetwork.CurrentRoom.Name;
        }
        
        // 重置加入房间状态
        ResetJoinRoomState();
        
        ShowGamePanel();
        UpdatePlayerList();
        UpdateStartGameButton();

        // 初始化准备状态
        InitializeReadyStates();

        // 重置生成标记
        hasSpawnedPlayer = false;
    }

    public void OnLeftRoom()
    {
        Debug.Log("离开房间");

        // 重置生成标记与房间操作状态
        hasSpawnedPlayer = false;
        gameStarted = false; // 重置游戏开始标记
        ResetAllRoomStates();

        if (hasUserInitiatedConnection && IsReadyForMatchmaking)
        {
            ShowRoomPanel();
        }
    }

    public void OnCreateRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"创建房间失败: {message} (代码: {returnCode})");
        UpdateRoomStatus($"创建房间失败: {message}");
        
        // 重置创建房间状态
        ResetCreateRoomState();
    }

    public void OnJoinRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"加入房间失败: {message} (代码: {returnCode})");
        UpdateRoomStatus($"加入房间失败: {message}");
        
        // 重置加入房间状态
        ResetJoinRoomState();
    }

    public void OnJoinRandomFailed(short returnCode, string message)
    {
        Debug.Log($"加入随机房间失败: {message}");
        UpdateRoomStatus($"加入随机房间失败: {message}");
    }

    // 实现ILobbyCallbacks
    public void OnJoinedLobby()
    {
        Debug.Log("已加入大厅");
        UpdateConnectionStatus("已加入大厅");

        if (hasUserInitiatedConnection && !gameStarted && !PhotonNetwork.InRoom)
        {
            ShowRoomPanel();
        }
    }

    public void OnLeftLobby()
    {
        Debug.Log("已离开大厅");
    }

    public void OnRoomListUpdate(List<RoomInfo> roomList)
    {
        // 房间列表更新时的处理
    }

    public void OnLobbyStatisticsUpdate(List<TypedLobbyInfo> lobbyStatistics)
    {
        // 大厅统计更新时的处理
    }

    public void OnFriendListUpdate(List<FriendInfo> friendList)
    {
        // 好友列表更新时的处理
    }

    // 实现IInRoomCallbacks
    public void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log($"玩家 {newPlayer.NickName} 加入了房间");
        OnPlayerJoined();

        // 为新玩家初始化准备状态
        playerReadyStates[newPlayer.ActorNumber] = false;
        UpdateStartGameButton();
        UpdateGameStatus();
    }

    public void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log($"玩家 {otherPlayer.NickName} 离开了房间");
        OnPlayerLeft();

        // 移除离开玩家的准备状态
        if (playerReadyStates.ContainsKey(otherPlayer.ActorNumber))
        {
            playerReadyStates.Remove(otherPlayer.ActorNumber);
        }
        UpdateStartGameButton();
        UpdateGameStatus();
    }

    /// <summary>
    /// 主客户端切换
    /// </summary>
    /// <param name="newMasterClient"></param>
    public void OnMasterClientSwitched(Player newMasterClient)
    {
        Debug.Log($"主客户端切换为: {newMasterClient.NickName}");
        UpdateStartGameButton();
        UpdateGameStatus();

        // 如果新主机是本地玩家，重置准备状态
        if (newMasterClient.ActorNumber == PhotonNetwork.LocalPlayer.ActorNumber)
        {
            isReady = false;
            UpdateButtonText();
        }
    }

    public void OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable changedProps)
    {
        // 玩家属性更新时的处理
    }

    public void OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesThatChanged)
    {
        // 房间属性更新时的处理
    }

    private void OnPlayerJoined()
    {
        UpdatePlayerList();
        UpdatePlayerCount();
    }

    private void OnPlayerLeft()
    {
        UpdatePlayerList();
        UpdatePlayerCount();
    }

    private void OnPlayerNameChanged(string newName)
    {
        // 规范化昵称并同步给Photon
        string sanitized = string.IsNullOrWhiteSpace(newName) ? string.Empty : newName.Trim();
        PhotonNetwork.NickName = string.IsNullOrEmpty(sanitized) ? ($"Player {PhotonNetwork.LocalPlayer?.ActorNumber}") : sanitized;

        // 如果已经在房间中，立刻刷新玩家列表与状态展示
        if (PhotonNetwork.InRoom)
        {
            UpdatePlayerList();
            UpdateGameStatus();
            UpdateStartGameButton();
        }
    }

    private void OnMaxPlayersChanged(float value)
    {
        UpdateMaxPlayersText();
    }

    #endregion

    #region UI更新

    private void UpdateUI()
    {
        UpdateConnectionStatus();
        UpdateRoomStatus();
        UpdatePlayerCount();
        UpdateNetworkStatus();
        UpdateGameStatus();        // 新增
        UpdateStartGameButton();   // 新增
    }

    private void UpdateConnectionStatus(string customStatus = null)
    {
        if (connectionStatusText != null)
        {
            if (customStatus != null)
            {
                connectionStatusText.text = customStatus;
            }
            else
            {
                bool isConnected = PhotonNetwork.IsConnected;
                connectionStatusText.text = isConnected ? "已连接" : "未连接";
            }
        }
    }

    private void UpdateRoomStatus(string customStatus = null)
    {
        if (roomStatusText != null)
        {
            if (customStatus != null)
            {
                roomStatusText.text = customStatus;
            }
            else
            {
                bool inRoom = PhotonNetwork.InRoom;
                roomStatusText.text = inRoom ? "在房间中" : "未在房间中";
            }
        }
    }

    private void UpdatePlayerCount()
    {
        if (playerCountText != null)
        {
            int count = PhotonNetwork.CurrentRoom?.PlayerCount ?? 0;
            int maxPlayers = PhotonNetwork.CurrentRoom?.MaxPlayers ?? 4;
            playerCountText.text = $"玩家: {count}/{maxPlayers}";
        }
    }

    private void UpdateNetworkStatus()
    {
        if (networkStatusText != null)
        {
            bool isHost = PhotonNetwork.IsMasterClient;
            networkStatusText.text = isHost ? "主机" : "客户端";
        }
    }

    private void UpdateMaxPlayersText()
    {
        if (maxPlayersText != null && maxPlayersSlider != null)
        {
            int value = Mathf.RoundToInt(maxPlayersSlider.value);
            maxPlayersText.text = $"最大玩家数: {value}";
        }
    }

    private void UpdatePlayerList()
    {
        // 清除现有列表
        foreach (var item in playerListItems)
        {
            if (item != null)
            {
                Destroy(item);
            }
        }
        playerListItems.Clear();

        // 获取玩家列表
        if (PhotonNetwork.CurrentRoom != null && playerListContent != null)
        {
            foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
            {
                CreatePlayerListItem(player);
            }
        }
    }

    private void CreatePlayerListItem(Photon.Realtime.Player player)
    {
        if (playerListItemPrefab != null && playerListContent != null)
        {
            GameObject item = Instantiate(playerListItemPrefab, playerListContent);
            Text nameText = item.GetComponentInChildren<Text>();

            if (nameText != null)
            {
                string playerName = string.IsNullOrEmpty(player.NickName) ? $"Player {player.ActorNumber}" : player.NickName;
                nameText.text = playerName;

                // 如果是主机，添加标识
                if (player.IsMasterClient)
                {
                    nameText.text += " (主机)";
                }
            }

            playerListItems.Add(item);
        }
    }

    #endregion

    #region 面板显示

    public void ShowConnectionPanel()
    {
        if (connectionPanel != null) connectionPanel.SetActive(true);
        if (roomPanel != null) roomPanel.SetActive(false);
        if (gameConnectPanel != null) gameConnectPanel.SetActive(false);
    }

    public void ShowRoomPanel()
    {
        if (connectionPanel != null) connectionPanel.SetActive(false);
        if (roomPanel != null) roomPanel.SetActive(true);
        if (gameConnectPanel != null) gameConnectPanel.SetActive(false);
    }

    public void ShowGamePanel()
    {
        Debug.Log("显示游戏面板");

        if (connectionPanel != null) connectionPanel.SetActive(false);
        if (roomPanel != null) roomPanel.SetActive(false);
        if (gameConnectPanel != null)
        {
            gameConnectPanel.SetActive(true);
            Debug.Log("游戏面板已激活");
        }

        // 更新开始游戏按钮状态
        UpdateStartGameButton();
    }

    #endregion

    private bool gameStarted = false; // 新增：游戏开始标记

    private void Update()
    {
        // 定期更新UI状态
        if (Time.frameCount % 30 == 0) // 每30帧更新一次
        {
            UpdateUI();
        }

        // 如果游戏已经开始，不再自动切换面板
        if (gameStarted)
        {
            // 确保GameConnectPanel保持隐藏
            if (gameConnectPanel != null && gameConnectPanel.activeSelf)
            {
                Debug.Log("游戏已开始，强制隐藏GameConnectPanel");
                gameConnectPanel.SetActive(false);
            }
            return;
        }

        // 只有在用户主动连接后才自动切换面板
        if (hasUserInitiatedConnection)
        {
            // 自动处理Photon回调：仅在真正连上 MasterServer 并就绪时展示房间面板
            if (IsReadyForMatchmaking && !PhotonNetwork.InRoom)
            {
                if (roomPanel != null && !roomPanel.activeSelf)
                {
                    ShowRoomPanel();
                }
            }
            else if (PhotonNetwork.InRoom)
            {
                if (gameConnectPanel != null && !gameConnectPanel.activeSelf)
                {
                    ShowGamePanel();
                    UpdatePlayerList();
                }
            }
            else if (!PhotonNetwork.IsConnected)
            {
                if (connectionPanel != null && !connectionPanel.activeSelf)
                {
                    ShowConnectionPanel();
                }
            }
        }
    }

    private bool hasUserInitiatedConnection = false;
    private bool isReady = false;
    private bool hasSpawnedPlayer = false;

    // 新增公共方法
    public void HideAllPanels()
    {
        // Debug.Log("隐藏所有网络UI面板");

        if (connectionPanel != null)
        {
            connectionPanel.SetActive(false);
            //Debug.Log("隐藏连接面板");
        }

        if (roomPanel != null)
        {
            roomPanel.SetActive(false);
            //Debug.Log("隐藏房间面板");
        }

        if (gameConnectPanel != null)
        {
            gameConnectPanel.SetActive(false);
            //Debug.Log("隐藏游戏连接面板");
        }
    }

    private void ForceHideAllPanels()
    {
        Debug.Log("强制隐藏所有网络UI面板");

        // 直接设置所有面板为false
        if (connectionPanel != null)
        {
            connectionPanel.SetActive(false);
        }

        if (roomPanel != null)
        {
            // Debug.Log($"房间面板当前状态: {roomPanel.activeSelf}");
            roomPanel.SetActive(false);
            // Debug.Log($"房间面板设置后状态: {roomPanel.activeSelf}");
        }

        if (gameConnectPanel != null)
        {
            gameConnectPanel.SetActive(false);
        }

        // 确保所有面板都被隐藏
        StartCoroutine(EnsurePanelsHidden());
    }

    // 修改EnsurePanelsHidden方法，添加更多检查
    private IEnumerator EnsurePanelsHidden()
    {
        yield return new WaitForEndOfFrame();

        // 再次检查并隐藏面板
        if (connectionPanel != null && connectionPanel.activeSelf)
        {
            connectionPanel.SetActive(false);
            Debug.Log("二次隐藏连接面板");
        }

        if (roomPanel != null && roomPanel.activeSelf)
        {
            roomPanel.SetActive(false);
            Debug.Log("二次隐藏房间面板");
        }

        if (gameConnectPanel != null && gameConnectPanel.activeSelf)
        {
            gameConnectPanel.SetActive(false);
            Debug.Log("二次隐藏游戏连接面板");
        }

        // 等待另一帧再次检查
        yield return new WaitForEndOfFrame();

        if (gameConnectPanel != null && gameConnectPanel.activeSelf)
        {
            Debug.LogWarning("GameConnectPanel仍然激活！尝试第三次隐藏");
            gameConnectPanel.SetActive(false);

            // 检查是否有其他脚本在重新激活面板
            Debug.LogWarning($"GameConnectPanel GameObject: {gameConnectPanel.name}");
            Debug.LogWarning($"GameConnectPanel Parent: {gameConnectPanel.transform.parent?.name}");
        }
    }

    public void StartGame()
    {
        // 只有主机可以开始游戏
        if (!PhotonNetwork.IsMasterClient)
        {
            UpdateGameStatus("只有主机可以开始游戏");
            return;
        }

        // 检查房间中是否有足够的玩家
        if (PhotonNetwork.CurrentRoom.PlayerCount < 1)
        {
            UpdateGameStatus("房间中没有玩家");
            return;
        }

        // 检查所有玩家是否都准备好了
        if (!AreAllPlayersReady())
        {
            int readyCount = GetReadyPlayerCount();
            int totalPlayers = PhotonNetwork.CurrentRoom.PlayerCount - 1;
            UpdateGameStatus($"等待所有玩家准备 ({readyCount}/{totalPlayers})");
            return;
        }

        // 通过RPC通知所有玩家开始游戏
        photonView.RPC("OnGameStarted", RpcTarget.All);
    }

    // 新增：游戏开始RPC
    [PunRPC]
    public void OnGameStarted()
    {
        Debug.Log("游戏开始！OnGameStarted RPC被调用");
        gameStarted = true; // 设置游戏开始标记
        UpdateGameStatus("游戏开始！");

        // 立即强制隐藏GameConnectPanel
        if (gameConnectPanel != null)
        {
            Debug.Log($"OnGameStarted: GameConnectPanel当前状态: {gameConnectPanel.activeSelf}");
            gameConnectPanel.SetActive(false);
            Debug.Log($"OnGameStarted: 强制设置GameConnectPanel为false后状态: {gameConnectPanel.activeSelf}");
        }

        // 强制隐藏所有网络UI面板
        ForceHideAllPanels();

        // 通知GameManager开始游戏
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StartNewGame(true); // true表示多人游戏
        }
        else
        {
            Debug.LogError("GameManager.Instance is null!");
        }

        // 确保显示游戏UI
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowGameUI();
        }
        else
        {
            Debug.LogError("UIManager.Instance is null!");
        }

        // 延迟再次隐藏面板，确保UI切换完成
        StartCoroutine(DelayedHidePanels());

        // 生成玩家（确保在UI切换后生成）
        StartCoroutine(SpawnPlayerAfterUI());
    }

    // 修改SpawnPlayerAfterUI方法，所有玩家都生成
    private IEnumerator SpawnPlayerAfterUI()
    {
        // 等待一帧确保UI切换完成
        yield return new WaitForEndOfFrame();

        // 检查是否已经生成过玩家
        if (hasSpawnedPlayer)
        {
            Debug.Log("玩家已经生成过，跳过重复生成");
            yield break;
        }

        // 所有玩家都生成自己的坦克
        if (PhotonNetworkManager.Instance != null)
        {
            hasSpawnedPlayer = true; // 设置生成标记
            Debug.Log($"客户端 {PhotonNetwork.LocalPlayer.ActorNumber} 开始生成自己的玩家");
            PhotonNetworkManager.Instance.SpawnPlayer();
        }
        else
        {
            Debug.LogError("PhotonNetworkManager.Instance is null!");
        }
    }

    // 新增：延迟隐藏面板的协程
    private IEnumerator DelayedHidePanels()
    {
        // 等待多帧确保UI完全切换
        for (int i = 0; i < 5; i++)
        {
            yield return new WaitForEndOfFrame();

            if (gameConnectPanel != null && gameConnectPanel.activeSelf)
            {
                Debug.Log($"第{i + 1}次强制隐藏GameConnectPanel");
                gameConnectPanel.SetActive(false);
            }

            if (connectionPanel != null && connectionPanel.activeSelf)
            {
                connectionPanel.SetActive(false);
            }

            if (roomPanel != null && roomPanel.activeSelf)
            {
                roomPanel.SetActive(false);
            }
        }

        Debug.Log("延迟隐藏面板完成");
    }

    // 新增：更新开始游戏按钮状态
    private void UpdateStartGameButton()
    {
        if (startGameButton != null)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                // 主机：检查是否可以开始游戏
                bool canStartGame = PhotonNetwork.InRoom && AreAllPlayersReady();
                startGameButton.interactable = canStartGame;
                startGameButton.gameObject.SetActive(true);
            }
            else
            {
                // 客户端：总是可以点击准备按钮
                startGameButton.interactable = PhotonNetwork.InRoom;
                startGameButton.gameObject.SetActive(true);
            }

            UpdateButtonText();
        }
    }

    // 新增：更新游戏状态文本
    private void UpdateGameStatus(string status = null)
    {
        if (gameStatusText != null)
        {
            if (status != null)
            {
                gameStatusText.text = status;
            }
            else
            {
                if (PhotonNetwork.InRoom)
                {
                    if (PhotonNetwork.IsMasterClient)
                    {
                        int readyCount = GetReadyPlayerCount();
                        int totalPlayers = PhotonNetwork.CurrentRoom.PlayerCount - 1; // 减去主机

                        if (totalPlayers == 0)
                        {
                            gameStatusText.text = "房间中只有您一人，可以开始游戏";
                        }
                        else if (readyCount == totalPlayers)
                        {
                            gameStatusText.text = $"所有玩家已准备 ({readyCount}/{totalPlayers})，可以开始游戏";
                        }
                        else
                        {
                            gameStatusText.text = $"等待玩家准备 ({readyCount}/{totalPlayers})";
                        }
                    }
                    else
                    {
                        if (isReady)
                        {
                            gameStatusText.text = "您已准备，等待主机开始游戏";
                        }
                        else
                        {
                            gameStatusText.text = "请点击准备按钮";
                        }
                    }
                }
                else
                {
                    gameStatusText.text = "未在房间中";
                }
            }
        }
    }

    // 按钮点击处理方法
    private void OnStartGameButtonClicked()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            // 主机点击开始游戏
            StartGame();
        }
        else
        {
            // 客户端点击准备/取消准备
            ToggleReady();
        }
    }

    // 新增：切换准备状态
    private void ToggleReady()
    {
        isReady = !isReady;

        // 添加空值检查
        if (photonView != null)
        {
            // 通过RPC同步准备状态
            photonView.RPC("SetPlayerReady", RpcTarget.All, PhotonNetwork.LocalPlayer.ActorNumber, isReady);
        }
        else
        {
            Debug.LogError("PhotonView is null! Please add PhotonView component to NetworkUIManager.");
            // 直接更新本地状态
            SetPlayerReady(PhotonNetwork.LocalPlayer.ActorNumber, isReady);
        }

        UpdateButtonText();
    }

    // 新增：设置玩家准备状态RPC
    [PunRPC]
    public void SetPlayerReady(int playerActorNumber, bool ready)
    {
        Debug.Log($"SetPlayerReady RPC called: Player {playerActorNumber}, Ready: {ready}");

        // 更新玩家准备状态字典
        playerReadyStates[playerActorNumber] = ready;

        // 更新本地玩家的准备状态
        if (PhotonNetwork.LocalPlayer.ActorNumber == playerActorNumber)
        {
            isReady = ready;
        }

        Debug.Log($"玩家 {playerActorNumber} 准备状态: {ready}");
        Debug.Log($"当前准备状态字典: {string.Join(", ", playerReadyStates.Select(kvp => $"{kvp.Key}:{kvp.Value}"))}");

        // 更新UI
        UpdateButtonText();
        UpdateGameStatus();
        UpdateStartGameButton();
    }

    private bool AreAllPlayersReady()
    {
        if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
            return false;

        // 检查房间中所有玩家是否都准备好了
        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            // 跳过主机（主机不需要准备）
            if (player.IsMasterClient)
                continue;

            // 检查玩家是否在准备状态字典中，且状态为true
            if (!playerReadyStates.ContainsKey(player.ActorNumber) || !playerReadyStates[player.ActorNumber])
            {
                return false;
            }
        }

        return true;
    }

    private void UpdateButtonText()
    {
        if (buttonText != null && PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                int readyCount = GetReadyPlayerCount();
                int totalPlayers = PhotonNetwork.CurrentRoom.PlayerCount - 1; // 减去主机

                if (totalPlayers == 0)
                {
                    buttonText.text = "开始游戏";
                }
                else if (readyCount == totalPlayers)
                {
                    buttonText.text = "开始游戏";
                }
                else
                {
                    buttonText.text = $"等待准备 ({readyCount}/{totalPlayers})";
                }
            }
            else
            {
                if (isReady)
                {
                    buttonText.text = "取消准备";
                }
                else
                {
                    buttonText.text = "准备";
                }
            }
        }
    }

    // 新增：初始化准备状态
    private void InitializeReadyStates()
    {
        playerReadyStates.Clear();
        isReady = false;

        // 为房间中所有玩家初始化准备状态
        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            playerReadyStates[player.ActorNumber] = false;
        }

        UpdateButtonText();
        UpdateGameStatus();
    }

    // 新增：获取已准备玩家数量
    private int GetReadyPlayerCount()
    {
        int count = 0;
        foreach (var kvp in playerReadyStates)
        {
            if (kvp.Value)
            {
                count++;
            }
        }
        return count;
    }
}