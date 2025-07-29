using UnityEngine;
using System.Collections;
using Photon.Pun;

public class RoomTeleporter : MonoBehaviour
{
    private DungeonGenerator.RoomConnection connection;
    private bool isFromRoom;
    private DungeonGenerator dungeonGenerator;
    private bool canTeleport = true;
    private float teleportCooldown = 2f; // 增加冷却时间
    private bool isTeleporting = false; // 新增：防止重复传送
    
    public void Initialize(DungeonGenerator.RoomConnection roomConnection, bool fromRoom, DungeonGenerator generator)
    {
        connection = roomConnection;
        isFromRoom = fromRoom;
        dungeonGenerator = generator;
    }
    
   private void OnTriggerEnter2D(Collider2D other)
    {
        // 只有带有 "Player" 标签的对象才能触发
        if (!other.CompareTag("Player")) return;

        PhotonView pv = other.GetComponent<PhotonView>();

        // 关键：只有本地玩家才能触发传送和视角切换！
        if (pv != null && pv.IsMine && canTeleport && !isTeleporting)
        {
          Debug.Log($"本地玩家 {other.name} 触发了传送门 {gameObject.name}。");
          StartCoroutine(TeleportPlayer(other.gameObject));
        }
    }
    
    /// <summary>
    /// 传送玩家
    /// </summary>
    /// <param name="player"> 玩家 </param>
    private IEnumerator TeleportPlayer(GameObject player)
    {
        // 防止重复传送
        isTeleporting = true;
        canTeleport = false;
        
        Debug.Log($"开始传送玩家: {player.name}");
        
        // 确定目标房间和传送点
        int targetRoomID = isFromRoom ? connection.toRoomID : connection.fromRoomID;
        Transform targetSpawnPoint = isFromRoom ? connection.toSpawnPoint : connection.fromSpawnPoint;
        
        //Debug.Log($"传送信息: 从房间{connection.fromRoomID} 到房间{targetRoomID}");
        //Debug.Log($"目标传送点: {targetSpawnPoint?.name ?? "null"} 位置: {targetSpawnPoint?.position}");
        
        if (targetSpawnPoint == null)
        {
            Debug.LogError("目标传送点为空！");
            ResetTeleportState();
            yield break;
        }
        
        // 立即禁用所有门触发器，防止重复触发
        DisableAllDoorTriggers();
        
        // 播放传送音效
        AudioManager.Instance?.PlaySound("UIClick");
        
        // 禁用玩家控制
        PlayerController playerController = player.GetComponent<PlayerController>();
        if (playerController != null)
        {
            playerController.enabled = false;
            Debug.Log("玩家控制已禁用");
        }
        
        // 淡出效果
        UIManager.Instance?.FadeOut(0.3f);
        yield return new WaitForSeconds(0.3f);
        
        // 传送玩家
        Vector3 oldPosition = player.transform.position;
        Vector3 newPosition = targetSpawnPoint.position;
        
        player.transform.position = newPosition;
        // Debug.Log($"玩家传送: {oldPosition} -> {newPosition}");
        
        // 切换摄像头
        yield return new WaitForSeconds(0.1f);
        dungeonGenerator.SwitchToRoom(targetRoomID, player.GetComponentInChildren<Camera>());
        
        // 等待摄像头切换
        yield return new WaitForSeconds(dungeonGenerator.cameraTransitionTime);
        
        // 淡入效果
        UIManager.Instance?.FadeIn(0.3f);
        yield return new WaitForSeconds(0.3f);
        
        // 重新启用玩家控制
        if (playerController != null)
        {
            playerController.enabled = true;
            Debug.Log("玩家控制已重新启用");
        }
        
        //Debug.Log($"玩家传送到房间 {targetRoomID} 完成");
        
        // 延迟重新启用门触发器
        yield return new WaitForSeconds(teleportCooldown);
        
        // 重新启用门触发器
        EnableAllDoorTriggers();
        ResetTeleportState();
    }
    
    /// <summary>
    /// 禁用所有门触发器
    /// </summary>
    private void DisableAllDoorTriggers()
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            Collider2D collider = trigger.GetComponent<Collider2D>();
            if (collider != null)
            {
                collider.enabled = false;
                // Debug.Log($"禁用门触发器: {trigger.name}");
            }
        }
    }
    
    /// <summary>
    /// 启用所有门触发器
    /// </summary>
    private void EnableAllDoorTriggers()
    {
        GameObject[] triggers = GameObject.FindGameObjectsWithTag("DoorTrigger");
        foreach (var trigger in triggers)
        {
            Collider2D collider = trigger.GetComponent<Collider2D>();
            if (collider != null)
            {
                collider.enabled = true;
                // Debug.Log($"启用门触发器: {trigger.name}");
            }
        }
    }
    
    /// <summary>
    /// 重置传送状态
    /// </summary>
    private void ResetTeleportState()
    {
        isTeleporting = false;
        canTeleport = true;
    }
    
    /// <summary>
    /// 手动禁用此触发器
    /// </summary>
    public void DisableThisTrigger()
    {
        Collider2D collider = GetComponent<Collider2D>();
        if (collider != null)
        {
            collider.enabled = false;
        }
    }
    
    /// <summary>
    /// 手动启用此触发器
    /// </summary>
    public void EnableThisTrigger()
    {
        Collider2D collider = GetComponent<Collider2D>();
        if (collider != null)
        {
            collider.enabled = true;
        }
    }
} 