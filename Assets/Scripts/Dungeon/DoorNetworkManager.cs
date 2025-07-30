using UnityEngine;
using Photon.Pun;
using System.Collections.Generic;

/// <summary>
/// 门网络管理器 - 处理所有门状态的网络同步
/// </summary>
public class DoorNetworkManager : MonoBehaviourPun, IPunObservable
{
    public static DoorNetworkManager Instance { get; private set; }
    
    // 存储所有房间的门配置
    private Dictionary<int, RoomDoorConfiguration> roomDoors = new Dictionary<int, RoomDoorConfiguration>();
    
    private void Awake()
    {
        Debug.Log("DoorNetworkManager Awake 开始执行");
        
        try
        {
            // 单例模式
            if (Instance == null)
            {
                Instance = this;
                
                // 确保这是根对象才使用DontDestroyOnLoad
                if (transform.parent == null)
                {
                    DontDestroyOnLoad(gameObject);
                    Debug.Log("门网络管理器已初始化并设置为DontDestroyOnLoad");
                }
                else
                {
                    // 如果有父对象，先移除父子关系再设置DontDestroyOnLoad
                    transform.SetParent(null);
                    DontDestroyOnLoad(gameObject);
                    Debug.Log("门网络管理器已从父对象分离并设置为DontDestroyOnLoad");
                }
            }
            else
            {
                Debug.Log("门网络管理器实例已存在，销毁当前对象");
                Destroy(gameObject);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"DoorNetworkManager Awake 方法异常: {e.Message}");
            Debug.LogError($"异常堆栈: {e.StackTrace}");
        }
        
        Debug.Log("DoorNetworkManager Awake 执行完成");
    }
    
    /// <summary>
    /// 注册房间门配置
    /// </summary>
    public void RegisterRoomDoor(int roomID, RoomDoorConfiguration doorConfig)
    {
        if (doorConfig == null)
        {
            Debug.LogError($"尝试注册空的门配置到房间 {roomID}");
            return;
        }
        
        if (roomDoors.ContainsKey(roomID))
        {
            Debug.LogWarning($"房间 {roomID} 的门配置已存在，将被覆盖。旧配置: {roomDoors[roomID]?.gameObject.name}, 新配置: {doorConfig.gameObject.name}");
        }
        
        roomDoors[roomID] = doorConfig;
        Debug.Log($"✅ 成功注册房间门: RoomID={roomID}, DoorConfig={doorConfig.gameObject.name}, 总注册数量={roomDoors.Count}");
    }
    
    /// <summary>
    /// 注销房间门配置
    /// </summary>
    public void UnregisterRoomDoor(int roomID)
    {
        if (roomDoors.ContainsKey(roomID))
        {
            roomDoors.Remove(roomID);
            Debug.Log($"注销房间门: RoomID={roomID}");
        }
    }
    
    /// <summary>
    /// 检查房间是否已注册
    /// </summary>
    public bool IsRoomRegistered(int roomID)
    {
        return roomDoors.ContainsKey(roomID);
    }
    
