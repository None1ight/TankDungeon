using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 房间门管理器 - 统一管理房间的门，协调 RoomDoorConfiguration 和 DungeonRoom 之间的交互
/// </summary>
public class RoomDoorManager : MonoBehaviourPun
{
    [Header("门配置")]
    public RoomDoorConfiguration[] doors;
    
    [Header("自动查找")]
    public bool autoFindDoors = true;
    
    [Header("门存在配置")]
    public bool hasUpDoor = true;
    public bool hasDownDoor = true;
    public bool hasLeftDoor = true;
    public bool hasRightDoor = true;
    
    [Header("创建设置")]
    public bool createDefaultDoorsIfMissing = true;
    public bool autoSetupDoors = false;
    
    private void Awake()
    {
        if (autoFindDoors)
        {
            FindAllDoors();
        }
    }
    
    /// <summary>
    /// 查找所有门
    /// </summary>
    public void FindAllDoors()
    {
        // 查找子对象中的所有门配置
        doors = GetComponentsInChildren<RoomDoorConfiguration>();
        Debug.Log($"找到 {doors.Length} 个门配置");
    }
    
    /// <summary>
    /// 锁定所有门
    /// </summary>
    public void LockAllDoors()
    {
        if (doors == null || doors.Length == 0)
        {
            Debug.LogWarning("没有找到门配置");
            return;
        }
        
        foreach (var door in doors)
        {
            if (door != null)
            {
                door.LockDoor();
            }
        }
        
        Debug.Log("所有门已锁定");
    }
    
    /// <summary>
    /// 解锁所有门
    /// </summary>
    public void UnlockAllDoors()
    {
        if (doors == null || doors.Length == 0)
        {
            Debug.LogWarning("没有找到门配置");
            return;
        }
        
        foreach (var door in doors)
        {
            if (door != null)
            {
                door.UnlockDoor();
            }
        }
        
        Debug.Log("所有门已解锁");
    }
    
    /// <summary>
    /// 打开所有门
    /// </summary>
    public void OpenAllDoors()
    {
        if (doors == null || doors.Length == 0)
        {
            Debug.LogWarning("没有找到门配置");
            return;
        }
        
        foreach (var door in doors)
        {
            if (door != null)
            {
                door.OpenDoor();
            }
        }
        
        Debug.Log("所有门已打开");
    }
    
    /// <summary>
    /// 关闭所有门
    /// </summary>
    public void CloseAllDoors()
    {
        if (doors == null || doors.Length == 0)
        {
            Debug.LogWarning("没有找到门配置");
            return;
        }
        
        foreach (var door in doors)
        {
            if (door != null)
            {
                door.CloseDoor();
            }
        }
        
        Debug.Log("所有门已关闭");
    }
    
    /// <summary>
    /// 获取指定方向的门
    /// </summary>
    public RoomDoorConfiguration GetDoor(DoorDirection direction)
    {
        if (doors == null || doors.Length == 0)
        {
            return null;
        }
        
        foreach (var door in doors)
        {
            switch (direction)
            {
                case DoorDirection.Up:
                    if (door.hasUpDoor) return door;
                    break;
                case DoorDirection.Down:
                    if (door.hasDownDoor) return door;
                    break;
                case DoorDirection.Left:
                    if (door.hasLeftDoor) return door;
                    break;
                case DoorDirection.Right:
                    if (door.hasRightDoor) return door;
                    break;
            }
        }
        
        return null;
    }
    
    /// <summary>
    /// 设置指定方向门的状态
    /// </summary>
    public void SetDoorState(DoorDirection direction, DoorState state)
    {
        RoomDoorConfiguration door = GetDoor(direction);
        if (door != null)
        {
            door.SetDoorState(state);
        }
    }
    
    /// <summary>
    /// 刷新所有门状态和设置
    /// </summary>
    public void RefreshDoors()
    {
        if (autoFindDoors)
        {
            FindAllDoors();
        }
        
        // 应用门存在配置到找到的门
        foreach (var door in doors)
        {
            if (door != null)
            {
                // 应用门设置
                door.hasUpDoor = hasUpDoor;
                door.hasDownDoor = hasDownDoor;
                door.hasLeftDoor = hasLeftDoor;
                door.hasRightDoor = hasRightDoor;
                
                // 更新门对象
                door.UpdateDoorObjects();
            }
        }
        
        Debug.Log("门配置已刷新");
    }
    
    private void Start()
    {
        if (autoSetupDoors)
        {
            RefreshDoors();
        }
    }
} 