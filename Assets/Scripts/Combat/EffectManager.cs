using UnityEngine;
using System.Collections.Generic;
using System.Collections;

/// <summary>
/// 特效管理系统 - 管理所有武器和子弹相关的视觉特效
/// </summary>
public class EffectManager : MonoBehaviour
{
    public static EffectManager Instance { get; private set; }
    
    [Header("射击特效")]
    public GameObject standardMuzzleFlash;     // 标准枪口火焰
    public GameObject heavyMuzzleFlash;        // 重型枪口火焰
    public GameObject laserMuzzleFlash;        // 激光枪口火焰
    
    [Header("撞击特效")]
    public GameObject bulletImpactEffect;      // 子弹撞击特效
    public GameObject wallImpactEffect;        // 墙壁撞击特效
    public GameObject enemyHitEffect;          // 敌人受击特效
    public GameObject criticalHitEffect;       // 暴击特效
    
    [Header("特殊特效")]
    public GameObject bounceEffect;            // 反弹特效
    public GameObject penetrateEffect;         // 穿透特效
    public GameObject explosionEffect;         // 爆炸特效
    public GameObject reloadEffect;            // 装弹特效
    
    [Header("UI特效")]
    public GameObject weaponSwitchEffect;      // 武器切换特效
    public GameObject upgradeEffect;           // 升级特效
    public GameObject purchaseEffect;          // 购买特效
    
    [Header("特效设置")]
    public float effectLifetime = 2f;          // 特效默认持续时间
    public bool useObjectPooling = true;       // 是否使用对象池
    
    // 对象池
    private Dictionary<GameObject, Queue<GameObject>> effectPools = new Dictionary<GameObject, Queue<GameObject>>();
    private List<GameObject> activeEffects = new List<GameObject>();
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeEffectPools();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    /// <summary>
    /// 初始化特效对象池
    /// </summary>
    private void InitializeEffectPools()
    {
        if (!useObjectPooling) return;
        
        // 为每种特效预创建对象池
        CreateEffectPool(standardMuzzleFlash, 10);
        CreateEffectPool(heavyMuzzleFlash, 5);
        CreateEffectPool(laserMuzzleFlash, 5);
        CreateEffectPool(bulletImpactEffect, 20);
        CreateEffectPool(wallImpactEffect, 15);
        CreateEffectPool(enemyHitEffect, 15);
        CreateEffectPool(bounceEffect, 10);
        CreateEffectPool(penetrateEffect, 10);
        CreateEffectPool(explosionEffect, 5);
    }
    
    /// <summary>
    /// 创建特效对象池
    /// </summary>
    private void CreateEffectPool(GameObject prefab, int poolSize)
    {
        if (prefab == null) return;
        
        Queue<GameObject> pool = new Queue<GameObject>();
        
        for (int i = 0; i < poolSize; i++)
        {
            GameObject obj = Instantiate(prefab);
            obj.SetActive(false);
            obj.transform.SetParent(transform);
            pool.Enqueue(obj);
        }
        
        effectPools[prefab] = pool;
    }
    
    /// <summary>
    /// 播放枪口火焰特效
    /// </summary>
    public void PlayMuzzleFlash(Vector3 position, Vector3 direction, WeaponType weaponType)
    {
        GameObject effectPrefab = GetMuzzleFlashPrefab(weaponType);
        if (effectPrefab != null)
        {
            PlayEffect(effectPrefab, position, Quaternion.LookRotation(direction), 0.3f);
        }
    }
    
    /// <summary>
    /// 播放撞击特效
    /// </summary>
    public void PlayImpactEffect(Vector3 position, Vector3 normal, ImpactType impactType)
    {
        GameObject effectPrefab = GetImpactEffectPrefab(impactType);
        if (effectPrefab != null)
        {
            Quaternion rotation = Quaternion.LookRotation(normal);
            PlayEffect(effectPrefab, position, rotation, 1f);
        }
    }
    
    /// <summary>
    /// 播放反弹特效
    /// </summary>
    public void PlayBounceEffect(Vector3 position, Vector3 direction)
    {
        if (bounceEffect != null)
        {
            PlayEffect(bounceEffect, position, Quaternion.LookRotation(direction), 0.8f);
        }
    }
    
    /// <summary>
    /// 播放穿透特效
    /// </summary>
    public void PlayPenetrateEffect(Vector3 position, Vector3 direction)
    {
        if (penetrateEffect != null)
        {
            PlayEffect(penetrateEffect, position, Quaternion.LookRotation(direction), 0.6f);
        }
    }
    
    /// <summary>
    /// 播放爆炸特效
    /// </summary>
    public void PlayExplosionEffect(Vector3 position, float scale = 1f)
    {
        if (explosionEffect != null)
        {
            GameObject effect = PlayEffect(explosionEffect, position, Quaternion.identity, 1.5f);
            if (effect != null)
            {
                effect.transform.localScale = Vector3.one * scale;
            }
        }
    }
    
    /// <summary>
    /// 播放装弹特效
    /// </summary>
    public void PlayReloadEffect(Transform weaponTransform)
    {
        if (reloadEffect != null && weaponTransform != null)
        {
            PlayEffect(reloadEffect, weaponTransform.position, weaponTransform.rotation, 1f);
        }
    }
    
