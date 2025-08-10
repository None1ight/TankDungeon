using UnityEngine;

/// <summary>
/// 帧率管理器 - 限制游戏帧率以减少性能压力
/// </summary>
public class FrameRateManager : MonoBehaviour
{
    [Header("帧率设置")]
    [Tooltip("目标帧率")]
    public int targetFrameRate = 75;
    
    [Tooltip("垂直同步设置 (0=关闭, 1=每帧同步, 2=每两帧同步)")]
    public int vSyncCount = 0;

    private void Awake()
    {
        // 应用帧率设置
        ApplyFrameRateSettings();
        
        // 确保在场景切换时保持设置
        DontDestroyOnLoad(gameObject);
        
        Debug.Log($"帧率管理器初始化 - 目标帧率: {targetFrameRate}fps, 垂直同步: {vSyncCount}");
    }

    private void ApplyFrameRateSettings()
    {
        // 设置垂直同步
        QualitySettings.vSyncCount = vSyncCount;
        
        // 设置目标帧率
        Application.targetFrameRate = targetFrameRate;
        
        Debug.Log($"帧率设置已应用 - 目标: {targetFrameRate}fps, VSync: {vSyncCount}");
    }

    // 运行时调整帧率的方法
    public void SetTargetFrameRate(int newFrameRate)
    {
        targetFrameRate = newFrameRate;
        Application.targetFrameRate = targetFrameRate;
        Debug.Log($"帧率已调整为: {targetFrameRate}fps");
    }

    // 切换垂直同步
    public void SetVSync(int vSync)
    {
        vSyncCount = Mathf.Clamp(vSync, 0, 2);
        QualitySettings.vSyncCount = vSyncCount;
        Debug.Log($"垂直同步已设置为: {vSyncCount}");
    }

#if UNITY_EDITOR
    // 编辑器下的快捷设置
    [ContextMenu("设置为60fps")]
    private void SetTo60fps() => SetTargetFrameRate(60);
    
    [ContextMenu("设置为75fps")]
    private void SetTo75fps() => SetTargetFrameRate(75);
    
    [ContextMenu("设置为120fps")]
    private void SetTo120fps() => SetTargetFrameRate(120);
    
    [ContextMenu("显示当前帧率")]
    private void ShowCurrentFrameRate()
    {
        Debug.Log($"当前目标帧率: {Application.targetFrameRate}fps, VSync: {QualitySettings.vSyncCount}");
    }
#endif
} 