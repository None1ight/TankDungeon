using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class NetworkUIManager_Simple : MonoBehaviour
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
    
    private List<GameObject> playerListItems = new List<GameObject>();
    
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
            playerNameInput.text = "Player";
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
        Debug.Log("连接到服务器");
        UpdateConnectionStatus("正在连接...");
        // 模拟连接成功
        Invoke("OnConnectedToServer", 1f);
    }
    
    public void DisconnectFromServer()
    {
        Debug.Log("断开服务器连接");
        ShowConnectionPanel();
    }
    
    public void CreateRoom()
    {
        string roomName = roomNameInput?.text ?? "TankBattle";
        Debug.Log($"创建房间: {roomName}");
        UpdateRoomStatus("正在创建房间...");
        // 模拟创建成功
        Invoke("OnRoomJoined", 1f);
    }
    
    public void JoinRoom()
    {
        string roomName = roomNameInput?.text ?? "TankBattle";
        Debug.Log($"加入房间: {roomName}");
        UpdateRoomStatus("正在加入房间...");
        // 模拟加入成功
        Invoke("OnRoomJoined", 1f);
    }
    
    public void JoinRandomRoom()
    {
        Debug.Log("加入随机房间");
        UpdateRoomStatus("正在加入随机房间...");
        // 模拟加入成功
        Invoke("OnRoomJoined", 1f);
    }
    
    public void LeaveRoom()
    {
        Debug.Log("离开房间");
        ShowRoomPanel();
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
        UpdateRoomStatus("已加入房间: TankBattle");
        ShowGamePanel();
        UpdatePlayerList();
    }
    
    private void OnPlayerNameChanged(string newName)
    {
        Debug.Log($"玩家名称改为: {newName}");
    }
    
    private void OnMaxPlayersChanged(float value)
    {
        int maxPlayers = Mathf.RoundToInt(value);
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
                connectionStatusText.text = "未连接";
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
                roomStatusText.text = "未在房间中";
            }
        }
    }
    
    private void UpdatePlayerCount()
    {
        if (playerCountText != null)
        {
            int count = 1; // 模拟玩家数量
            int maxPlayers = Mathf.RoundToInt(maxPlayersSlider?.value ?? 4);
            playerCountText.text = $"玩家: {count}/{maxPlayers}";
        }
    }
    
    private void UpdateNetworkStatus()
    {
        if (networkStatusText != null)
        {
            networkStatusText.text = "客户端";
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
        
        // 模拟玩家列表
        if (playerListContent != null)
        {
            CreatePlayerListItem("Player 1", true);
            CreatePlayerListItem("Player 2", false);
        }
    }
    
    private void CreatePlayerListItem(string playerName, bool isHost)
    {
        if (playerListItemPrefab != null && playerListContent != null)
        {
            GameObject item = Instantiate(playerListItemPrefab, playerListContent);
            TextMeshProUGUI nameText = item.GetComponentInChildren<TextMeshProUGUI>();
            
            if (nameText != null)
            {
                nameText.text = playerName;
                
                // 如果是主机，添加标识
                if (isHost)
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
    }
} 