using UnityEngine;
using System.Collections.Generic;
using Unity.Cinemachine;

public class DungeonCameraManager
{
    private float cameraTransitionTime;
    
    public void Initialize(float transitionTime)
    {
        cameraTransitionTime = transitionTime;
    }
    
    public void SetupCameras(Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms)
    {
        DungeonLayoutGenerator.DungeonRoom startRoom = FindStartRoom(rooms);
        
        // 设置所有摄像头
        foreach (var room in rooms.Values)
        {
            SetupRoomCamera(room);
        }
        
        // 激活起始房间摄像头
        if (startRoom?.roomInstance != null)
        {
            var startCamera = GetRoomCamera(startRoom.roomInstance);
            if (startCamera != null)
            {
                ForceActivateCamera(startCamera);
                // Debug.Log($"起始房间摄像头已激活: 房间{startRoom.roomID}");
            }
        }
    }
    
    private DungeonLayoutGenerator.DungeonRoom FindStartRoom(Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms)
    {
        foreach (var room in rooms.Values)
        {
            if (room.type == DungeonLayoutGenerator.RoomType.Start)
            {
                return room;
            }
        }
        return null;
    }
    
    private void SetupRoomCamera(DungeonLayoutGenerator.DungeonRoom room)
    {
        if (room.roomInstance == null) return;
        
        CinemachineVirtualCamera roomCamera = GetRoomCamera(room.roomInstance);
        
        if (roomCamera != null)
        {
            // 设置摄像头为固定位置模式
            SetupFixedCamera(roomCamera, room.worldPosition);
            
            // 设置优先级：起始房间高优先级，其他房间低优先级并禁用，避免多房间虚拟摄像机在 Cinemachine 6.6 下抢占起始视野
            bool isStartRoom = (room.type == DungeonLayoutGenerator.RoomType.Start);
            roomCamera.Priority = isStartRoom ? 10 : 0;
            roomCamera.enabled = isStartRoom;
            if (isStartRoom)
            {
                roomCamera.Prioritize();
            }
        }
        else
        {
            Debug.LogError($"房间 {room.roomID} 没有找到摄像头！请确保房间预制体包含CinemachineVirtualCamera组件");
        }
    }
    
    private CinemachineVirtualCamera GetRoomCamera(GameObject roomInstance)
    {
        return roomInstance.GetComponentInChildren<CinemachineVirtualCamera>();
    }
    
    private void SetupFixedCamera(CinemachineVirtualCamera camera, Vector3 roomPosition)
    {
        // 设置摄像头位置为房间中心
        camera.transform.position = roomPosition + Vector3.back * 10f;
        
        // 移除Follow和LookAt，使摄像头不跟随任何目标
        camera.Follow = null;
        camera.LookAt = null;
        
        // 获取Body组件并设置为固定位置
        var body = camera.GetCinemachineComponent<CinemachineFramingTransposer>();
        if (body != null)
        {
            body.m_XDamping = 0f;
            body.m_YDamping = 0f;
            body.m_ZDamping = 0f;
            body.m_TrackedObjectOffset = Vector3.zero;
        }
        
        // 确保摄像头使用正交投影（2D游戏）
        camera.m_Lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
        // camera.m_Lens.OrthographicSize = 8f;
    }
    
    private void ForceActivateCamera(CinemachineVirtualCamera camera)
    {
        // 确保摄像头启用且优先级最高
        camera.enabled = true;
        camera.Priority = 10;
        camera.Prioritize();
        
        // 立即更新摄像头状态
        var brain = Camera.main?.GetComponent<CinemachineBrain>();
        if (brain != null)
        {
            brain.enabled = false;
            brain.enabled = true;
        }
    }
    
    public void SwitchToRoom(int roomID, Camera playerCamera, Dictionary<int, DungeonLayoutGenerator.DungeonRoom> rooms)
    {
        if (playerCamera == null) return;

        DungeonLayoutGenerator.DungeonRoom targetRoom = rooms.ContainsKey(roomID) ? rooms[roomID] : null;
        if (targetRoom == null) return;
        
        // 先降低并禁用所有虚拟摄像头，避免非目标房间抢占镜头
        foreach (var room in rooms.Values)
        {
            var vcam = GetRoomCamera(room.roomInstance);
            if (vcam != null)
            {
                vcam.Priority = 0;
                vcam.enabled = false;
            }
        }
        
        // 激活目标房间的摄像头
        var targetVcam = GetRoomCamera(targetRoom.roomInstance);
        if (targetVcam != null)
        {
            targetVcam.enabled = true;
            targetVcam.Priority = 10;
            targetVcam.Prioritize();

            // 强制指定玩家的brain更新
            var brain = playerCamera.GetComponent<CinemachineBrain>();
            if (brain != null)
            {
                brain.enabled = false;
                brain.enabled = true;
            }
        }
    }
} 