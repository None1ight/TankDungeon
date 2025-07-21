using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Realtime;
using Photon.Pun;

public class NetworkUIManager : MonoBehaviour
{
    [Header("连接界面")]
    public GameObject connectionPanel;
    public Button connectButton;
    public Button disconnectButton;
    public TextMeshProUGUI connectionStatusText;
    
    [Header("房间界面")]
    public GameObject roomPanel;
    public Button createRoomButton;
    public Button joinRoomButton;
    public Button joinRandomButton;
    public TMP_InputField roomNameInput;
    public TextMeshProUGUI roomStatusText;
    
    [Header("游戏界面")]
    public GameObject gamePanel;
    public TextMeshProUGUI playerCountText;
    public TextMeshProUGUI networkStatusText;
    public Button leaveRoomButton;
    
    [Header("玩家列表")]
    public Transform playerListContent;
    public GameObject playerListItemPrefab;
    
    [Header("设置")]
    public TMP_InputField playerNameInput;
    public Slider maxPlayersSlider;
    public TextMeshProUGUI maxPlayersText;
    
    private readonly List<GameObject> playerListItems = new();
    
    private void Start()
    {
        InitializeUI();
        SetupEventListeners();
        UpdateUI();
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
        
        // 显示连接界面
        ShowConnectionPanel();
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
    
    public void ConnectToServer()
    {
        if (!PhotonNetwork.IsConnected)
        {
            PhotonNetwork.ConnectUsingSettings();
            UpdateConnectionStatus("正在连接...");
        }
    }
    
    public void DisconnectFromServer()
    {
        if (PhotonNetwork.IsConnected)
        {
            PhotonNetwork.Disconnect();
            ShowConnectionPanel();
        }
    }
    
    public void CreateRoom()
    {
        if (PhotonNetwork.IsConnectedAndReady)
        {
            string roomName = roomNameInput?.text ?? "TankBattle";
            int maxPlayers = Mathf.RoundToInt(maxPlayersSlider?.value ?? 4);
            
            RoomOptions roomOptions = new RoomOptions
            {
                MaxPlayers = maxPlayers,
                IsVisible = true,
                IsOpen = true
            };
            
            PhotonNetwork.CreateRoom(roomName, roomOptions);
            UpdateRoomStatus("正在创建房间...");
        }
    }
    
    public void JoinRoom()
    {
        if (PhotonNetwork.IsConnectedAndReady)
        {
            string roomName = roomNameInput?.text ?? "TankBattle";
            PhotonNetwork.JoinRoom(roomName);
            UpdateRoomStatus("正在加入房间...");
        }
    }
    
    public void JoinRandomRoom()
    {
        if (PhotonNetwork.IsConnectedAndReady)
        {
            PhotonNetwork.JoinRandomRoom();
            UpdateRoomStatus("正在加入随机房间...");
        }
    }
    
    public void LeaveRoom()
    {
        if (PhotonNetwork.InRoom)
        {
            PhotonNetwork.LeaveRoom();
            ShowRoomPanel();
        }
    }
    
    #endregion
    
    #region 事件处理
    
    private void OnConnectedToServer()
    {
        UpdateConnectionStatus("已连接到服务器");
        ShowRoomPanel();
    }
    
    private void OnRoomJoined()
    {
        UpdateRoomStatus($"已加入房间: {PhotonNetwork.CurrentRoom?.Name}");
        ShowGamePanel();
        UpdatePlayerList();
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
        PhotonNetwork.NickName = newName;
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
            TextMeshProUGUI nameText = item.GetComponentInChildren<TextMeshProUGUI>();
            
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
    
    private void ShowConnectionPanel()
    {
        if (connectionPanel != null) connectionPanel.SetActive(true);
        if (roomPanel != null) roomPanel.SetActive(false);
        if (gamePanel != null) gamePanel.SetActive(false);
    }
    
    private void ShowRoomPanel()
    {
        if (connectionPanel != null) connectionPanel.SetActive(false);
        if (roomPanel != null) roomPanel.SetActive(true);
        if (gamePanel != null) gamePanel.SetActive(false);
    }
    
    private void ShowGamePanel()
    {
        if (connectionPanel != null) connectionPanel.SetActive(false);
        if (roomPanel != null) roomPanel.SetActive(false);
        if (gamePanel != null) gamePanel.SetActive(true);
    }
    
    #endregion
    
    private void Update()
    {
        // 定期更新UI状态
        if (Time.frameCount % 30 == 0) // 每30帧更新一次
        {
            UpdateUI();
        }
        
        // 自动处理Photon回调
        if (PhotonNetwork.IsConnectedAndReady && !PhotonNetwork.InRoom)
        {
            if (roomPanel != null && !roomPanel.activeSelf)
            {
                ShowRoomPanel();
            }
        }
        else if (PhotonNetwork.InRoom)
        {
            if (gamePanel != null && !gamePanel.activeSelf)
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