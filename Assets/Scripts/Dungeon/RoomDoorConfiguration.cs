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
        
        // 自动查找门对象
        AutoFindDoorObjects();
        
        // 获取或添加音频源
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1.0f; // 3D音效
        }
    }

    /// <summary>
    /// 自动查找门对象
    /// </summary>
    private void AutoFindDoorObjects()
    {
        // 查找DoorHub容器
        Transform doorHub = transform.Find("DoorHub");
        if (doorHub == null)
        {
            Debug.LogWarning($"房间 {gameObject.name} 中未找到 DoorHub 容器");
            return;
        }
        
        // 自动查找门对象（如果尚未手动设置）
        if (upDoor == null)
        {
            Transform foundDoor = doorHub.Find("Updoor") ?? doorHub.Find("UpDoor");
            if (foundDoor != null)
            {
                upDoor = foundDoor.gameObject;
                SetupDoorCollider(upDoor, "上门");
            }
        }
        
        if (downDoor == null)
        {
            Transform foundDoor = doorHub.Find("DownDoor");
            if (foundDoor != null)
            {
                downDoor = foundDoor.gameObject;
                SetupDoorCollider(downDoor, "下门");
            }
        }
        
        if (leftDoor == null)
        {
            Transform foundDoor = doorHub.Find("LeftDoor");
            if (foundDoor != null)
            {
                leftDoor = foundDoor.gameObject;
                SetupDoorCollider(leftDoor, "左门");
            }
        }
        
        if (rightDoor == null)
        {
            Transform foundDoor = doorHub.Find("RightDoor");
            if (foundDoor != null)
            {
                rightDoor = foundDoor.gameObject;
                SetupDoorCollider(rightDoor, "右门");
            }
        }
        
        // 自动查找传送点容器
        Transform spawnHub = transform.Find("DoorSpawnPoints");
        if (spawnHub != null)
        {
            if (upDoorSpawn == null)
                upDoorSpawn = spawnHub.Find("UpDoorSpawn");
            if (downDoorSpawn == null)
                downDoorSpawn = spawnHub.Find("DownDoorSpawn");
            if (leftDoorSpawn == null)
                leftDoorSpawn = spawnHub.Find("LeftDoorSpawn");
            if (rightDoorSpawn == null)
                rightDoorSpawn = spawnHub.Find("RightDoorSpawn");
        }
        
        // Debug.Log($"房间 {gameObject.name} 自动门配置完成: 上{upDoor != null} 下{downDoor != null} 左{leftDoor != null} 右{rightDoor != null}");
    }
    
    /// <summary>
    /// 为门对象设置必要的组件
    /// </summary>
    private void SetupDoorCollider(GameObject door, string doorName)
    {
        if (door == null) return;
        
        // 确保门有Collider2D组件
        Collider2D collider = door.GetComponent<Collider2D>();
        if (collider == null)
        {
            BoxCollider2D boxCollider = door.AddComponent<BoxCollider2D>();
            boxCollider.isTrigger = false; // 门应该是物理障碍
            Debug.Log($"为 {doorName} 添加了 BoxCollider2D 组件");
        }
        else
        {
            // 确保碰撞器不是触发器
            collider.isTrigger = false;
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
        // 首先尝试在DoorSpawnPoints容器中查找
        Transform spawnHub = transform.Find("DoorSpawnPoints");
        if (spawnHub != null)
        {
            if (upDoorSpawn == null)
                upDoorSpawn = spawnHub.Find("UpDoorSpawn");
            if (downDoorSpawn == null)
                downDoorSpawn = spawnHub.Find("DownDoorSpawn");
            if (leftDoorSpawn == null)
                leftDoorSpawn = spawnHub.Find("LeftDoorSpawn");
            if (rightDoorSpawn == null)
                rightDoorSpawn = spawnHub.Find("RightDoorSpawn");
        }
        
        // 如果还是没找到，尝试直接在房间根下查找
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
            spawn.transform.localPosition = Vector3.up * 8f;
            upDoorSpawn = spawn.transform;
        }
        
        if (downDoorSpawn == null && hasDownDoor)
        {
            GameObject spawn = new GameObject("DownSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.down * 8f;
            downDoorSpawn = spawn.transform;
        }
        
        if (leftDoorSpawn == null && hasLeftDoor)
        {
            GameObject spawn = new GameObject("LeftSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.left * 15f;
            leftDoorSpawn = spawn.transform;
        }
        
        if (rightDoorSpawn == null && hasRightDoor)
        {
            GameObject spawn = new GameObject("RightSpawn");
            spawn.transform.SetParent(transform);
            spawn.transform.localPosition = Vector3.right * 15f;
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
        DoorState oldState = currentState;
        currentState = state;
        
        Debug.Log($"门状态变更: {oldState} → {state} (房间: {gameObject.name})"+
        $"   调用者: 主机={PhotonNetwork.IsMasterClient}, ViewID={photonView?.ViewID}");
        
        // 更新门的视觉效果和碰撞器
        UpdateDoorVisuals();
        
        // 播放音效
        PlaySoundForState(state);
        
        // 验证碰撞器状态
        VerifyDoorColliders();
        
        Debug.Log($"门状态更新完成: {state}");
    }
    
    /// <summary>
    /// 本地设置门状态（不进行网络同步）
    /// </summary>
    public void SetDoorStateLocal(DoorState state)
    {
        DoorState oldState = currentState;
        currentState = state;
        
        Debug.Log($"本地门状态变更: {oldState} → {state} (房间: {gameObject.name})");
        
        // 更新门的视觉效果和碰撞器
        UpdateDoorVisuals();
        
        // 播放音效
        PlaySoundForState(state);
        
        // 验证碰撞器状态
        VerifyDoorColliders();
        
        Debug.Log($"本地门状态更新完成: {state}");
    }
    
    /// <summary>
    /// 获取房间ID
    /// </summary>
    private int GetRoomID()
    {
        // 尝试从当前GameObject获取DungeonRoom组件
        DungeonRoom dungeonRoom = GetComponent<DungeonRoom>();
        if (dungeonRoom != null)
        {
            return dungeonRoom.roomID;
        }
        
        // 如果当前对象没有，尝试从父对象获取
        dungeonRoom = GetComponentInParent<DungeonRoom>();
        if (dungeonRoom != null)
        {
            return dungeonRoom.roomID;
        }
        
        Debug.LogWarning($"无法找到房间ID: {gameObject.name}");
        return -1;
    }
    
    /// <summary>
    /// 验证门碰撞器状态
    /// </summary>
    private void VerifyDoorColliders()
    {
        bool shouldBlock = currentState != DoorState.Open;
        
        Debug.Log($"验证门碰撞器状态: 应该阻挡={shouldBlock}");
        
        if (upDoor != null && hasUpDoor)
        {
            Collider2D col = upDoor.GetComponent<Collider2D>();
            // Debug.Log($"   上门碰撞器: 存在={col != null}, 启用={col?.enabled}, 应该启用={shouldBlock}");
        }
        
        if (downDoor != null && hasDownDoor)
        {
            Collider2D col = downDoor.GetComponent<Collider2D>();
            // Debug.Log($"   下门碰撞器: 存在={col != null}, 启用={col?.enabled}, 应该启用={shouldBlock}");
        }
        
        if (leftDoor != null && hasLeftDoor)
        {
            Collider2D col = leftDoor.GetComponent<Collider2D>();
            //Debug.Log($"   左门碰撞器: 存在={col != null}, 启用={col?.enabled}, 应该启用={shouldBlock}");
        }
        
        if (rightDoor != null && hasRightDoor)
        {
            Collider2D col = rightDoor.GetComponent<Collider2D>();
            //Debug.Log($"   右门碰撞器: 存在={col != null}, 启用={col?.enabled}, 应该启用={shouldBlock}");
        }
    }
    
    /// <summary>
    /// 锁定所有门
    /// </summary>
    public void LockAllDoors()
    {
        Debug.Log($"请求锁定门: 房间={gameObject.name}");
        
        // 首先尝试使用门网络管理器，如果不存在则使用本地方法
        if (DoorNetworkManager.Instance != null)
        {
            // 获取房间ID
            int roomID = GetRoomID();
            if (roomID >= 0)
            {
                DoorNetworkManager.Instance.LockRoomDoors(roomID);
            }
            else
            {
                Debug.LogWarning("无法获取房间ID，使用本地锁定门");
                SetDoorStateLocal(DoorState.Locked);
            }
        }
        else
        {
            Debug.Log("门网络管理器不存在，使用本地锁定门");
            SetDoorStateLocal(DoorState.Locked);
        }
    }
    
    /// <summary>
    /// 解锁所有门
    /// </summary>
    public void UnlockAllDoors()
    {
        Debug.Log($"请求解锁门: 房间={gameObject.name}");
        
        // 首先尝试使用门网络管理器，如果不存在则使用本地方法
        if (DoorNetworkManager.Instance != null)
        {
            // 获取房间ID
            int roomID = GetRoomID();
            if (roomID >= 0)
            {
                DoorNetworkManager.Instance.UnlockRoomDoors(roomID);
            }
            else
            {
                Debug.LogWarning("无法获取房间ID，使用本地解锁门");
                SetDoorStateLocal(DoorState.Open);
            }
        }
        else
        {
            Debug.Log("门网络管理器不存在，使用本地解锁门");
            SetDoorStateLocal(DoorState.Open);
        }
    }
    
    /// <summary>
    /// 打开所有门
    /// </summary>
    public void OpenAllDoors()
    {
        Debug.Log($"请求打开门: 房间={gameObject.name}");
        
        // 首先尝试使用门网络管理器，如果不存在则使用本地方法
        if (DoorNetworkManager.Instance != null)
        {
            // 获取房间ID
            int roomID = GetRoomID();
            if (roomID >= 0)
            {
                DoorNetworkManager.Instance.OpenRoomDoors(roomID);
            }
            else
            {
                Debug.LogWarning("无法获取房间ID，使用本地打开门");
                SetDoorStateLocal(DoorState.Open);
            }
        }
        else
        {
            Debug.Log("门网络管理器不存在，使用本地打开门");
            SetDoorStateLocal(DoorState.Open);
        }
    }
    
    /// <summary>
    /// 关闭所有门
    /// </summary>
    public void CloseAllDoors()
    {
        Debug.Log($"请求关闭门: 房间={gameObject.name}");
        
        // 首先尝试使用门网络管理器，如果不存在则使用本地方法
        if (DoorNetworkManager.Instance != null)
        {
            // 获取房间ID
            int roomID = GetRoomID();
            if (roomID >= 0)
            {
                DoorNetworkManager.Instance.CloseRoomDoors(roomID);
            }
            else
            {
                Debug.LogWarning("无法获取房间ID，使用本地关闭门");
                SetDoorStateLocal(DoorState.Closed);
            }
        }
        else
        {
            Debug.Log("门网络管理器不存在，使用本地关闭门");
            SetDoorStateLocal(DoorState.Closed);
        }
    }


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
    
    /// <summary>
    /// 刷新门配置 - Editor上下文菜单
    /// </summary>
    [ContextMenu("刷新门配置")]
    public void RefreshDoorConfiguration()
    {
        AutoFindDoorObjects();
        FindSpawnPoints();
        UpdateDoorObjects();
        Debug.Log($"房间 {gameObject.name} 门配置已刷新");
    }
    
    /// <summary>
    /// 测试门状态 - Editor上下文菜单
    /// </summary>
    [ContextMenu("测试锁定门")]
    public void TestLockDoors()
    {
        LockAllDoors();
    }
    
    [ContextMenu("测试解锁门")]
    public void TestUnlockDoors()
    {
        UnlockAllDoors();
    }
    
    /// <summary>
    /// 测试网络同步
    /// </summary>
    [ContextMenu("测试网络同步")]
    public void TestNetworkSync()
    {
        Debug.Log("=== 测试门网络同步 ===");
        Debug.Log($"PhotonView存在: {photonView != null}");
        if (photonView != null)
        {
            Debug.Log($"ViewID: {photonView.ViewID}");
            Debug.Log($"IsMine: {photonView.IsMine}");
            Debug.Log($"Owner: {photonView.OwnerActorNr}");
        }
        Debug.Log($"是否为主机: {PhotonNetwork.IsMasterClient}");
        Debug.Log($"当前门状态: {currentState}");
        Debug.Log($"房间名称: {gameObject.name}");
        Debug.Log("=== 测试完成 ===");
    }
    
    /// <summary>
    /// 强制同步门状态到所有客户端
    /// </summary>
    [ContextMenu("强制同步门状态")]
    public void ForceSyncDoorState()
    {
        Debug.Log("=== 强制同步门状态 ===");
        
        if (photonView != null)
        {
            Debug.Log($"发送门状态同步RPC: {currentState}");
            photonView.RPC("SetDoorState", RpcTarget.All, currentState);
        }
        else
        {
            Debug.LogError("无法同步：没有PhotonView组件");
        }
    }
    
    /// <summary>
    /// 验证所有门碰撞器
    /// </summary>
    [ContextMenu("验证所有门碰撞器")]
    public void ValidateAllDoorColliders()
    {
        Debug.Log("=== 验证所有门碰撞器 ===");
        VerifyDoorColliders();
        Debug.Log("=== 验证完成 ===");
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