    /// <summary>
    /// 设置房间门状态（网络同步）
    /// </summary>
    public void SetRoomDoorState(int roomID, DoorState state)
    {
        Debug.Log($"   请求设置房间 {roomID} 门状态: {state}"+
        $"   主机状态: {PhotonNetwork.IsMasterClient}"+
        $"   PhotonView: ViewID={photonView?.ViewID}, IsMine={photonView?.IsMine}");
        
        // 检查PhotonView是否存在
        if (photonView == null)
        {
            Debug.LogError("DoorNetworkManager 的 PhotonView 为空！检查组件配置...");
            
            PhotonView pv = GetComponent<PhotonView>();
            if (pv == null)
            {
                Debug.LogError("无法获取 PhotonView 组件，执行本地门状态更改");
                ExecuteLocalDoorStateChange(roomID, state);
                return;
            }
            else
            {
                Debug.LogError("PhotonView 组件存在但 photonView 属性为空，可能是初始化问题");
                ExecuteLocalDoorStateChange(roomID, state);
                return;
            }
        }
        
        // 只有主机可以发送门状态RPC
        if (PhotonNetwork.IsMasterClient)
        {
            Debug.Log($"主机发送门状态RPC: RoomID={roomID}, State={state}");
            
            try
            {
                photonView.RPC("OnRoomDoorStateChanged", RpcTarget.All, roomID, (int)state);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"发送门状态RPC失败: {e.Message}，执行本地更改");
                ExecuteLocalDoorStateChange(roomID, state);
            }
        }
        else
        {
            Debug.LogWarning("只有主机可以更改门状态，请求被忽略");
        }
    }
    
    /// <summary>
    /// 执行本地门状态更改（当网络不可用时）
    /// </summary>
    private void ExecuteLocalDoorStateChange(int roomID, DoorState state)
    {
        if (roomDoors.ContainsKey(roomID))
        {
            RoomDoorConfiguration doorConfig = roomDoors[roomID];
            if (doorConfig != null)
            {
                Debug.Log($"执行本地门状态更改: RoomID={roomID}, State={state}");
                doorConfig.SetDoorStateLocal(state);
            }
            else
            {
                Debug.LogError($"房间 {roomID} 的门配置为空");
            }
        }
        else
        {
            Debug.LogError($"房间 {roomID} 未注册到门网络管理器");
        }
    }
    
    /// <summary>
    /// 接收门状态变更的RPC
    /// </summary>
    [PunRPC]
    void OnRoomDoorStateChanged(int roomID, int stateInt)
    {
        DoorState state = (DoorState)stateInt;
        Debug.Log($"接收到门状态变更RPC: RoomID={roomID}, State={state}");
        
        if (roomDoors.ContainsKey(roomID))
        {
            RoomDoorConfiguration doorConfig = roomDoors[roomID];
            if (doorConfig != null)
            {
                // 直接设置状态，不通过网络
                doorConfig.SetDoorStateLocal(state);
                Debug.Log($"房间 {roomID} 门状态已更新: {state}");
            }
            else
            {
                Debug.LogError($"房间 {roomID} 的门配置组件为空");
            }
        }
        else
        {
            Debug.LogWarning($"❌ 未找到房间 {roomID} 的门配置。当前已注册房间: [{string.Join(", ", roomDoors.Keys)}], 总数量: {roomDoors.Count}");
        }
    }
    
    /// <summary>
    /// 锁定指定房间的门
    /// </summary>
    public void LockRoomDoors(int roomID)
    {
        SetRoomDoorState(roomID, DoorState.Locked);
    }
    
    /// <summary>
    /// 解锁指定房间的门
    /// </summary>
    public void UnlockRoomDoors(int roomID)
    {
        SetRoomDoorState(roomID, DoorState.Open);
    }
    
    /// <summary>
    /// 打开指定房间的门
    /// </summary>
    public void OpenRoomDoors(int roomID)
    {
        SetRoomDoorState(roomID, DoorState.Open);
    }
    
    /// <summary>
    /// 关闭指定房间的门
    /// </summary>
    public void CloseRoomDoors(int roomID)
    {
        SetRoomDoorState(roomID, DoorState.Closed);
    }
    
    /// <summary>
    /// 获取房间门状态
    /// </summary>
    public DoorState GetRoomDoorState(int roomID)
    {
        if (roomDoors.ContainsKey(roomID) && roomDoors[roomID] != null)
        {
            return roomDoors[roomID].currentState;
        }
        return DoorState.Open; // 默认开启
    }
    
    /// <summary>
    /// IPunObservable 实现（暂时不需要持续同步）
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        // 暂时不需要持续同步，只使用RPC
    }
    
    #region 调试方法
    
    /// <summary>
    /// 调试门网络管理器状态
    /// </summary>
    [ContextMenu("调试门网络管理器")]
    public void DebugDoorNetworkManager()
    {
        Debug.Log("=== 门网络管理器调试 ==="+
        $"是否为主机: {PhotonNetwork.IsMasterClient}"+
        $"PhotonView: ViewID={photonView?.ViewID}, IsMine={photonView?.IsMine}"+
        $"已注册房间数量: {roomDoors.Count}");
        
        foreach (var kvp in roomDoors)
        {
            int roomID = kvp.Key;
            RoomDoorConfiguration config = kvp.Value;
            Debug.Log($"  房间 {roomID}: 门状态={config?.currentState}, 组件={config?.name}");
        }
        
        Debug.Log("=== 调试完成 ===");
    }
    
    /// <summary>
    /// 测试门状态同步
    /// </summary>
    [ContextMenu("测试门状态同步")]
    public void TestDoorSync()
    {
        Debug.Log("=== 开始门状态同步测试 ===");
        
        // 先检查组件状态
        CheckDoorNetworkManagerStatus();
        
        if (roomDoors.Count > 0)
        {
            int firstRoomID = 0;
            foreach (var roomID in roomDoors.Keys)
            {
                firstRoomID = roomID;
                break;
            }
            
            Debug.Log($"测试锁定房间 {firstRoomID} 的门");
            
            try
            {
                LockRoomDoors(firstRoomID);
                Debug.Log("门状态同步测试完成");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"门状态同步测试失败: {e.Message}");
                Debug.LogError($"异常堆栈: {e.StackTrace}");
            }
        }
        else
        {
            Debug.LogWarning("没有注册的房间门可供测试");
        }
        
        Debug.Log("=== 门状态同步测试结束 ===");
    }
    
    /// <summary>
    /// 检查门网络管理器状态
    /// </summary>
    private void CheckDoorNetworkManagerStatus()
    {
        Debug.Log("=== 门网络管理器状态检查 ==="+
        $"实例状态: {(Instance != null ? "存在" : "不存在")}"+
        $"GameObject: {gameObject?.name ?? "null"}"+
        $"PhotonView: {(photonView != null ? $"存在 (ViewID={photonView.ViewID})" : "不存在")}"+
        $"PhotonView组件: {(GetComponent<PhotonView>() != null ? "存在" : "不存在")}"+
        $"网络连接状态: {PhotonNetwork.IsConnected}"+
        $"是否为主机: {PhotonNetwork.IsMasterClient}"+
        $"已注册房间数量: {roomDoors.Count}");
        
        if (roomDoors.Count > 0)
        {
            Debug.Log("已注册的房间:");
            foreach (var kvp in roomDoors)
            {
                Debug.Log($"  房间ID {kvp.Key}: {(kvp.Value != null ? kvp.Value.gameObject.name : "null")}");
            }
        }
        
        Debug.Log("=== 状态检查完成 ===");
    }
    
    /// <summary>
    /// 列出所有已注册的房间（调试用）
    /// </summary>
    [ContextMenu("列出所有已注册房间")]
    public void ListAllRegisteredRooms()
    {
        Debug.Log("=== 所有已注册房间列表 ===");
        Debug.Log($"总房间数量: {roomDoors.Count}");
        
        if (roomDoors.Count == 0)
        {
            Debug.LogWarning("没有已注册的房间！");
        }
        else
        {
            foreach (var kvp in roomDoors)
            {
                var doorConfig = kvp.Value;
                string roomInfo = doorConfig != null ? 
                    $"房间ID {kvp.Key}: {doorConfig.gameObject.name} (状态: {doorConfig.currentState})" : 
                    $"房间ID {kvp.Key}: null配置";
                Debug.Log($"  ✅ {roomInfo}");
            }
        }
        
        Debug.Log("========================");
    }
    
    #endregion
} 