using UnityEngine;
using System.Collections;
using Photon.Pun;

/// <summary>
/// 增强子弹类 - 支持各种弹药改造效果
/// </summary>
public class EnhancedBullet : Bullet
{
    [Header("分裂系统")]
    public int splitCount = 0;
    public float splitAngle = 60f;
    public float splitDamageRatio = 0.7f;
    private bool hasSplit = false;
    private bool isSplitBullet = false;
    
    [Header("增强穿透")]
    public int enhancedPierceCount = 0;
    public float pierceDamageDecay = 0.1f;
    private float currentDamageMultiplier = 1f;
    
    [Header("状态效果")]
    public float slowEffectIntensity = 0f;
    public float freezeChance = 0f;
    public float freezeDuration = 2f;
    
    [Header("旋转效果")]
    public float rotationSpeed = 0f;
    
    private BulletModifierSystem.BulletModifiers modifiers;
    private int enhancedOwnerID;
    private float enhancedTimeAlive = 0f; // 重命名避免与基类字段冲突
    
    /// <summary>
    /// 增强初始化方法
    /// </summary>
    public void InitializeEnhanced(float bulletDamage, int shooterID, BulletModifierSystem.BulletModifiers bulletModifiers)
    {
        // 调用基类初始化
        Initialize(speed, bulletDamage, shooterID);
        
        // 保存修改器和所有者ID
        modifiers = bulletModifiers;
        enhancedOwnerID = shooterID;
        
        // 应用修改器
        ApplyModifiers(bulletModifiers);
    }
    
    /// <summary>
    /// 应用子弹修改器
    /// </summary>
    private void ApplyModifiers(BulletModifierSystem.BulletModifiers modifiers)
    {
        // 设置分裂参数
        if (modifiers.splitCount > 0)
        {
            SetSplitProperties(modifiers.splitCount, modifiers.splitAngle, modifiers.splitDamageRatio);
        }
        
        // 设置增强穿透
        if (modifiers.pierceCount > 0 || modifiers.pierceDamageDecay > 0)
        {
            SetEnhancedPierceProperties(modifiers.pierceCount, modifiers.pierceDamageDecay);
        }
        
        // 设置状态效果
        if (modifiers.slowEffect > 0 || modifiers.freezeChance > 0)
        {
            SetStatusEffects(modifiers.slowEffect, modifiers.freezeChance, modifiers.freezeDuration);
        }
        
        // 设置旋转效果
        if (modifiers.rotationSpeed != 0)
        {
            SetRotationSpeed(modifiers.rotationSpeed);
        }
    }
    
    /// <summary>
    /// 设置分裂属性
    /// </summary>
    public void SetSplitProperties(int count, float angle, float damageRatio)
    {
        splitCount = count;
        splitAngle = angle;
        splitDamageRatio = damageRatio;
    }
    
    /// <summary>
    /// 设置增强穿透属性
    /// </summary>
    public void SetEnhancedPierceProperties(int pierceCount, float damageDecay)
    {
        enhancedPierceCount = pierceCount;
        pierceDamageDecay = damageDecay;
        
        // 如果有增强穿透，设置基础穿透
        if (pierceCount > 0)
        {
            canPenetrate = true;
            maxPenetrations = Mathf.Max(maxPenetrations, pierceCount);
        }
    }
    
    /// <summary>
    /// 设置状态效果
    /// </summary>
    public void SetStatusEffects(float slowEffect, float freezeChance, float freezeDuration)
    {
        this.slowEffectIntensity = slowEffect;
        this.freezeChance = freezeChance;
        this.freezeDuration = freezeDuration;
    }
    
    /// <summary>
    /// 设置旋转速度
    /// </summary>
    public void SetRotationSpeed(float rotSpeed)
    {
        this.rotationSpeed = rotSpeed;
    }
    
    /// <summary>
    /// 设置所有者ID
    /// </summary>
    public void SetOwnerID(int ownerID)
    {
        this.enhancedOwnerID = ownerID;
    }
    
    /// <summary>
    /// 标记为分裂子弹
    /// </summary>
    public void MarkAsSplitBullet()
    {
        isSplitBullet = true;
    }
    
