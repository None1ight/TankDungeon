using UnityEngine;

/// <summary>
/// 测试脚本
/// 武器掉落示例脚本
/// 演示如何在敌人死亡时触发武器/升级掉落
/// </summary>
public class WeaponDropExample : MonoBehaviour
{
    [Header("掉落设置")]
    public int enemyLevel = 1;
    public bool isMiniBoss = false;
    public bool isBoss = false;
    
    /// <summary>
    /// 当敌人死亡时调用此方法
    /// </summary>
    public void OnEnemyDeath()
    {
        // 给予金币奖励
        int coinReward = CalculateCoinReward();
        WeaponUpgradeSystem.Instance?.AddCoins(coinReward);
        
        // 处理掉落
        if (WeaponShopSystem.Instance != null)
        {
            // 根据敌人类型调整掉落次数
            int dropAttempts = GetDropAttempts();
            
            for (int i = 0; i < dropAttempts; i++)
            {
                WeaponShopSystem.Instance.HandleEnemyDrop(transform.position, enemyLevel);
            }
        }
        
        Debug.Log($"敌人死亡 - 等级: {enemyLevel}, 金币奖励: {coinReward}");
    }
    
    /// <summary>
    /// 计算金币奖励
    /// </summary>
    private int CalculateCoinReward()
    {
        int baseCoin = 5 + (enemyLevel * 2);
        
        if (isMiniBoss)
        {
            baseCoin *= 3;
        }
        else if (isBoss)
        {
            baseCoin *= 10;
        }
        
        // 添加一些随机性
        int randomBonus = Random.Range(0, baseCoin / 2);
        return baseCoin + randomBonus;
    }
    
    /// <summary>
    /// 获取掉落尝试次数
    /// </summary>
    private int GetDropAttempts()
    {
        if (isBoss)
        {
            return 5; // Boss保证多次掉落机会
        }
        else if (isMiniBoss)
        {
            return 2; // 精英怪物两次机会
        }
        else
        {
            return 1; // 普通怪物一次机会
        }
    }
    
    /// <summary>
    /// 测试掉落（编辑器中使用）
    /// </summary>
    [ContextMenu("测试掉落")]
    public void TestDrop()
    {
        OnEnemyDeath();
    }
    
    /// <summary>
    /// 强制掉落特定武器（用于特殊事件）
    /// </summary>
    public void ForceDropWeapon(string weaponID)
    {
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponUpgradeSystem.Instance.UnlockWeapon(weaponID);
            Debug.Log($"强制掉落武器: {weaponID}");
        }
    }
    
    /// <summary>
    /// 强制掉落特定升级（用于特殊事件）
    /// </summary>
    public void ForceDropUpgrade(string weaponID, string upgradeName)
    {
        if (WeaponUpgradeSystem.Instance != null)
        {
            WeaponUpgradeSystem.Instance.PurchaseUpgrade(weaponID, upgradeName);
            Debug.Log($"强制掉落升级: {weaponID} - {upgradeName}");
        }
    }
} 