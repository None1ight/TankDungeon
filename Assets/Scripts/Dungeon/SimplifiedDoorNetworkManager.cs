using UnityEngine;
using Photon.Pun;
using System.Collections.Generic;

/// <summary>
/// 简化的门网络管理器 - 处理门状态的网络同步
/// </summary>
public class SimplifiedDoorNetworkManager : MonoBehaviourPun, IPunObservable
{
    public static SimplifiedDoorNetworkManager Instance { get; private set; }
    
    private Dictionary<int, RoomDoorConfiguration> roomDoors = new Dictionary<int, RoomDoorConfiguration>();
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Debug.Log("门网络管理器已初始化");
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    public void RegisterRoomDoor(int roomID, RoomDoorConfiguration doorConfig)
    {
        if (doorConfig == null) return;
        
        roomDoors[roomID] = doorConfig;
        Debug.Log($"注册房间门: RoomID={roomID}");
    }
    
    public void UnregisterRoomDoor(int roomID)
    {
        if (roomDoors.ContainsKey(roomID))
        {
            roomDoors.Remove(roomID);
        }
    }
    
    public bool IsRoomRegistered(int roomID)
    {
        return roomDoors.ContainsKey(roomID);
    }
    
    public void SetRoomDoorState(int roomID, DoorState state)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        
        Debug.Log($"设置房间 {roomID} 门状态: {state}");
        
        if (roomDoors.ContainsKey(roomID))
        {
            ExecuteLocalDoorStateChange(roomID, state);
        }
        
        // 网络同步
        photonView.RPC("OnRoomDoorStateChanged", RpcTarget.Others, roomID, (int)state);
    }
    
    private void ExecuteLocalDoorStateChange(int roomID, DoorState state)
    {
        if (roomDoors.ContainsKey(roomID))
        {
            roomDoors[roomID].SetDoorStateLocal(state);
        }
    }
    
    [PunRPC]
    void OnRoomDoorStateChanged(int roomID, int stateInt)
    {
        DoorState state = (DoorState)stateInt;
        Debug.Log($"收到网络门状态变更: 房间{roomID} -> {state}");
        
        ExecuteLocalDoorStateChange(roomID, state);
    }
    
    // 便捷方法
    public void LockRoomDoors(int roomID) => SetRoomDoorState(roomID, DoorState.Locked);
    public void UnlockRoomDoors(int roomID) => SetRoomDoorState(roomID, DoorState.Open);
    public void OpenRoomDoors(int roomID) => SetRoomDoorState(roomID, DoorState.Open);
    public void CloseRoomDoors(int roomID) => SetRoomDoorState(roomID, DoorState.Closed);
    
    public DoorState GetRoomDoorState(int roomID)
    {
        return roomDoors.ContainsKey(roomID) ? roomDoors[roomID].currentState : DoorState.Open;
    }
    
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        // 基本的网络序列化，可以根据需要扩展
    }
    
    // 调试功能
    [ContextMenu("调试门网络管理器")]
    public void DebugDoorNetworkManager()
    {
        Debug.Log($"已注册房间数量: {roomDoors.Count}");
        foreach (var kvp in roomDoors)
        {
            Debug.Log($"房间 {kvp.Key}: {kvp.Value.name} - 状态: {kvp.Value.currentState}");
        }
    }
} 