    private void Update()
    {
        // 处理生命周期（复制基类逻辑）
        enhancedTimeAlive += Time.deltaTime;
        if (enhancedTimeAlive >= lifetime)
        {
            DestroyBullet();
        }
        
        // 处理旋转效果
        if (rotationSpeed != 0)
        {
            transform.Rotate(0, 0, rotationSpeed * Time.deltaTime);
        }
    }
    
    /// <summary>
    /// 重写碰撞处理以支持增强效果
    /// </summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        Debug.Log($"[增强子弹触发] 检测到碰撞: {other.gameObject.name}");
        
        // 额外的增强效果处理（在基类处理之前）
        HandleEnhancedEffects(other);
        
        // 手动调用基类的碰撞处理逻辑
        HandleBaseBulletCollision(other);
    }
    
    /// <summary>
    /// 手动处理基础子弹碰撞逻辑
    /// </summary>
    private void HandleBaseBulletCollision(Collider2D other)
    {
        // 复制基类的ShouldHandleCollision逻辑
        if (!ShouldHandleCollision()) return;
        
        // 复制基类的HandleCollision逻辑
        HandleCollision(other);
    }
    
    /// <summary>
    /// 复制基类的碰撞检查逻辑
    /// </summary>
    private bool ShouldHandleCollision()
    {
        // 检查是否是真正的网络子弹
        bool isTrueNetworkBullet = (photonView != null && PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView.ViewID > 0);
        
        if (isTrueNetworkBullet)
        {
            return photonView.IsMine;
        }
        else
        {
            return true;
        }
    }
    
    /// <summary>
    /// 复制基类的碰撞处理逻辑
    /// </summary>
    private void HandleCollision(Collider2D other)
    {
        // 避免击中自己
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && player.playerID == enhancedOwnerID)
        {
            return;
        }
        
        // 处理箱子碰撞
        DestructibleCrate crate = other.GetComponent<DestructibleCrate>();
        if (crate != null)
        {
            DestroyBullet();
            return;
        }
        
        // 处理墙壁碰撞
        if (other.CompareTag("Wall") || other.CompareTag("Obstacle"))
        {
            HandleWallCollision(other);
            return;
        }
        
        // 处理敌人碰撞
        NetworkEnemy enemy = other.GetComponent<NetworkEnemy>();
        if (enemy != null)
        {
            HandleEnemyCollision(enemy);
            return;
        }
        
        // 处理玩家碰撞
        if (player != null && player.playerID != enhancedOwnerID)
        {
            if (IsPlayerBullet())
            {
                return; // 队友保护
            }
            else
            {
                HandlePlayerCollision(player);
                return;
            }
        }
    }
    
    /// <summary>
    /// 处理墙壁碰撞
    /// </summary>
    private void HandleWallCollision(Collider2D wall)
    {
        if (hitEffect != null)
        {
            Instantiate(hitEffect, transform.position, Quaternion.identity);
        }
        
        if (canBounce && currentBounces < maxBounces)
        {
            BounceOffWall(wall);
        }
        else if (destroyOnWallHit)
        {
            DestroyBullet();
        }
    }
    
    /// <summary>
    /// 处理反弹
    /// </summary>
    private void BounceOffWall(Collider2D wall)
    {
        currentBounces++;
        
        Vector2 normal = GetWallNormal(wall);
        Vector2 bounceDirection = Vector2.Reflect(GetComponent<Rigidbody2D>().linearVelocity.normalized, normal);
        
        SetDirection(bounceDirection);
        
        if (bounceEffect != null)
        {
            Instantiate(bounceEffect, transform.position, Quaternion.identity);
        }
    }
    
    /// <summary>
    /// 获取墙面法线
    /// </summary>
    private Vector2 GetWallNormal(Collider2D wall)
    {
        Vector2 toWall = (Vector2)wall.transform.position - (Vector2)transform.position;
        return toWall.normalized;
    }
    
    /// <summary>
    /// 处理敌人碰撞
    /// </summary>
    private void HandleEnemyCollision(NetworkEnemy enemy)
    {
        float finalDamage = GetCurrentDamage(); // 使用增强伤害计算
        
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                enemy.TakeDamage(finalDamage, enhancedOwnerID);
            }
        }
        else
        {
            enemy.TakeDamage(finalDamage, enhancedOwnerID);
        }
        
        ShowLocalHitEffects(enemy.transform.position);
        
        // 检查穿透
        bool shouldPenetrate = canPenetrate && currentPenetrations < maxPenetrations;
        
        if (shouldPenetrate)
        {
            currentPenetrations++;
        }
        else
        {
            DestroyBullet();
        }
    }
    
    /// <summary>
    /// 处理玩家碰撞
    /// </summary>
    private void HandlePlayerCollision(PlayerController player)
    {
        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                player.TakeDamage(GetCurrentDamage());
            }
        }
        else
        {
            player.TakeDamage(GetCurrentDamage());
        }
        
        ShowLocalHitEffects(player.transform.position);
        
        if (destroyOnHit)
        {
            DestroyBullet();
        }
    }
    
    /// <summary>
    /// 显示命中特效
    /// </summary>
    private void ShowLocalHitEffects(Vector3 hitPosition, bool isCritical = false)
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.CreateDamageNumberUI(hitPosition, GetCurrentDamage(), isCritical);
        }
        
        if (hitEffect != null)
        {
            Instantiate(hitEffect, hitPosition, Quaternion.identity);
        }
    }
    
    /// <summary>
    /// 判断是否是玩家子弹
    /// </summary>
    private bool IsPlayerBullet()
    {
        return bulletSource == BulletSource.Player || enhancedOwnerID > 0;
    }
    
    /// <summary>
    /// 销毁子弹
    /// </summary>
    private void DestroyBullet()
    {
        bool isNetworkBullet = (photonView != null && PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView.ViewID > 0);
        
        if (isNetworkBullet && photonView != null && photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    /// <summary>
    /// 处理增强效果
    /// </summary>
    private void HandleEnhancedEffects(Collider2D other)
    {
        // 处理分裂效果（在击中敌人时触发）
        if (splitCount > 0 && !hasSplit && !isSplitBullet)
        {
            NetworkEnemy enemy = other.GetComponent<NetworkEnemy>();
            if (enemy != null)
            {
                TriggerSplit();
            }
        }
        
        // 处理状态效果
        ApplyStatusEffectsToTarget(other.gameObject);
        
        // 处理增强穿透的伤害衰减
        if (enhancedPierceCount > 0 && currentPenetrations > 0)
        {
            currentDamageMultiplier = Mathf.Max(0.1f, currentDamageMultiplier - pierceDamageDecay);
            damage *= currentDamageMultiplier;
            
            Debug.Log($"[增强穿透] 穿透后伤害衰减: {damage} (倍数: {currentDamageMultiplier})");
        }
    }
    
    /// <summary>
    /// 触发分裂效果
    /// </summary>
    private void TriggerSplit()
    {
        if (hasSplit) return;
        
        hasSplit = true;
        
        // 获取子弹预制体
        GameObject bulletPrefab = gameObject;
        Vector2 currentDirection = GetComponent<Rigidbody2D>().linearVelocity.normalized;
        
        // 创建分裂子弹
        BulletModifierSystem.CreateSplitBullets(
            transform.position, 
            currentDirection, 
            bulletPrefab, 
            modifiers, 
            damage, 
            enhancedOwnerID
        );
        
        Debug.Log($"[分裂效果] 子弹分裂成 {splitCount} 个分裂子弹");
    }
    
    /// <summary>
    /// 对目标应用状态效果
    /// </summary>
    private void ApplyStatusEffectsToTarget(GameObject target)
    {
        if (StatusEffectManager.Instance == null) return;
        
        // 应用减速效果
        if (slowEffectIntensity > 0)
        {
            StatusEffectManager.Instance.ApplyStatusEffect(
                target, 
                StatusEffectType.Slow, 
                slowEffectIntensity, 
                3f // 减速持续3秒
            );
            
            Debug.Log($"[减速效果] 对 {target.name} 应用减速效果: {slowEffectIntensity}");
        }
        
        // 应用冻结效果
        if (freezeChance > 0 && Random.value <= freezeChance)
        {
            StatusEffectManager.Instance.ApplyStatusEffect(
                target, 
                StatusEffectType.Freeze, 
                1f, 
                freezeDuration
            );
            
            Debug.Log($"[冻结效果] 对 {target.name} 应用冻结效果，持续 {freezeDuration} 秒");
        }
    }
    
    /// <summary>
    /// 获取当前有效伤害（考虑穿透衰减）
    /// </summary>
    public float GetCurrentDamage()
    {
        return damage * currentDamageMultiplier;
    }
} 