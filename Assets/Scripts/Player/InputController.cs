using System.Collections.Generic;
using UnityEngine;

public class InputController : MonoBehaviour
{
    public static InputController Instance;

    [Header("输入模式")]
    public InputMode currentInputMode = InputMode.KeyboardMouse;
    public KeyCode switchModeKey = KeyCode.F2;
    
    [Header("键鼠控制")]
    public KeyCode moveUp = KeyCode.W;
    public KeyCode moveDown = KeyCode.S;
    public KeyCode moveLeft = KeyCode.A;
    public KeyCode moveRight = KeyCode.D;
    public KeyCode fireKey = KeyCode.Space;
    public bool useMouseAiming = true;
    public bool useMouseFiring = true;
    
    [Header("摇杆控制")]
    public JoystickProvider moveJoystick;
    public JoystickProvider aimJoystick;
    public float autoFireThreshold = 0.5f;
    
    // 添加炮塔方向记忆
    private Vector2 lastAimDirection = Vector2.right; // 记录最后的瞄准方向
    public float aimDeadZone = 0.1f; // 瞄准死区阈值
    
    [Header("全局控制")]
    public KeyCode pauseKey = KeyCode.Escape;
    public KeyCode showControlsKey = KeyCode.F1;
    
    [Header("鼠标设置")]
    public bool constrainToScreen = true;  // 限制鼠标在屏幕内
    public float aimSensitivity = 1f;      // 瞄准灵敏度

    public enum InputMode
    {
        KeyboardMouse,
        VirtualJoystick
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Debug.Log("InputController 初始化完成");
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void Update()
    {
        if (Input.GetKeyDown(switchModeKey))
        {
            SwitchInputMode();
        }
    }

    public void SwitchInputMode()
    {
        currentInputMode = (currentInputMode == InputMode.KeyboardMouse) ? 
            InputMode.VirtualJoystick : InputMode.KeyboardMouse;
        
        Debug.Log($"输入模式切换为: {GetModeDisplayName()}");
    }
    
    public string GetModeDisplayName()
    {
        return currentInputMode == InputMode.KeyboardMouse ? "键鼠模式" : "摇杆模式";
    }

    public void SetupPlayerController(PlayerController player)
    {
        if (player == null) return;

        player.SetKeyBindings(moveUp, moveDown, moveLeft, moveRight, fireKey);
        player.SetMouseAiming(useMouseAiming);
        
        Debug.Log($"为玩家 {player.playerID} 设置控制映射");
    }

    public Vector2 GetPlayerMoveInput(int playerID)
    {
        switch (currentInputMode)
        {
            case InputMode.KeyboardMouse:
                return GetKeyboardMoveInput();
            case InputMode.VirtualJoystick:
                return GetJoystickMoveInput();
            default:
                return Vector2.zero;
        }
    }

    private Vector2 GetKeyboardMoveInput()
    {
        Vector2 input = Vector2.zero;

        if (Input.GetKey(moveUp)) input.y += 1f;
        if (Input.GetKey(moveDown)) input.y -= 1f;
        if (Input.GetKey(moveLeft)) input.x -= 1f;
        if (Input.GetKey(moveRight)) input.x += 1f;

        return input.magnitude > 1f ? input.normalized : input;
    }

    private Vector2 GetJoystickMoveInput()
    {
        if (moveJoystick == null) return Vector2.zero;
        return moveJoystick.Direction;
    }

    public Vector2 GetAimDirection(Vector3 turretPosition, Camera camera)
    {
        switch (currentInputMode)
        {
            case InputMode.KeyboardMouse:
                return GetMouseAimDirection(turretPosition, camera);
            case InputMode.VirtualJoystick:
                return GetJoystickAimDirection();
            default:
                return Vector2.right;
        }
    }

    private Vector2 GetMouseAimDirection(Vector3 turretPosition, Camera camera)
    {
        if (!useMouseAiming || camera == null) return Vector2.right;

        Vector3 mouseScreenPos = Input.mousePosition;
        
        // 确保鼠标位置在屏幕范围内
        if (constrainToScreen)
        {
            mouseScreenPos.x = Mathf.Clamp(mouseScreenPos.x, 0, Screen.width);
            mouseScreenPos.y = Mathf.Clamp(mouseScreenPos.y, 0, Screen.height);
        }
        
        // 设置正确的Z值用于屏幕到世界坐标转换
        mouseScreenPos.z = camera.WorldToScreenPoint(turretPosition).z;
        
        Vector3 mouseWorldPos = camera.ScreenToWorldPoint(mouseScreenPos);
        Vector3 direction = mouseWorldPos - turretPosition;
        
        // 应用灵敏度
        direction *= aimSensitivity;
        
        return direction.normalized;
    }

    private Vector2 GetJoystickAimDirection()
    {
        if (aimJoystick == null) return lastAimDirection;
        
        Vector2 direction = aimJoystick.Direction;
        
        // 如果摇杆输入超过死区阈值，更新最后的瞄准方向
        if (direction.magnitude > aimDeadZone)
        {
            lastAimDirection = direction.normalized;
        }
        
        // 总是返回最后记录的方向，这样炮塔就不会自动回正
        return lastAimDirection;
    }

    public bool IsPlayerFirePressed(int playerID)
    {
        switch (currentInputMode)
        {
            case InputMode.KeyboardMouse:
                return useMouseFiring ? 
                    (Input.GetMouseButton(0) || Input.GetKey(fireKey)) : 
                    Input.GetKey(fireKey);
            case InputMode.VirtualJoystick:
                return aimJoystick != null && aimJoystick.Direction.magnitude > autoFireThreshold;
            default:
                return false;
        }
    }

    public string GetControlsInfoText()
    {
        switch (currentInputMode)
        {
            case InputMode.KeyboardMouse:
                return $"键鼠控制:\n" +
                       $"WASD - 移动坦克身体\n" +
                       $"鼠标移动 - 控制炮台瞄准\n" +
                       $"鼠标左键/空格 - 射击\n" +
                       $"F3 - 调试信息\n" +
                       $"{switchModeKey} - 切换控制模式";
            case InputMode.VirtualJoystick:
                return $"摇杆控制:\n" +
                       $"左摇杆 - 移动坦克\n" +
                       $"右摇杆 - 瞄准炮台\n" +
                       $"推动右摇杆 - 自动射击\n" +
                       $"炮台会保持最后瞄准方向\n" +
                       $"{switchModeKey} - 切换控制模式";
            default:
                return "未知控制模式";
        }
    }
    
    /// <summary>
    /// 设置当前瞄准方向（用于初始化或重置）
    /// </summary>
    public void SetAimDirection(Vector2 direction)
    {
        if (direction.magnitude > 0.1f)
        {
            lastAimDirection = direction.normalized;
        }
    }
    
    /// <summary>
    /// 重置瞄准方向为默认值（向右）
    /// </summary>
    public void ResetAimDirection()
    {
        lastAimDirection = Vector2.right;
    }
    
    /// <summary>
    /// 获取当前记录的瞄准方向
    /// </summary>
    public Vector2 GetLastAimDirection()
    {
        return lastAimDirection;
    }
} 