using System.Collections.Generic;
using UnityEngine;

public class InputController : MonoBehaviour
{
    public static InputController Instance;

    [Header("统一输入映射")]
    public UnifiedInputMap unifiedInputMap = new UnifiedInputMap();

    [Header("全局控制")]
    public KeyCode pauseKey = KeyCode.Escape;
    public KeyCode showControlsKey = KeyCode.F1;
    public KeyCode chatKey = KeyCode.T;
    public KeyCode scoreBoardKey = KeyCode.Tab;

    [System.Serializable]
    public class UnifiedInputMap
    {
        [Header("玩家设置")]
        public int playerID = 0;
        public string playerName = "网络玩家";

        [Header("移动控制")]
        public KeyCode moveUp = KeyCode.W;
        public KeyCode moveDown = KeyCode.S;
        public KeyCode moveLeft = KeyCode.A;
        public KeyCode moveRight = KeyCode.D;

        [Header("瞄准和射击")]
        public bool useMouseAiming = true;
        public bool useMouseFiring = true;
        public KeyCode fireKey = KeyCode.Space;

        [Header("其他控制")]
        public KeyCode interact = KeyCode.E;
        public KeyCode sprint = KeyCode.LeftShift;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void SetupPlayerController(PlayerController player)
    {
        if (player == null) return;

        // 设置玩家的按键绑定
        player.SetKeyBindings(
            unifiedInputMap.moveUp,
            unifiedInputMap.moveDown,
            unifiedInputMap.moveLeft,
            unifiedInputMap.moveRight,
            unifiedInputMap.fireKey
        );

        // 设置瞄准模式
        player.SetMouseAiming(unifiedInputMap.useMouseAiming);
    }

    public Vector2 GetPlayerMoveInput(int playerID)
    {
        Vector2 moveInput = Vector2.zero;

        if (Input.GetKey(unifiedInputMap.moveUp))
            moveInput.y += 1f;
        if (Input.GetKey(unifiedInputMap.moveDown))
            moveInput.y -= 1f;
        if (Input.GetKey(unifiedInputMap.moveLeft))
            moveInput.x -= 1f;
        if (Input.GetKey(unifiedInputMap.moveRight))
            moveInput.x += 1f;

        // 标准化输入向量
        if (moveInput.magnitude > 1f)
        {
            moveInput = moveInput.normalized;
        }

        return moveInput;
    }

    public Vector2 GetAimDirection(Vector3 turretPosition, Camera camera)
    {
        if (!unifiedInputMap.useMouseAiming || camera == null)
            return Vector2.right;

        Vector3 mouseWorldPos = camera.ScreenToWorldPoint(Input.mousePosition);
        mouseWorldPos.z = 0f;

        Vector2 direction = (mouseWorldPos - turretPosition).normalized;
        return direction;
    }

    public bool IsPlayerFirePressed(int playerID)
    {
        if (unifiedInputMap.useMouseFiring)
        {
            return Input.GetMouseButton(0) || Input.GetKey(unifiedInputMap.fireKey);
        }
        else
        {
            return Input.GetKey(unifiedInputMap.fireKey);
        }
    }

    public bool IsInteractPressed()
    {
        return Input.GetKeyDown(unifiedInputMap.interact);
    }

    public bool IsSprintPressed()
    {
        return Input.GetKey(unifiedInputMap.sprint);
    }

    public bool IsPausePressed()
    {
        return Input.GetKeyDown(pauseKey);
    }

    public bool IsShowControlsPressed()
    {
        return Input.GetKeyDown(showControlsKey);
    }

    public bool IsChatPressed()
    {
        return Input.GetKeyDown(chatKey);
    }

    public bool IsScoreBoardPressed()
    {
        return Input.GetKey(scoreBoardKey);
    }

    public string GetControlsInfoText()
    {
        return $"网络联机游戏控制说明:\n\n" +
               $"移动控制:\n" +
               $"  {unifiedInputMap.moveUp} - 向前移动\n" +
               $"  {unifiedInputMap.moveDown} - 向后移动\n" +
               $"  {unifiedInputMap.moveLeft} - 向左移动\n" +
               $"  {unifiedInputMap.moveRight} - 向右移动\n\n" +
               $"战斗控制:\n" +
               $"  鼠标移动 - 瞄准炮塔\n" +
               $"  鼠标左键 - 射击\n" +
               $"  {unifiedInputMap.fireKey} - 备用射击\n\n" +
               $"其他控制:\n" +
               $"  {unifiedInputMap.interact} - 交互\n" +
               $"  {unifiedInputMap.sprint} - 冲刺\n" +
               $"  {pauseKey} - 暂停菜单\n" +
               $"  {showControlsKey} - 显示控制说明\n" +
               $"  {chatKey} - 聊天\n" +
               $"  {scoreBoardKey} - 计分板\n\n";
    }
} 