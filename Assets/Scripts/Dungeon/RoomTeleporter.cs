using UnityEngine;
using System.Collections;

public class RoomTeleporter : MonoBehaviour
{
    private DungeonGenerator.RoomConnection connection;
    private bool isFromRoom;
    private DungeonGenerator dungeonGenerator;
    private bool canTeleport = true;
    private float teleportCooldown = 1f;
    
    public void Initialize(DungeonGenerator.RoomConnection roomConnection, bool fromRoom, DungeonGenerator generator)
    {
        connection = roomConnection;
        isFromRoom = fromRoom;
        dungeonGenerator = generator;
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player") && canTeleport)
        {
            StartCoroutine(TeleportPlayer(other.gameObject));
        }
    }
    
    private IEnumerator TeleportPlayer(GameObject player)
    {
        canTeleport = false;
        
        // 确定目标房间和传送点
        int targetRoomID = isFromRoom ? connection.toRoomID : connection.fromRoomID;
        Transform targetSpawnPoint = isFromRoom ? connection.toSpawnPoint : connection.fromSpawnPoint;
        
        if (targetSpawnPoint == null)
        {
            Debug.LogError("目标传送点为空！");
            yield break;
        }
        
        // 播放传送音效
        AudioManager.Instance?.PlaySound("UIClick");
        
        // 禁用玩家控制
        PlayerController playerController = player.GetComponent<PlayerController>();
        if (playerController != null)
        {
            playerController.enabled = false;
        }
        
        // 淡出效果
        UIManager.Instance?.FadeOut(0.3f);
        yield return new WaitForSeconds(0.3f);
        
        // 传送玩家
        player.transform.position = targetSpawnPoint.position;
        
        // 切换摄像头
        dungeonGenerator.SwitchToRoom(targetRoomID);
        
        // 等待摄像头切换
        yield return new WaitForSeconds(dungeonGenerator.cameraTransitionTime);
        
        // 淡入效果
        UIManager.Instance?.FadeIn(0.3f);
        yield return new WaitForSeconds(0.3f);
        
        // 重新启用玩家控制
        if (playerController != null)
        {
            playerController.enabled = true;
        }
        
        Debug.Log($"玩家传送到房间 {targetRoomID}");
        
        // 重置传送冷却
        yield return new WaitForSeconds(teleportCooldown);
        canTeleport = true;
    }
} 