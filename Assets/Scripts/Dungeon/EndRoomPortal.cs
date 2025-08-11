using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;

/// <summary>
/// EndRoom传送门交互物 
/// 通过UIManager控制下一关按钮显示
/// </summary>
public class EndRoomPortal : MonoBehaviourPun
{
    [Header("状态配置")]
    [Tooltip("状态提示文本")]
    public Text statusText;
    
    [Tooltip("状态面板背景图片")]
    public Image statusPanel;
    
    [Tooltip("UI Canvas组件（WorldSpace模式需要相机）")]
    public Canvas uiCanvas;
    
    [Header("触发设置")]
    [Tooltip("是否只允许主机触发胜利（多人模式）")]
    public bool masterClientOnly = true;
    
    [Tooltip("多人模式下是否需要所有玩家都在范围内")]
    public bool requireAllPlayersInRange = true;
    
    [Header("文本配置")]
    [Tooltip("等待其他玩家的提示文本")]
    public string waitingForPlayersText = "等待所有玩家到达传送门...";
    
    [Tooltip("可以进入下一关的提示文本")]
    public string readyToNextLevelText = "所有玩家已就位，可以进入下一关！";
    
    [Tooltip("单人模式的提示文本")]
    public string singlePlayerText = "到达传送门，可以进入下一关！";
    
    [Tooltip("非房主等待提示文本")]
    public string waitingForMasterText = "等待房主操作传送门...";
    
    private bool hasTriggered = false;
    private HashSet<int> playersInRange = new HashSet<int>(); // 记录在范围内的玩家ID
    private bool isStatusUIVisible = false;
    private bool isPhotonViewValid = false; // PhotonView是否有效
    private Camera currentCamera; // 当前使用的相机
    
    // UIManager引用
    private UIManager uiManager;
    
    private void Awake()
    {
        // 检查PhotonView组件
        if (photonView == null)
        {
            Debug.LogError("EndRoomPortal: 缺少PhotonView组件！多人模式需要PhotonView组件才能正常工作。");
            isPhotonViewValid = false;
        }
        else if (photonView.ViewID == 0)
        {
            Debug.LogWarning("EndRoomPortal: PhotonView的ViewID为0，可能是预制体未正确设置。请确保预制体保存在Resources文件夹中并正确配置。");
            isPhotonViewValid = false;
        }
        else
        {
            isPhotonViewValid = true;
        }
        
        // 获取UIManager引用
        uiManager = UIManager.Instance;
        if (uiManager == null)
        {
            Debug.LogError("EndRoomPortal: 无法找到UIManager实例！");
        }
        
        // 初始化状态UI
        if (statusText != null)
        {
            statusText.gameObject.SetActive(false); // 初始隐藏
        }
        
        if (statusPanel != null)
        {
            statusPanel.gameObject.SetActive(false); // 初始隐藏
        }
        
        // 初始化Canvas设置
        InitializeCanvas();
        
        Debug.Log("EndRoomPortal初始化完成");
    }
    
    private void Start()
    {
        // 延迟查找相机，确保玩家已经生成
        StartCoroutine(DelayedCameraSetup());
    }
    
    /// <summary>
    /// 延迟相机设置，等待玩家生成
    /// </summary>
    private IEnumerator DelayedCameraSetup()
    {
        // 等待1秒，让玩家有时间生成
        yield return new WaitForSeconds(1f);
        
        // 重新尝试分配相机
        if (uiCanvas != null && uiCanvas.renderMode == RenderMode.WorldSpace)
        {
            FindAndAssignCamera();
        }
    }
    
    /// <summary>
    /// 初始化Canvas设置
    /// </summary>
    private void InitializeCanvas()
    {
        if (uiCanvas == null)
        {
            // 尝试自动找到Canvas组件
            uiCanvas = GetComponentInChildren<Canvas>();
        }
        
        if (uiCanvas != null && uiCanvas.renderMode == RenderMode.WorldSpace)
        {
            // 尝试找到相机并分配
            FindAndAssignCamera();
        }
    }
    
