using UnityEngine;
using Photon.Pun;

/// <summary>
/// 敌人攻击触发器组件 - 处理攻击伤害检测
/// </summary>
public class AttackTrigger : MonoBehaviour
{
    private float damage;
    private int attackerViewID;
    private LayerMask targetLayer;
    private bool hasTriggered = false;
    
    /// <summary>
    /// 初始化攻击触发器
    /// </summary>
    public void Initialize(float attackDamage, int attackerID, LayerMask playerLayer)
    {
        damage = attackDamage;
        attackerViewID = attackerID;
        targetLayer = playerLayer;
    }
    
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 避免重复触发
        if (hasTriggered) return;
        
        Debug.Log($"攻击触发器检测到对象: {other.name}, 层级: {other.gameObject.layer}, 目标层级: {targetLayer.value}");
        
        // 检查是否是目标层级的对象
        if (((1 << other.gameObject.layer) & targetLayer) != 0)
        {
            Debug.Log($"对象 {other.name} 在目标层级内");
            
            // 检查是否是玩家
            PlayerController player = other.GetComponent<PlayerController>();
            if (player != null)
            {
                Debug.Log($"找到玩家组件: {player.name}");
                
                PhotonView playerView = other.GetComponent<PhotonView>();
                if (playerView != null)
                {
                    Debug.Log($"找到玩家PhotonView, ViewID: {playerView.ViewID}");
                    
                    // 通过RPC对所有客户端同步伤害
                    PhotonView attackerView = PhotonView.Find(attackerViewID);
                    if (attackerView != null)
                    {
                        Debug.Log($"攻击者ViewID: {attackerViewID}, 造成伤害: {damage}");
                        attackerView.RPC("DealDamageRPC", RpcTarget.All, playerView.ViewID, damage);
                        hasTriggered = true;
                    }
                    else
                    {
                        Debug.LogError($"找不到攻击者PhotonView, ViewID: {attackerViewID}");
                    }
                }
                else
                {
                    Debug.LogWarning($"玩家 {other.name} 没有PhotonView组件");
                }
            }
            else
            {
                Debug.Log($"对象 {other.name} 不是玩家");
            }
        }
        else
        {
            Debug.Log($"对象 {other.name} 不在目标层级内");
        }
    }
} 