using UnityEngine;
using System;

// 添加门状态枚举
public enum DoorState
{
    Closed,
    Open,
    Locked,
    Unlocked
}

public class RoomDoorConfiguration : MonoBehaviour
{
    [Header("门设置")]
    public bool hasUpDoor = false;
    public bool hasDownDoor = false;
    public bool hasLeftDoor = false;
    public bool hasRightDoor = false;
    
    [Header("传送点")]
    public Transform upDoorSpawn;
    public Transform downDoorSpawn;
    public Transform leftDoorSpawn;
    public Transform rightDoorSpawn;
    public Transform roomCenter;
    
    [Header("门对象")]
    public GameObject upDoor;
    public GameObject downDoor;
    public GameObject leftDoor;
    public GameObject rightDoor;

    [Header("门状态")]
    public DoorState currentState = DoorState.Closed;
    
    private void Awake()
    {
        // 如果没有设置房间中心，使用自身位置
        if (roomCenter == null)
        {
            roomCenter = transform;
        }
    }

    private void Start()
    {
        // 根据门配置激活/禁用门对象
        UpdateDoorObjects();
        
        // 自动查找传送点
        FindSpawnPoints();
    }

    /// <summary>
    /// 根据配置ID设置门
    /// </summary>
    public void SetFromID(int configID)
    {
        if (configID < 0 || configID > 15)
        {
            Debug.LogWarning($"无效的门配置ID: {configID}，使用默认配置");
            configID = 0;
        }
        
        hasUpDoor = (configID & 1) != 0;     // bit 0 = 1
        hasDownDoor = (configID & 2) != 0;   // bit 1 = 2
        hasLeftDoor = (configID & 4) != 0;   // bit 2 = 4
        hasRightDoor = (configID & 8) != 0;  // bit 3 = 8
        
        Debug.Log($"设置门配置ID {configID}: 上{hasUpDoor} 下{hasDownDoor} 左{hasLeftDoor} 右{hasRightDoor}");
        
        // 更新门对象
        UpdateDoorObjects();
    }

    /// <summary>
    /// 获取配置ID
    /// </summary>
    public int GetConfigurationID()
    {
        int id = 0;
        if (hasUpDoor) id |= 1;      // bit 0 = 1
        if (hasDownDoor) id |= 2;    // bit 1 = 2
        if (hasLeftDoor) id |= 4;    // bit 2 = 4
        if (hasRightDoor) id |= 8;   // bit 3 = 8
        return id;
    }

    /// <summary>
    /// 更新门对象的激活状态
    /// </summary>
    public void UpdateDoorObjects()
    {
        if (upDoor != null) upDoor.SetActive(hasUpDoor);
        if (downDoor != null) downDoor.SetActive(hasDownDoor);
        if (leftDoor != null) leftDoor.SetActive(hasLeftDoor);
        if (rightDoor != null) rightDoor.SetActive(hasRightDoor);
    }

    /// <summary>
    /// 自动查找传送点
    /// </summary>
    private void FindSpawnPoints()
    {
        if (upDoorSpawn == null)
            upDoorSpawn = transform.Find("UpSpawn");
        if (downDoorSpawn == null)
            downDoorSpawn = transform.Find("DownSpawn");
        if (leftDoorSpawn == null)
            leftDoorSpawn = transform.Find("LeftSpawn");
        if (rightDoorSpawn == null)
            rightDoorSpawn = transform.Find("RightSpawn");
        
        // 如果找不到，创建默认位置
        CreateDefaultSpawnPoints();
    }

    /// <summary>
    /// 创建默认传送点
    /// </summary>
    private void CreateDefaultSpawnPoints()
    {
        if (upDoorSpawn == null)
        {
            GameObject spawn = new GameObject("UpSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.up * 2f;
            upDoorSpawn = spawn.transform;
        }
        
        if (downDoorSpawn == null)
        {
            GameObject spawn = new GameObject("DownSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.down * 2f;
            downDoorSpawn = spawn.transform;
        }
        
        if (leftDoorSpawn == null)
        {
            GameObject spawn = new GameObject("LeftSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.left * 2f;
            leftDoorSpawn = spawn.transform;
        }
        
        if (rightDoorSpawn == null)
        {
            GameObject spawn = new GameObject("RightSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.right * 2f;
            rightDoorSpawn = spawn.transform;
        }
    }

    // 锁定门
    public void LockDoor()
    {
        currentState = DoorState.Locked;
        Debug.Log($"门被锁定");
        // 这里可以添加锁定门的视觉效果或动画
        UpdateDoorVisuals();
    }
    
    // 解锁门
    public void UnlockDoor()
    {
        currentState = DoorState.Unlocked;
        Debug.Log($"门被解锁");
        // 这里可以添加解锁门的视觉效果或动画
        UpdateDoorVisuals();
    }
    
    // 打开门
    public void OpenDoor()
    {
        currentState = DoorState.Open;
        Debug.Log($"门被打开");
        // 这里可以添加打开门的视觉效果或动画
        UpdateDoorVisuals();
    }
    
    // 关闭门
    public void CloseDoor()
    {
        currentState = DoorState.Closed;
        Debug.Log($"门被关闭");
        // 这里可以添加关闭门的视觉效果或动画
        UpdateDoorVisuals();
    }
    
    // 设置门状态
    public void SetDoorState(DoorState state)
    {
        currentState = state;
        Debug.Log($"门状态设置为: {state}");
        UpdateDoorVisuals();
    }
    
    // 更新门的视觉效果
    private void UpdateDoorVisuals()
    {
        // 根据门的当前状态更新视觉效果
        // 这里可以添加代码来改变门的颜色、精灵或动画等
    }

    [ContextMenu("调试门配置")]
    public void DebugDoorConfig()
    {
        Debug.Log($"门配置: 上{hasUpDoor} 下{hasDownDoor} 左{hasLeftDoor} 右{hasRightDoor}");
        Debug.Log($"配置ID: {GetConfigurationID()}");
    }

    [ContextMenu("验证所有配置ID")]
    public void ValidateAllConfigIDs()
    {
        Debug.Log("=== 验证配置ID映射表 ===");
        
        string[] configNames = {
            "无门", "仅上门", "仅下门", "上下门", "仅左门", "上左门", "下左门", "上下左门",
            "仅右门", "上右门", "下右门", "上下右门", "左右门", "上左右门", "下左右门", "四门全开"
        };
        
        for (int id = 0; id <= 15; id++)
        {
            SetFromID(id);
            string actual = $"上{hasUpDoor} 下{hasDownDoor} 左{hasLeftDoor} 右{hasRightDoor}";
            Debug.Log($"配置ID {id:X1} ({configNames[id]}): {actual}");
        }
        
        Debug.Log("=== 验证完成 ===");
    }

    [ContextMenu("测试特定配置ID")]
    public void TestSpecificConfigID()
    {
        // 可以在Inspector中修改这个值来测试特定配置
        int testID = 5; // 默认测试配置5 (上左门)
        Debug.Log($"测试配置ID {testID}:");
        SetFromID(testID);
        Debug.Log($"结果: 上{hasUpDoor} 下{hasDownDoor} 左{hasLeftDoor} 右{hasRightDoor}");
        Debug.Log($"重新计算的ID: {GetConfigurationID()}");
    }
}

/// <summary>
/// 门方向
/// </summary>
public enum DoorDirection
{
    Up = 0,
    Down = 1, 
    Left = 2,
    Right = 3
} 