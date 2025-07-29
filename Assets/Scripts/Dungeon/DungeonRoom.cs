using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 地牢房间 - 处理单个房间内的敌人生成和状态管理
/// </summary>
public class DungeonRoom : MonoBehaviourPun
{
    public enum RoomState
    {
        Inactive,   // 未激活
        Waiting,    // 等待玩家进入
        Active,     // 战斗中
        Cleared     // 已清理
    }
    
    [Header("房间设置")]
    public string roomName = "未命名房间";
    public int roomID = 0;
    public RoomState currentState = RoomState.Waiting;
    
    [Header("门和边界")]
    public RoomDoorManager doorManager;   // 引用门管理器
    public Collider2D roomBoundary;
    
    [Header("敌人生成")]
    public EnemySpawner enemySpawner;
    public float spawnDelay = 1.0f;
    public bool lockDoorsOnEnter = true;
    public bool unlockDoorsWhenCleared = true;
    
    [Header("额外选项")]
    public bool isStartRoom = false;    // 是起始房间
    public bool isEndRoom = false;      // 是结束房间
    public bool isBossRoom = false;     // 是Boss房间
    
    private List<GameObject> playersInRoom = new List<GameObject>();
    private bool hasActivated = false;
    
    private void Awake()
    {
        // 初始化敌人生成器
        if (enemySpawner == null)
        {
            enemySpawner = GetComponentInChildren<EnemySpawner>();
        }
        
        // 确保生成器不会自动开始生成
        if (enemySpawner != null)
        {
            enemySpawner.spawnOnStart = false;
        }
        
        // 初始化房间边界
        if (roomBoundary == null)
        {
            roomBoundary = GetComponent<Collider2D>();
            if(!roomBoundary)
                Debug.Log($"{this.gameObject.name}的房间边界为空，colider2d没绑定");
        }
        
        // 初始化门管理器
        if (doorManager == null)
        {
            // 尝试获取门管理器组件
            doorManager = GetComponent<RoomDoorManager>();
        }
        
        // 如果是起始房间，设置为已清理状态
        if (isStartRoom)
        {
            currentState = RoomState.Cleared;
        }
    }
    
    private void Start()
    {
        // 注册房间到地牢管理器
        if (DungeonManager.Instance != null)
        {
            DungeonManager.Instance.RegisterRoom(this);
        }
        
        // 如果是起始房间，确保门是打开的
        if (isStartRoom && doorManager != null)
        {
            doorManager.OpenAllDoors();
        }
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 检测玩家进入房间
        if (other.CompareTag("Player"))
        {
            PlayerEnterRoom(other.gameObject);
        }
    }
    
    private void OnTriggerExit2D(Collider2D other)
    {
        // 检测玩家离开房间
        if (other.CompareTag("Player"))
        {
            PlayerExitRoom(other.gameObject);
        }
    }
    
    /// <summary>
    /// 玩家进入房间处理
    /// </summary>
    public void PlayerEnterRoom(GameObject player)
    {
        if (!playersInRoom.Contains(player))
        {
            playersInRoom.Add(player);
            
            // 如果是主机且房间尚未激活，则开始敌人生成
            if (photonView.IsMine && currentState == RoomState.Waiting && !hasActivated)
            {
                ActivateRoom();
            }
            
            // 通知地牢管理器当前玩家所在房间
            if (DungeonManager.Instance != null)
            {
                DungeonManager.Instance.SetCurrentPlayerRoom(this);
            }
        }
    }
    
    /// <summary>
    /// 玩家离开房间处理
    /// </summary>
    public void PlayerExitRoom(GameObject player)
    {
        if (playersInRoom.Contains(player))
        {
            playersInRoom.Remove(player);
        }
    }
    
    /// <summary>
    /// 激活房间，开始生成敌人
    /// </summary>
    [PunRPC]
    public void ActivateRoom()
    {
        if (currentState != RoomState.Waiting) return;
        
        hasActivated = true;
        currentState = RoomState.Active;
        
        // 锁定所有门
        if (lockDoorsOnEnter && doorManager != null)
        {
            doorManager.LockAllDoors();
        }
        
        // 延迟生成敌人
        StartCoroutine(DelayedEnemySpawn());
        
        Debug.Log($"房间 {roomName} (ID: {roomID}) 已激活，开始生成敌人");
    }
    
    /// <summary>
    /// 延迟生成敌人
    /// </summary>
    private IEnumerator DelayedEnemySpawn()
    {
        yield return new WaitForSeconds(spawnDelay);
        
        if (enemySpawner != null && photonView.IsMine)
        {
            // 确保EnemySpawner有PhotonView
            if (enemySpawner.photonView != null)
            {
                enemySpawner.photonView.RPC("StartSpawning", RpcTarget.All);
            }
            else
            {
                Debug.LogError($"房间 {roomName} 的敌人生成器没有PhotonView组件!");
                enemySpawner.StartSpawning();
            }
        }
    }
    
    /// <summary>
    /// 检查房间是否已清理
    /// </summary>
    public void CheckRoomCleared()
    {
        // 只有主机执行检查
        if (!photonView.IsMine) return;
        
        if (currentState == RoomState.Active && 
            enemySpawner != null && 
            enemySpawner.currentEnemyCount <= 0)
        {
            RoomCleared();
        }
    }
    
    /// <summary>
    /// 房间已清理处理
    /// </summary>
    [PunRPC]
    public void RoomCleared()
    {
        if (currentState == RoomState.Cleared) return;
        
        currentState = RoomState.Cleared;
        
        // 解锁所有门
        if (unlockDoorsWhenCleared && doorManager != null)
        {
            doorManager.UnlockAllDoors();
        }
        
        // 停止敌人生成
        if (enemySpawner != null && photonView.IsMine)
        {
            if (enemySpawner.photonView != null)
            {
                enemySpawner.photonView.RPC("StopSpawning", RpcTarget.All);
            }
            else
            {
                enemySpawner.StopSpawning();
            }
        }
        
        // 通知地牢管理器房间已清理
        if (DungeonManager.Instance != null)
        {
            DungeonManager.Instance.OnRoomCleared(this);
        }
        
        Debug.Log($"房间 {roomName} (ID: {roomID}) 已清理");
    }
    
    /// <summary>
    /// 获取房间内的敌人数量
    /// </summary>
    public int GetEnemyCount()
    {
        return enemySpawner?.currentEnemyCount ?? 0;
    }
    
    /// <summary>
    /// 获取房间内的玩家数量
    /// </summary>
    public int GetPlayerCount()
    {
        return playersInRoom.Count;
    }
}