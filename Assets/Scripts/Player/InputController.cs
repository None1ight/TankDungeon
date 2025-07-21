using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 输入控制器 - 网络联机游戏统一控制方案
/// 所有玩家使用相同的控制：WASD移动 + 鼠标瞄准 + 鼠标左键射击
/// </summary>
public class InputController : MonoBehaviour
{
    [System.Serializable]
    public class PlayerInputMap
    {
        [Header("玩家信息")]
        public int playerID = 1;
        public string playerName = "Player 1";
        
        [Header("统一控制方案")]
        [Space]
        [Header("移动控制 - WASD")]
        public KeyCode moveUp = KeyCode.W;
        public KeyCode moveDown = KeyCode.S;
        public KeyCode moveLeft = KeyCode.A;
        public KeyCode moveRight = KeyCode.D;
        
        [Header("射击控制 - 鼠标")]
        public bool useMouseAiming = true;
        public bool useMouseFiring = true;
        
        [Header("备用射击键")]
        public KeyCode fireKey = KeyCode.Space;
        
        [Header("其他控制")]
        public KeyCode interact = KeyCode.E;
        public KeyCode sprint = KeyCode.LeftShift;
        
        // 获取移动输入 - 统一使用WASD
        public Vector2 GetMoveInput()
        {
            Vector2 input = Vector2.zero;
            
            if (Input.GetKey(KeyCode.W)) input.y += 1f;
            if (Input.GetKey(KeyCode.S)) input.y -= 1f;
            if (Input.GetKey(KeyCode.A)) input.x -= 1f;
            if (Input.GetKey(KeyCode.D)) input.x += 1f;
            
            // 标准化向量，防止斜向移动过快
            if (input.magnitude > 1f)
                input = input.normalized;
                
            return input;
        }
        
        // 检查射击输入 - 统一使用鼠标左键
        public bool IsFirePressed()
        {
            if (useMouseFiring && Input.GetMouseButton(0))
                return true;
                
            // 备用射击键
            return Input.GetKey(fireKey);
        }
        
        // 检查射击按下（单次）
        public bool IsFireDown()
        {
            if (useMouseFiring && Input.GetMouseButtonDown(0))
                return true;
                
            // 备用射击键
            return Input.GetKeyDown(fireKey);
        }
        
        // 检查冲刺输入
        public bool IsSprintPressed()
        {
            return Input.GetKey(sprint);
        }
        
        // 检查交互输入
        public bool IsInteractPressed()
        {
            return Input.GetKeyDown(interact);
        }
    }
    
    [Header("网络联机统一控制配置")]
    [Space]
    [Header("所有玩家使用相同控制方案：")]
    [Header("移动: WASD")]
    [Header("瞄准: 鼠标移动")]
    [Header("射击: 鼠标左键")]
    [Header("交互: E键")]
    [Header("冲刺: 左Shift")]
    public PlayerInputMap unifiedInputMap = new PlayerInputMap();
    
    [Header("全局控制")]
    public KeyCode pauseKey = KeyCode.Escape;
    public KeyCode showControlsKey = KeyCode.F1;
    public KeyCode chatKey = KeyCode.T;
    public KeyCode scoreBoardKey = KeyCode.Tab;
    
    // 静态实例
    public static InputController Instance { get; private set; }
    
