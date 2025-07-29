using UnityEngine;
using System;
using Photon.Pun;

/// <summary>
/// 房间门配置 - 统一管理房间内所有门的配置、状态和行为
/// </summary>
public class RoomDoorConfiguration : MonoBehaviourPun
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

    [Header("门状态控制")]
    public DoorState currentState = DoorState.Open;
    public bool startLocked = false;
    
    [Header("视觉效果")]
    public GameObject openVisual;
    public GameObject closedVisual;
    public GameObject lockedVisual;
    
    [Header("音效")]
    public AudioClip openSound;
    public AudioClip closeSound;
    public AudioClip lockSound;
    
    private AudioSource audioSource;
    
    private void Awake()
    {
        // 如果没有设置房间中心，使用自身位置
        if (roomCenter == null)
        {
            roomCenter = transform;
        }
        
        // 获取或添加音频源
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1.0f; // 3D音效
        }
    }

    private void Start()
    {
        // 根据门配置激活/禁用门对象
        UpdateDoorObjects();
        
        // 自动查找传送点
        FindSpawnPoints();
        
        // 设置初始门状态
        if (startLocked)
        {
            SetDoorState(DoorState.Locked);
        }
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
        
        // 同时更新视觉效果
        UpdateDoorVisuals();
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
        if (upDoorSpawn == null && hasUpDoor)
        {
            GameObject spawn = new GameObject("UpSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.up * 2f;
            upDoorSpawn = spawn.transform;
        }
        
        if (downDoorSpawn == null && hasDownDoor)
        {
            GameObject spawn = new GameObject("DownSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.down * 2f;
            downDoorSpawn = spawn.transform;
        }
        
        if (leftDoorSpawn == null && hasLeftDoor)
        {
            GameObject spawn = new GameObject("LeftSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.left * 2f;
            leftDoorSpawn = spawn.transform;
        }
        
        if (rightDoorSpawn == null && hasRightDoor)
        {
            GameObject spawn = new GameObject("RightSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.right * 2f;
            rightDoorSpawn = spawn.transform;
        }
    }

    #region 门状态控制

    /// <summary>
    /// 设置门状态
    /// </summary>
    [PunRPC]
    public void SetDoorState(DoorState state)
    {
        currentState = state;
        UpdateDoorVisuals();
        PlaySoundForState(state);
        Debug.Log($"门状态设置为: {state}");
    }
    
    /// <summary>
    /// 锁定所有门
    /// </summary>
    public void LockAllDoors()
    {
        if (photonView != null && photonView.IsMine)
        {
            photonView.RPC("SetDoorState", RpcTarget.All, DoorState.Locked);
        }
        else
        {
            SetDoorState(DoorState.Locked);
        }
    }
    
    /// <summary>
    /// 解锁所有门
    /// </summary>
    public void UnlockAllDoors()
    {
        if (photonView != null && photonView.IsMine)
        {
            photonView.RPC("SetDoorState", RpcTarget.All, DoorState.Open);
        }
        else
        {
            SetDoorState(DoorState.Open);
        }
    }
    
    /// <summary>
    /// 打开所有门
    /// </summary>
    public void OpenAllDoors()
    {
        if (photonView != null && photonView.IsMine)
        {
            photonView.RPC("SetDoorState", RpcTarget.All, DoorState.Open);
        }
        else
        {
            SetDoorState(DoorState.Open);
        }
    }
    
    /// <summary>
    /// 关闭所有门
    /// </summary>
    public void CloseAllDoors()
    {
        if (photonView != null && photonView.IsMine)
        {
            photonView.RPC("SetDoorState", RpcTarget.All, DoorState.Closed);
        }
        else
        {
            SetDoorState(DoorState.Closed);
        }
    }

    // 保持兼容性的单独方法
    public void LockDoor() => LockAllDoors();
    public void UnlockDoor() => UnlockAllDoors();
    public void OpenDoor() => OpenAllDoors();
    public void CloseDoor() => CloseAllDoors();

    #endregion

    #region 视觉和音效

    /// <summary>
    /// 更新门的视觉效果
    /// </summary>
    private void UpdateDoorVisuals()
    {
        // 更新门碰撞器
        UpdateDoorColliders(currentState != DoorState.Open);
        
        // 更新视觉效果
        if (openVisual != null) openVisual.SetActive(currentState == DoorState.Open);
        if (closedVisual != null) closedVisual.SetActive(currentState == DoorState.Closed);
        if (lockedVisual != null) lockedVisual.SetActive(currentState == DoorState.Locked);
    }
    
    /// <summary>
    /// 更新门碰撞器
    /// </summary>
    private void UpdateDoorColliders(bool isBlocking)
    {
        if (upDoor != null && hasUpDoor)
        {
            Collider2D col = upDoor.GetComponent<Collider2D>();
            if (col != null) col.enabled = isBlocking;
        }
        
        if (downDoor != null && hasDownDoor)
        {
            Collider2D col = downDoor.GetComponent<Collider2D>();
            if (col != null) col.enabled = isBlocking;
        }
        
        if (leftDoor != null && hasLeftDoor)
        {
            Collider2D col = leftDoor.GetComponent<Collider2D>();
            if (col != null) col.enabled = isBlocking;
        }
        
        if (rightDoor != null && hasRightDoor)
        {
            Collider2D col = rightDoor.GetComponent<Collider2D>();
            if (col != null) col.enabled = isBlocking;
        }
    }
    
    /// <summary>
    /// 为状态播放音效
    /// </summary>
    private void PlaySoundForState(DoorState state)
    {
        if (audioSource == null) return;
        
        AudioClip clip = null;
        switch (state)
        {
            case DoorState.Open:
                clip = openSound;
                break;
            case DoorState.Closed:
                clip = closeSound;
                break;
            case DoorState.Locked:
                clip = lockSound;
                break;
        }
        
        if (clip != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    #endregion

    #region 传送点获取

    /// <summary>
    /// 获取指定方向的传送点
    /// </summary>
    public Transform GetSpawnPoint(DoorDirection direction)
    {
        switch (direction)
        {
            case DoorDirection.Up:
                return hasUpDoor ? upDoorSpawn : null;
            case DoorDirection.Down:
                return hasDownDoor ? downDoorSpawn : null;
            case DoorDirection.Left:
                return hasLeftDoor ? leftDoorSpawn : null;
            case DoorDirection.Right:
                return hasRightDoor ? rightDoorSpawn : null;
            default:
                return null;
        }
    }

    #endregion

    #region 调试和测试方法

    [ContextMenu("调试门配置")]
    public void DebugDoorConfig()
    {
        Debug.Log($"门配置: 上{hasUpDoor} 下{hasDownDoor} 左{hasLeftDoor} 右{hasRightDoor}");
        Debug.Log($"配置ID: {GetConfigurationID()}");
        Debug.Log($"当前状态: {currentState}");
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
    
    [ContextMenu("测试锁定门")]
    public void TestLockDoor()
    {
        LockAllDoors();
        Debug.Log("已锁定门");
    }
    
    [ContextMenu("测试解锁门")]
    public void TestUnlockDoor()
    {
        UnlockAllDoors();
        Debug.Log("已解锁门");
    }

    #endregion
}

/// <summary>
/// 门状态
/// </summary>
public enum DoorState
{
    Open,       // 开启
    Closed,     // 关闭
    Locked      // 锁定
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