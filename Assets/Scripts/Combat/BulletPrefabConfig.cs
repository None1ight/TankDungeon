using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "BulletPrefabConfig", menuName = "Combat/Bullet Prefab Configuration")]
public class BulletPrefabConfig : ScriptableObject
{
    [Header("基础子弹预制体")]
    public GameObject standardBullet;      // 标准子弹
    public GameObject piercingBullet;      // 穿透子弹
    public GameObject bouncingBullet;      // 反弹子弹
    public GameObject explosiveBullet;     // 爆炸子弹
    public GameObject laserBullet;         // 激光子弹
    
    [Header("特殊子弹预制体")]
    public GameObject shotgunPellet;       // 散弹枪子弹
    public GameObject sniperBullet;        // 狙击枪子弹
    public GameObject rifleBullet;         // 步枪子弹
    
    [Header("子弹特效预制体")]
    public GameObject muzzleFlashEffect;   // 枪口火焰
    public GameObject impactEffect;        // 撞击特效
    public GameObject bounceEffect;        // 反弹特效
    public GameObject penetrateEffect;     // 穿透特效
    public GameObject explosionEffect;     // 爆炸特效
    
    [Header("子弹轨迹预制体")]
    public GameObject standardTrail;       // 标准轨迹
    public GameObject laserTrail;          // 激光轨迹
    public GameObject fireTrail;           // 火焰轨迹
    
    /// <summary>
    /// 根据武器类型获取对应的子弹预制体
    /// </summary>
    public GameObject GetBulletPrefab(WeaponType weaponType)
    {
        switch (weaponType)
        {
            case WeaponType.Pistol:
                return standardBullet;
            case WeaponType.Rifle:
                return rifleBullet;
            case WeaponType.Shotgun:
                return shotgunPellet;
            case WeaponType.Sniper:
                return sniperBullet;
            case WeaponType.Special:
                return laserBullet;
            case WeaponType.Heavy:
                return piercingBullet;
            default:
                return standardBullet;
        }
    }
    
    /// <summary>
    /// 根据子弹特性获取对应的子弹预制体
    /// </summary>
    public GameObject GetBulletPrefabByProperties(bool canBounce, bool canPenetrate, bool isExplosive)
    {
        if (isExplosive)
            return explosiveBullet;
        if (canBounce)
            return bouncingBullet;
        if (canPenetrate)
            return piercingBullet;
        
        return standardBullet;
    }
    
    /// <summary>
    /// 获取对应的轨迹特效
    /// </summary>
    public GameObject GetTrailEffect(WeaponType weaponType)
    {
        switch (weaponType)
        {
            case WeaponType.Special:
                return laserTrail;
            case WeaponType.Heavy:
                return fireTrail;
            default:
                return standardTrail;
        }
    }
    
    /// <summary>
    /// 创建默认配置
    /// </summary>
    public static BulletPrefabConfig CreateDefaultConfig()
    {
        var config = CreateInstance<BulletPrefabConfig>();
        
        // 这里可以设置默认的预制体路径或引用
        // 在实际使用时，需要在Unity编辑器中手动分配预制体引用
        
        return config;
    }
}