    /// <summary>
    /// 播放武器切换特效
    /// </summary>
    public void PlayWeaponSwitchEffect(Transform playerTransform)
    {
        if (weaponSwitchEffect != null && playerTransform != null)
        {
            PlayEffect(weaponSwitchEffect, playerTransform.position, playerTransform.rotation, 0.5f);
        }
    }
    
    /// <summary>
    /// 播放升级特效
    /// </summary>
    public void PlayUpgradeEffect(Transform targetTransform)
    {
        if (upgradeEffect != null && targetTransform != null)
        {
            PlayEffect(upgradeEffect, targetTransform.position, Quaternion.identity, 2f);
        }
    }
    
    /// <summary>
    /// 播放购买特效
    /// </summary>
    public void PlayPurchaseEffect(Vector3 position)
    {
        if (purchaseEffect != null)
        {
            PlayEffect(purchaseEffect, position, Quaternion.identity, 1f);
        }
        
        // 同时通知UI系统创建购买通知
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowNotificationWithPrefab("购买成功！", NotificationType.Info);
        }
    }
    
    /// <summary>
    /// 通用播放特效方法
    /// </summary>
    private GameObject PlayEffect(GameObject effectPrefab, Vector3 position, Quaternion rotation, float duration)
    {
        if (effectPrefab == null) return null;
        
        GameObject effect = GetEffectFromPool(effectPrefab);
        
        if (effect != null)
        {
            effect.transform.position = position;
            effect.transform.rotation = rotation;
            effect.SetActive(true);
            
            activeEffects.Add(effect);
            StartCoroutine(ReturnToPoolAfterDelay(effect, effectPrefab, duration));
            
            return effect;
        }
        
        return null;
    }
    
    /// <summary>
    /// 从对象池获取特效对象
    /// </summary>
    private GameObject GetEffectFromPool(GameObject prefab)
    {
        if (!useObjectPooling)
        {
            // 不使用对象池，直接实例化
            GameObject effect = Instantiate(prefab);
            return effect;
        }
        
        if (effectPools.ContainsKey(prefab) && effectPools[prefab].Count > 0)
        {
            return effectPools[prefab].Dequeue();
        }
        else
        {
            // 池中没有可用对象，创建新的
            GameObject newEffect = Instantiate(prefab);
            newEffect.transform.SetParent(transform);
            return newEffect;
        }
    }
    
    /// <summary>
    /// 延迟后将特效对象返回对象池
    /// </summary>
    private IEnumerator ReturnToPoolAfterDelay(GameObject effect, GameObject prefab, float delay)
    {
        yield return new WaitForSeconds(delay);
        
        if (effect != null)
        {
            activeEffects.Remove(effect);
            
            if (useObjectPooling)
            {
                effect.SetActive(false);
                
                if (effectPools.ContainsKey(prefab))
                {
                    effectPools[prefab].Enqueue(effect);
                }
            }
            else
            {
                Destroy(effect);
            }
        }
    }
    
    /// <summary>
    /// 根据武器类型获取枪口火焰预制体
    /// </summary>
    private GameObject GetMuzzleFlashPrefab(WeaponType weaponType)
    {
        switch (weaponType)
        {
            case WeaponType.Heavy:
            case WeaponType.Shotgun:
                return heavyMuzzleFlash;
            case WeaponType.Special:
                return laserMuzzleFlash;
            default:
                return standardMuzzleFlash;
        }
    }
    
    /// <summary>
    /// 根据撞击类型获取撞击特效预制体
    /// </summary>
    private GameObject GetImpactEffectPrefab(ImpactType impactType)
    {
        switch (impactType)
        {
            case ImpactType.Wall:
                return wallImpactEffect;
            case ImpactType.Enemy:
                return enemyHitEffect;
            case ImpactType.Critical:
                return criticalHitEffect;
            default:
                return bulletImpactEffect;
        }
    }
    
    /// <summary>
    /// 清理所有活跃的特效
    /// </summary>
    public void ClearAllEffects()
    {
        foreach (GameObject effect in activeEffects)
        {
            if (effect != null)
            {
                if (useObjectPooling)
                {
                    effect.SetActive(false);
                }
                else
                {
                    Destroy(effect);
                }
            }
        }
        
        activeEffects.Clear();
    }
    
    /// <summary>
    /// 设置特效质量
    /// </summary>
    public void SetEffectQuality(EffectQuality quality)
    {
        switch (quality)
        {
            case EffectQuality.Low:
                useObjectPooling = true;
                effectLifetime = 1f;
                break;
            case EffectQuality.Medium:
                useObjectPooling = true;
                effectLifetime = 1.5f;
                break;
            case EffectQuality.High:
                useObjectPooling = true;
                effectLifetime = 2f;
                break;
        }
    }
}

/// <summary>
/// 撞击类型枚举
/// </summary>
public enum ImpactType
{
    Default,    // 默认撞击
    Wall,       // 墙壁撞击
    Enemy,      // 敌人撞击
    Critical    // 暴击
}

/// <summary>
/// 特效质量枚举
/// </summary>
public enum EffectQuality
{
    Low,        // 低质量
    Medium,     // 中等质量
    High        // 高质量
} 