    private void Awake()
    {
        // 单例模式
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeUnifiedControls();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void InitializeUnifiedControls()
    {
        // 初始化统一控制方案
        unifiedInputMap = new PlayerInputMap
        {
            playerID = 0, // 所有玩家使用相同配置
            playerName = "网络玩家",
            moveUp = KeyCode.W,
            moveDown = KeyCode.S,
            moveLeft = KeyCode.A,
            moveRight = KeyCode.D,
            fireKey = KeyCode.Space,
            useMouseAiming = true,
            useMouseFiring = true,
            interact = KeyCode.E,
            sprint = KeyCode.LeftShift
        };
        
        Debug.Log("初始化网络联机统一控制方案：WASD移动 + 鼠标瞄准射击");
    }
    
    private void Update()
    {
        // 处理全局输入
        HandleGlobalInput();
    }
    
    private void HandleGlobalInput()
    {
        // 暂停键
        if (Input.GetKeyDown(pauseKey))
        {
            HandlePauseInput();
        }
        
        // 显示控制说明
        if (Input.GetKeyDown(showControlsKey))
        {
            HandleShowControlsInput();
        }
        
        // 聊天键
        if (Input.GetKeyDown(chatKey))
        {
            HandleChatInput();
        }
        
        // 计分板
        if (Input.GetKey(scoreBoardKey))
        {
            HandleScoreBoardInput(true);
        }
        else if (Input.GetKeyUp(scoreBoardKey))
        {
            HandleScoreBoardInput(false);
        }
    }
    
    private void HandlePauseInput()
    {
        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.currentGameState == GameManager.GameState.Playing)
            {
                UIManager.Instance?.ShowPauseMenu();
            }
            else if (GameManager.Instance.currentGameState == GameManager.GameState.Paused)
            {
                UIManager.Instance?.HidePauseMenu();
            }
        }
    }
    
    private void HandleShowControlsInput()
    {
        UIManager.Instance?.ToggleControls();
    }
    
    private void HandleChatInput()
    {
        // 打开聊天界面（如果有的话）
        Debug.Log("打开聊天界面");
    }
    
    private void HandleScoreBoardInput(bool show)
    {
        // 显示/隐藏计分板
        if (UIManager.Instance != null)
        {
            // 这里可以添加计分板显示逻辑
            Debug.Log($"计分板显示: {show}");
        }
    }
    
    // 获取指定玩家的输入映射（所有玩家使用相同配置）
    public PlayerInputMap GetPlayerInputMap(int playerID)
    {
        // 所有玩家使用统一的输入映射
        return unifiedInputMap;
    }
    
    // 设置玩家控制器的输入映射（统一配置）
    public void SetupPlayerController(PlayerController player)
    {
        if (player == null) return;
        
        // 所有玩家使用相同的控制方案
        player.SetKeyBindings(
            KeyCode.W,      // 上
            KeyCode.S,      // 下
            KeyCode.A,      // 左
            KeyCode.D,      // 右
            KeyCode.Space   // 射击（备用）
        );
        
        // 启用鼠标瞄准和射击
        player.SetMouseAiming(true);
        player.SetAutoFire(false); // 关闭自动射击，使用手动射击
        
        Debug.Log($"为玩家 {player.playerID} 设置统一控制方案：WASD移动 + 鼠标瞄准射击");
    }
    
    // 获取玩家移动输入（统一WASD）
    public Vector2 GetPlayerMoveInput(int playerID)
    {
        return unifiedInputMap.GetMoveInput();
    }
    
    // 检查玩家射击输入（统一鼠标左键）
    public bool IsPlayerFirePressed(int playerID)
    {
        return unifiedInputMap.IsFirePressed();
    }
    
    // 检查玩家射击按下（统一鼠标左键）
    public bool IsPlayerFireDown(int playerID)
    {
        return unifiedInputMap.IsFireDown();
    }
    
    // 检查冲刺输入
    public bool IsPlayerSprintPressed(int playerID)
    {
        return unifiedInputMap.IsSprintPressed();
    }
    
    // 检查交互输入
    public bool IsPlayerInteractPressed(int playerID)
    {
        return unifiedInputMap.IsInteractPressed();
    }
    
    // 获取鼠标世界坐标（用于瞄准）
    public Vector2 GetMouseWorldPosition(Camera camera = null)
    {
        if (camera == null)
            camera = Camera.main;
            
        if (camera == null)
            return Vector2.zero;
            
        Vector3 mousePos = camera.ScreenToWorldPoint(Input.mousePosition);
        return new Vector2(mousePos.x, mousePos.y);
    }
    
    // 计算瞄准方向（鼠标瞄准）
    public Vector2 GetAimDirection(Vector3 fromPosition, Camera camera = null)
    {
        Vector2 mouseWorldPos = GetMouseWorldPosition(camera);
        return (mouseWorldPos - (Vector2)fromPosition).normalized;
    }
    
    // 检查鼠标是否在游戏区域内
    public bool IsMouseInGameArea()
    {
        Vector3 mousePos = Input.mousePosition;
        return mousePos.x >= 0 && mousePos.x <= Screen.width && 
               mousePos.y >= 0 && mousePos.y <= Screen.height;
    }
    
    // 获取控制说明文本（网络联机版本）
    public string GetControlsInfoText()
    {
        return "网络联机游戏控制说明:\n\n" +
               "移动控制:\n" +
               "  W - 向前移动\n" +
               "  S - 向后移动\n" +
               "  A - 向左移动\n" +
               "  D - 向右移动\n\n" +
               "战斗控制:\n" +
               "  鼠标移动 - 瞄准炮塔\n" +
               "  鼠标左键 - 射击\n" +
               "  空格键 - 备用射击\n\n" +
               "其他控制:\n" +
               "  E - 交互\n" +
               "  左Shift - 冲刺\n" +
               "  ESC - 暂停菜单\n" +
               "  F1 - 显示/隐藏控制说明\n" +
               "  T - 聊天\n" +
               "  Tab - 计分板\n\n" +
               "注意：所有玩家使用相同的控制方案";
    }
    
    // 获取简化的控制提示（游戏中显示）
    public string GetControlHints()
    {
        return "WASD: 移动 | 鼠标: 瞄准 | 鼠标左键: 射击 | E: 交互 | ESC: 暂停";
    }
    
    // 检查是否有任何移动输入
    public bool HasAnyMovementInput()
    {
        return Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S) || 
               Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D);
    }
    
    // 检查是否有任何输入（用于空闲检测）
    public bool HasAnyInput()
    {
        return HasAnyMovementInput() || 
               Input.GetMouseButton(0) || Input.GetKey(KeyCode.Space) ||
               Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.LeftShift);
    }
} 