    /// <summary>
    /// 查找并分配相机到WorldSpace Canvas
    /// </summary>
    private void FindAndAssignCamera()
    {
        Camera foundCamera = null;
        
        // 优先查找本地玩家的相机
        if (GameManager.Instance != null)
        {
            foreach (var player in GameManager.Instance.activePlayers)
            {
                if (player != null && IsLocalPlayer(player))
                {
                    Camera playerCamera = player.GetComponentInChildren<Camera>();
                    if (playerCamera != null)
                    {
                        foundCamera = playerCamera;
                        break;
                    }
                }
            }
        }
        
        // 如果没找到玩家相机，使用主相机
        if (foundCamera == null)
        {
            foundCamera = Camera.main;
        }
        
        // 如果还是没找到，查找场景中的第一个相机
        if (foundCamera == null)
        {
            foundCamera = FindObjectOfType<Camera>();
        }
        
        // 分配相机到Canvas
        if (foundCamera != null)
        {
            currentCamera = foundCamera;
            uiCanvas.worldCamera = foundCamera;
            Debug.Log($"EndRoomPortal: 为WorldSpace Canvas分配相机 {foundCamera.name}");
        }
        else
        {
            Debug.LogWarning("EndRoomPortal: 未找到可用相机，WorldSpace Canvas可能无法正常接收点击事件");
        }
    }
    
    /// <summary>
    /// 更新相机分配（当玩家生成时调用）
    /// </summary>
    private void UpdateCameraAssignment()
    {
        if (uiCanvas != null && uiCanvas.renderMode == RenderMode.WorldSpace)
        {
            // 如果当前没有相机或相机已被销毁，重新查找
            if (currentCamera == null || uiCanvas.worldCamera == null)
            {
                FindAndAssignCamera();
            }
        }
    }
    
    // 使用事件驱动的UI更新
    
