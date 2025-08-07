using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;

/// <summary>
/// EndRoom传送门交互物 - 显示下一关选择面板
/// 
/// 功能说明：
/// - 玩家进入范围时显示UI按钮和状态文本
/// - 多人模式下需要所有玩家都在范围内才显示按钮
/// - 多人模式下只有房主可以看到和点击按钮
/// - 非房主会看到"等待房主操作传送门..."的提示
/// - 点击按钮显示victoryPanel（包含nextLevelButton和winQuitButton）
/// - victoryPanel中的nextLevelButton也只有房主可以操作
/// 
/// 预制体设置：
/// 1. 添加BoxCollider2D/CircleCollider2D，勾选Is Trigger
/// 2. 添加PhotonView组件（多人模式必需）
///    - 确保ViewID不为0（保存预制体时自动分配）
///    - 添加需要同步的RPC方法到Observed Components列表
/// 3. 创建UI Canvas（建议WorldSpace模式放在预制体内）
///    - 设置RenderMode为World Space
///    - 添加GraphicRaycaster组件（接收点击事件必需）
///    └── StatusPanel (背景Image)
///        ├── StatusText (状态提示文本)
///        └── Button (显示下一关选择面板按钮)
/// 4. 配置nextLevelUIButton、statusText、statusPanel和uiCanvas引用
/// 5. 预制体路径：Resources/Prefabs/Objects/EndRoomPortal.prefab
/// 
/// 重要提醒：
/// - 预制体必须保存在Resources文件夹中才能被网络实例化
/// - PhotonView的ViewID必须有效（非0）才能正常发送RPC
/// - WorldSpace Canvas需要相机才能接收点击事件，脚本会自动分配
/// - 确保Canvas有GraphicRaycaster组件
/// - 多人模式下严格限制房主权限，确保游戏流程控制
/// 
/// UI设置建议：
/// - WorldSpace模式：UI在世界坐标中，方便预制体管理（推荐）
/// - ScreenSpace模式：UI在屏幕空间，需要单独管理引用
/// </summary>
public class EndRoomPortal : MonoBehaviourPun
{
    [Header("UI配置")]
    [Tooltip("进入下一关的按钮UI")]
    public Button nextLevelUIButton;
    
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
    public string readyToNextLevelText = "所有玩家已就位，点击按钮进入下一关！";
    
    [Tooltip("单人模式的提示文本")]
    public string singlePlayerText = "点击按钮进入下一关！";
    
    [Tooltip("非房主等待提示文本")]
    public string waitingForMasterText = "等待房主操作传送门...";
    
    private bool hasTriggered = false;
    private HashSet<int> playersInRange = new HashSet<int>(); // 记录在范围内的玩家ID
    private bool isUIVisible = false;
    private bool isPhotonViewValid = false; // PhotonView是否有效
    private Camera currentCamera; // 当前使用的相机
    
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
        
        // 初始化UI按钮
        if (nextLevelUIButton != null)
        {
            nextLevelUIButton.onClick.AddListener(TriggerNextLevel);
            nextLevelUIButton.gameObject.SetActive(false); // 初始隐藏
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
        
        bool shouldShowButton = ShouldShowUI();
        bool shouldShowText = playersInRange.Count > 0; // 只要有玩家在范围内就显示文本
        
        // 更新按钮可见性
        if (nextLevelUIButton != null && shouldShowButton != isUIVisible)
        {
            isUIVisible = shouldShowButton;
            nextLevelUIButton.gameObject.SetActive(shouldShowButton);
            Debug.Log($"UI按钮可见性更新: {shouldShowButton}");
        }
        
        // 更新文本和面板显示
        if (statusText != null)
        {
            statusText.gameObject.SetActive(shouldShowText);
            if (shouldShowText)
            {
                UpdateStatusText();
            }
        }
        
        if (statusPanel != null)
        {
            statusPanel.gameObject.SetActive(shouldShowText);
        }
    }
    
    /// <summary>
    /// 判断是否应该显示UI
    /// </summary>
    private bool ShouldShowUI()
    {
        if (GameManager.Instance == null) return false;
        
        // 多人模式下只有房主可以看到按钮
        if (GameManager.Instance.isMultiplayer)
        {
            // 非房主不显示按钮
            if (!PhotonNetwork.IsMasterClient) return false;
            
            if (!requireAllPlayersInRange)
            {
                // 如果不需要所有玩家在范围内，只要有玩家在范围内就显示
                return playersInRange.Count > 0;
            }
            else
            {
                // 需要所有活跃玩家都在范围内
                int totalActivePlayers = GameManager.Instance.activePlayers.Count;
                return totalActivePlayers > 0 && playersInRange.Count >= totalActivePlayers;
            }
        }
        else
        {
            // 单人模式：只要有玩家在范围内就显示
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
            // 检查是否为房主
            if (!PhotonNetwork.IsMasterClient)
            {
                // 非房主显示等待房主的提示
                textToShow = waitingForMasterText;
            }
            else if (requireAllPlayersInRange)
            {
                int totalActivePlayers = GameManager.Instance.activePlayers.Count;
                int playersInRangeCount = playersInRange.Count;
                
                if (playersInRangeCount >= totalActivePlayers && totalActivePlayers > 0)
                {
                    // 所有玩家都在范围内，房主可以操作
                    textToShow = readyToNextLevelText;
                }
                else
                {
                    // 等待其他玩家
                    textToShow = $"{waitingForPlayersText} ({playersInRangeCount}/{totalActivePlayers})";
                }
            }
            else
            {
                // 不需要所有玩家都在范围内，房主可以操作
                textToShow = readyToNextLevelText;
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
    /// 触发下一关选择面板显示
    /// </summary>
    public void TriggerNextLevel()
    {
        if (hasTriggered) return;
        
        hasTriggered = true;
        
        Debug.Log("EndRoom传送门被激活，显示下一关选择面板");
        
        // 隐藏传送门UI
        HideAllUI();
        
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
    /// 隐藏所有UI元素
    /// </summary>
    private void HideAllUI()
    {
        if (nextLevelUIButton != null)
            nextLevelUIButton.gameObject.SetActive(false);
        
        if (statusText != null)
            statusText.gameObject.SetActive(false);
        
        if (statusPanel != null)
            statusPanel.gameObject.SetActive(false);
    }
    
    /// <summary>
    /// 强制重置状态（调试用）
    /// </summary>
    [ContextMenu("重置传送门状态")]
    public void ResetPortalState()
    {
        hasTriggered = false;
        playersInRange.Clear();
        isUIVisible = false;
        
        if (nextLevelUIButton != null)
        {
            nextLevelUIButton.gameObject.SetActive(false);
        }
        
        if (statusText != null)
        {
            statusText.gameObject.SetActive(false);
        }
        
        if (statusPanel != null)
        {
            statusPanel.gameObject.SetActive(false);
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
} 