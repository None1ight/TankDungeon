using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 地牢管理器 - 管理所有房间和敌人生成
/// </summary>
public class DungeonManager : MonoBehaviourPun
{
    public static DungeonManager Instance { get; private set; }
    
    [Header("地牢设置")]
    public int maxRooms = 10;
    public int currentLevel = 1;
    public bool generateOnStart = true;
    
    [Header("房间状态")]
    public List<DungeonRoom> allRooms = new List<DungeonRoom>();
    public List<DungeonRoom> clearedRooms = new List<DungeonRoom>();
    public DungeonRoom currentPlayerRoom;
    
    [Header("调试")]
    public bool showDebugInfo = false;
    
    private void Awake()
    {
        // 单例模式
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
    
    private void Start()
    {
        if (generateOnStart && photonView.IsMine)
        {
            GenerateDungeon();
        }
    }
    
    /// <summary>
    /// 生成地牢
    /// </summary>
    [PunRPC]
    public void GenerateDungeon()
    {
        // 这里将调用实际的地牢生成算法
        Debug.Log("生成地牢");
        
        // 注册现有的房间
        FindAndRegisterAllRooms();
    }
    
    /// <summary>
    /// 查找并注册所有房间
    /// </summary>
    private void FindAndRegisterAllRooms()
    {
        DungeonRoom[] rooms = FindObjectsOfType<DungeonRoom>();
        
        allRooms.Clear();
        foreach (DungeonRoom room in rooms)
        {
            RegisterRoom(room);
        }
        
        Debug.Log($"找到并注册了 {allRooms.Count} 个房间");
    }
    
    /// <summary>
    /// 注册房间
    /// </summary>
    public void RegisterRoom(DungeonRoom room)
    {
        if (!allRooms.Contains(room))
        {
            allRooms.Add(room);
            
            // 设置唯一ID
            if (room.roomID == 0)
            {
                room.roomID = allRooms.Count;
            }
        }
    }
    
    /// <summary>
    /// 房间已清理的回调
    /// </summary>
    public void OnRoomCleared(DungeonRoom room)
    {
        if (!clearedRooms.Contains(room))
        {
            clearedRooms.Add(room);
            
            // 检查是否已清理所有房间
            CheckAllRoomsCleared();
        }
    }
    
    /// <summary>
    /// 检查是否清理了所有房间
    /// </summary>
    private void CheckAllRoomsCleared()
    {
        if (clearedRooms.Count >= allRooms.Count)
        {
            OnAllRoomsCleared();
        }
    }
    
    /// <summary>
    /// 所有房间清理完毕处理
    /// </summary>
    private void OnAllRoomsCleared()
    {
        Debug.Log("所有房间已清理！触发下一关或胜利条件");
        
        // 这里可以添加关卡完成的逻辑
    }
    
    /// <summary>
    /// 设置当前玩家所在房间
    /// </summary>
    public void SetCurrentPlayerRoom(DungeonRoom room)
    {
        currentPlayerRoom = room;
    }
    
    /// <summary>
    /// 获取指定ID的房间
    /// </summary>
    public DungeonRoom GetRoomByID(int roomID)
    {
        return allRooms.Find(room => room.roomID == roomID);
    }
} 