    /// <summary>
    /// 玩家进入触发区域
    /// </summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggered) return;
        
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null)
        {
            Debug.Log($"玩家 {player.playerID} 进入EndRoom传送门区域");
            
            // 更新相机分配（确保WorldSpace Canvas能正常工作）
            UpdateCameraAssignment();
            
            // 添加玩家到范围内列表
            if (!playersInRange.Contains(player.playerID))
            {
                playersInRange.Add(player.playerID);
                
                // 通知其他客户端此玩家进入范围
                if (GameManager.Instance != null && GameManager.Instance.isMultiplayer)
                {
                    if (isPhotonViewValid)
                    {
                        photonView.RPC("PlayerEnteredRange", RpcTarget.Others, player.playerID);
                    }
                    else
                    {
                        Debug.LogWarning("EndRoomPortal: PhotonView未正确初始化，多人同步可能不正常");
                    }
                }
                
                UpdateUIVisibility();
            }
        }
    }
    
    /// <summary>
    /// 玩家离开触发区域
    /// </summary>
    private void OnTriggerExit2D(Collider2D other)
    {
        if (hasTriggered) return;
        
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null)
        {
            Debug.Log($"玩家 {player.playerID} 离开EndRoom传送门区域");
            
            // 从范围内列表移除玩家
            if (playersInRange.Contains(player.playerID))
            {
                playersInRange.Remove(player.playerID);
                
                // 通知其他客户端此玩家离开范围
                if (GameManager.Instance != null && GameManager.Instance.isMultiplayer)
                {
                    if (isPhotonViewValid)
                    {
                        photonView.RPC("PlayerLeftRange", RpcTarget.Others, player.playerID);
                    }
                    else
                    {
                        Debug.LogWarning("EndRoomPortal: PhotonView未正确初始化，多人同步可能不正常");
                    }
                }
                
                UpdateUIVisibility();
            }
        }
    }
    
    /// <summary>
    /// RPC：玩家进入范围
    /// </summary>
    [PunRPC]
    private void PlayerEnteredRange(int playerID)
    {
        if (!playersInRange.Contains(playerID))
        {
            playersInRange.Add(playerID);
            UpdateUIVisibility();
            Debug.Log($"收到RPC：玩家 {playerID} 进入范围");
        }
    }
    
    /// <summary>
    /// RPC：玩家离开范围
    /// </summary>
    [PunRPC]
    private void PlayerLeftRange(int playerID)
    {
        if (playersInRange.Contains(playerID))
        {
            playersInRange.Remove(playerID);
            UpdateUIVisibility();
            Debug.Log($"收到RPC：玩家 {playerID} 离开范围");
        }
    }
    
    /// <summary>
    /// 更新UI可见性
    /// </summary>
    private void UpdateUIVisibility()
    {
        if (hasTriggered) return;
        
        bool shouldShowPortalUI = ShouldShowPortalUI();
        bool shouldShowStatusText = playersInRange.Count > 0; // 只要有玩家在范围内就显示文本
        
        // 更新传送门状态UI可见性
        if (shouldShowStatusText != isStatusUIVisible)
        {
            isStatusUIVisible = shouldShowStatusText;
            Debug.Log($"传送门状态UI可见性更新: {shouldShowStatusText}");
        }
        
        // 更新文本和面板显示
        if (statusText != null)
        {
            statusText.gameObject.SetActive(shouldShowStatusText);
            if (shouldShowStatusText)
            {
                UpdateStatusText();
            }
        }
        
        if (statusPanel != null)
        {
            statusPanel.gameObject.SetActive(shouldShowStatusText);
        }
        
        // 通知UIManager更新下一关按钮状态
        NotifyUIManagerPortalStatus(shouldShowPortalUI);
    }
    
    /// <summary>
    /// 通知UIManager传送门状态变化
    /// </summary>
    private void NotifyUIManagerPortalStatus(bool canProceed)
    {
        if (uiManager == null) return;
        
        // 设置外部传送门按钮的可交互性和显示状态
        uiManager.SetEndPortalButtonState(canProceed, this);
    }
    
    /// <summary>
    /// 判断是否应该显示传送门功能UI
    /// 多人模式：只有房主且所有玩家都在触发器内时才显示
    /// 单人模式：只要玩家在触发器内就显示
    /// </summary>
    private bool ShouldShowPortalUI()
    {
        if (GameManager.Instance == null) return false;
        
        if (GameManager.Instance.isMultiplayer)
        {
            // 多人模式下必须满足两个条件：
            // 1. 当前客户端是房主
            // 2. 所有活跃玩家都在触发器范围内
            
            if (!PhotonNetwork.IsMasterClient)
            {
                // 非房主永远不能显示操作按钮
                return false;
            }
            
            // 获取所有活跃玩家数量
            int totalActivePlayers = GameManager.Instance.activePlayers.Count;
            int playersInRangeCount = playersInRange.Count;
            
            // 必须所有玩家都在范围内才能显示按钮（requireAllPlayersInRange强制为true的逻辑）
            bool allPlayersInRange = totalActivePlayers > 0 && playersInRangeCount >= totalActivePlayers;
            
            Debug.Log($"[传送门] 房主检查通过, 玩家数量检查: {playersInRangeCount}/{totalActivePlayers}, 结果: {allPlayersInRange}");
            
            return allPlayersInRange;
        }
        else
        {
            // 单人模式：只要有玩家在范围内就可以操作
            return playersInRange.Count > 0;
        }
    }
    
    /// <summary>
    /// 更新状态文本内容
    /// </summary>
    private void UpdateStatusText()
    {
        if (statusText == null || GameManager.Instance == null) return;
        
        string textToShow = "";
        
        if (GameManager.Instance.isMultiplayer)
        {
            int totalActivePlayers = GameManager.Instance.activePlayers.Count;
            int playersInRangeCount = playersInRange.Count;
            
            // 检查是否为房主
            if (!PhotonNetwork.IsMasterClient)
            {
                // 非房主：显示等待房主的提示，同时显示玩家进度
                textToShow = $"{waitingForMasterText}\n({playersInRangeCount}/{totalActivePlayers} 玩家已到达)";
            }
            else
            {
                // 房主：检查是否所有玩家都已到达
                if (playersInRangeCount >= totalActivePlayers && totalActivePlayers > 0)
                {
                    // 所有玩家都在范围内，房主可以操作传送门
                    textToShow = readyToNextLevelText;
                }
                else
                {
                    // 还有玩家未到达，显示等待提示
                    textToShow = $"{waitingForPlayersText}\n({playersInRangeCount}/{totalActivePlayers} 玩家已到达)";
                }
            }
        }
        else
        {
            // 单人模式
            textToShow = singlePlayerText;
        }
        
        statusText.text = textToShow;
    }
    
    /// <summary>
    /// 检查是否为本地玩家
    /// </summary>
    private bool IsLocalPlayer(PlayerController player)
    {
        // 多人模式检查PhotonView
        if (GameManager.Instance != null && GameManager.Instance.isMultiplayer)
        {
            PhotonView playerPhotonView = player.GetComponent<PhotonView>();
            return playerPhotonView != null && playerPhotonView.IsMine;
        }
        
        // 单人模式直接返回true
        return true;
    }
    
    // UI方法已移除，直接使用GameManager的胜利状态来触发UIManager的ShowVictory
    
    /// <summary>
    /// 触发下一关选择面板显示（由UIManager的按钮调用）
    /// </summary>
    public void TriggerNextLevel()
    {
        if (hasTriggered) return;
        
        hasTriggered = true;
        
        Debug.Log("EndRoom传送门被激活，显示下一关选择面板");
        
        // 隐藏传送门状态UI
        HideStatusUI();
        
        // 检查权限
        if (GameManager.Instance != null)
        {
            // 多人模式权限检查
            if (GameManager.Instance.isMultiplayer && masterClientOnly && !PhotonNetwork.IsMasterClient)
            {
                Debug.LogWarning("只有主机可以显示下一关选择面板");
                hasTriggered = false;
                UpdateUIVisibility();
                return;
            }
            
            // 设置胜利状态，触发UIManager显示victoryPanel（下一关选择面板）
            if (GameManager.Instance.isMultiplayer)
            {
                GameManager.Instance.photonView.RPC("SetGameState", RpcTarget.All, (int)GameManager.GameState.Victory);
            }
            else
            {
                GameManager.Instance.SetGameState(GameManager.GameState.Victory);
            }
            
            Debug.Log("下一关选择面板已显示，玩家可以选择进入下一关或退出游戏");
        }
        else
        {
            Debug.LogError("GameManager实例未找到");
            hasTriggered = false;
            UpdateUIVisibility();
        }
    }
    
    /// <summary>
    /// 隐藏状态UI元素
    /// </summary>
    private void HideStatusUI()
    {
        if (statusText != null)
            statusText.gameObject.SetActive(false);
        
        if (statusPanel != null)
            statusPanel.gameObject.SetActive(false);
            
        isStatusUIVisible = false;
    }
    
    /// <summary>
    /// 强制重置状态（调试用）
    /// </summary>
    [ContextMenu("重置传送门状态")]
    public void ResetPortalState()
    {
        hasTriggered = false;
        playersInRange.Clear();
        isStatusUIVisible = false;
        
        HideStatusUI();
        
        // 通知UIManager重置按钮状态
        if (uiManager != null)
        {
            uiManager.SetEndPortalButtonState(false, null);
        }
        
        Debug.Log("EndRoom传送门状态已重置");
    }
    
    /// <summary>
    /// 手动刷新相机分配（调试用）
    /// </summary>
    [ContextMenu("刷新相机分配")]
    public void RefreshCameraAssignment()
    {
        if (uiCanvas != null && uiCanvas.renderMode == RenderMode.WorldSpace)
        {
            FindAndAssignCamera();
        }
        else
        {
            Debug.LogWarning("Canvas未设置为WorldSpace模式或Canvas引用为空");
        }
    }
    
    /// <summary>
    /// 强制重新评估UI可见性（用于房主权限变化时的状态同步）
    /// </summary>
    public void ForceUpdateUIVisibility()
    {
        Debug.Log("[传送门] 外部触发UI状态重新评估");
        UpdateUIVisibility();
    }
} 