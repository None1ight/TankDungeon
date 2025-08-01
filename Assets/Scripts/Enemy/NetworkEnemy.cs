using System.Collections;
using UnityEngine;
using Photon.Pun;
using UnityEngine.UI;

/// <summary>
/// 网络敌人基类 
/// 处理敌人基础行为、属性和网络同步
/// </summary>
public class NetworkEnemy : MonoBehaviourPun, IPunObservable
{
    [Header("敌人基本属性")]
    public string enemyName = "基础敌人";
    public int enemyLevel = 1;                // 敌人等级
    public bool isEliteEnemy = false;         // 是否是精英敌人
    public EnemyType enemyType = EnemyType.Basic;  // 敌人类型
    
    [Header("生命值设置")]
    public float maxHealth = 100f;
    public float currentHealth = 100f;
    public Slider healthBar;
    
    [Header("移动设置")]
    public float moveSpeed = 3.0f;
    public float rotationSpeed = 120f;
    
    [Header("攻击设置")]
    public float attackRange = 5f;
    public float attackDamage = 10f;
    public float attackCooldown = 1f;
    public float aggroRange = 10f;            // 仇恨范围
    public LayerMask playerLayer;
    
    [Header("AI设置")]
    public bool useAdvancedAI = false;
    public float pursuitTime = 3f;
    public float wanderRadius = 5f;
    public float patrolSpeed = 1.5f;
    
    [Header("掉落设置")]
    public float dropRateModifier = 1f;       // 掉落几率修改器
    
    // 难度调节区域 - 用于后续游戏难度提升（兼容旧代码）
    // 旧的难度系统（保留兼容性，推荐使用 EnemyDifficultyConfig）
    [System.Serializable]
    [System.Obsolete("使用 EnemyDifficultyConfig 替代")]
    public class DifficultySettings
    {
        [Header("基础属性调节")]
        public float healthMultiplier = 1f;
        public float damageMultiplier = 1f;
        public float speedMultiplier = 1f;
        public float attackRangeMultiplier = 1f;
        public float detectionRangeMultiplier = 1f;
        public float attackCooldownMultiplier = 1f;
        
        [Header("AI行为调节")]
        public bool enableAdvancedAI = false;
        
        [Header("掉落奖励调节")]
        public float dropRateMultiplier = 1f;
    }
    
    [System.Obsolete("使用 EnemyDifficultyConfig 替代")]
    public DifficultySettings difficultySettings = new DifficultySettings();
    
    // 状态标记
    protected bool isAggro = false;
    protected bool isDead = false;
    protected bool isAttacking = false;
    protected float lastAttackTime = 0;
    protected Transform targetPlayer;
    
    // 组件引用
    protected Rigidbody2D rb;
    protected SpriteRenderer spriteRenderer;
    protected Animator animator;
    
    // 网络同步变量
    private Vector3 networkPosition;
    private Quaternion networkRotation;
    private float syncDelay = 0;
    private float syncTime = 0;
    
    // 敌人类型枚举
    public enum EnemyType
    {
        Basic,      // 基本敌人
        Fast,       // 快速敌人
        Tank,       // 坦克敌人
        Ranged,     // 远程敌人
        Boss        // Boss敌人
    }
    
    // AI状态枚举
    protected enum AIState
    {
        Idle,
        Patrol,
        Chase,
        Attack,
        Retreat,//撤退
        Stunned,//眩晕
        Dead
    }
    
    protected AIState currentState = AIState.Idle;
    
    // 房间关联
    public int spawnRoomID = -1;
    
    // 事件
    public event System.Action<NetworkEnemy> OnEnemyDeath;
    
    // 公共属性访问器
    public bool IsDead => isDead;
    public bool IsAggro => isAggro;
    public bool IsAttacking => isAttacking;
    
    private void Awake()
    {
        // 获取组件引用
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();
        
        // 初始化状态
        currentHealth = maxHealth;
        
        // 注册到敌人管理器
        if (PhotonNetwork.IsMasterClient && EnemyManager.Instance != null)
        {
            EnemyManager.Instance.RegisterEnemy(this);
            
            // 如果有指定房间ID，也注册到该房间
            if (spawnRoomID >= 0)
            {
                EnemyManager.Instance.RegisterEnemyToRoom(this, spawnRoomID);
            }
        }
    }
    
    protected virtual void Start()
    {
        // 应用全局难度设置
        ApplyDifficultySettings();
        
        // 应用精英敌人属性
        if (isEliteEnemy)
        {
            ApplyEliteProperties();
        }
    }
    
    protected virtual void Update()
    {
        if (isDead) return;
        
        if (photonView.IsMine)
        {
            // 主机负责AI逻辑
            UpdateAIState();
            ProcessAI();
        }
        else
        {
            // 客户端插值同步位置和旋转
            SyncMovement();
        }
        
        // 更新生命条
        UpdateHealthBar();
    }
    
    protected virtual void FixedUpdate()
    {
        if (isDead || !photonView.IsMine) return;
        
        // 物理移动在FixedUpdate中处理
        ProcessMovement();
    }
    
    /// <summary>
    /// 应用全局难度设置
    /// </summary>
    public virtual void ApplyDifficultySettings()
    {
        if (EnemyManager.Instance != null)
        {
            // 应用全局生命值倍数
            maxHealth *= EnemyManager.Instance.globalDifficulty.globalHealthMultiplier;
            currentHealth = maxHealth;
            
            // 应用全局伤害倍数
            attackDamage *= EnemyManager.Instance.globalDifficulty.globalDamageMultiplier;
            
            // 应用全局速度倍数
            moveSpeed *= EnemyManager.Instance.globalDifficulty.globalSpeedMultiplier;
        }
        
        // 兼容旧难度系统
#pragma warning disable CS0618 // 类型或成员已过时，但保留用于向后兼容
        if (difficultySettings != null)
        {
            maxHealth *= difficultySettings.healthMultiplier;
            attackDamage *= difficultySettings.damageMultiplier;
            moveSpeed *= difficultySettings.speedMultiplier;
            attackRange *= difficultySettings.attackRangeMultiplier;
            aggroRange *= difficultySettings.detectionRangeMultiplier;
            attackCooldown *= difficultySettings.attackCooldownMultiplier;
            
            useAdvancedAI = difficultySettings.enableAdvancedAI;
            dropRateModifier *= difficultySettings.dropRateMultiplier;
        }
#pragma warning restore CS0618
        
        // 确保生命值更新
        currentHealth = maxHealth;
    }
    
    /// <summary>
    /// 应用新的难度配置系统
    /// </summary>
    public virtual void ApplyDifficultyConfig(EnemyDifficultyConfig config)
    {
        if (config == null) return;
        
        // 应用基础属性倍率
        maxHealth *= config.healthMultiplier;
        currentHealth = maxHealth;
        attackDamage *= config.damageMultiplier;
        moveSpeed *= config.speedMultiplier;
        attackRange *= config.attackRangeMultiplier;
        aggroRange *= config.detectionRangeMultiplier;
        
        // 应用特殊行为设置
        useAdvancedAI = config.enableAdvancedAI;
        
        // 应用掉落设置
        dropRateModifier *= config.dropRateMultiplier;
        
        Debug.Log($"应用难度配置到敌人 {name}，等级: {config.currentLevel}");
    }
    
    /// <summary>
    /// 应用精英敌人属性
    /// </summary>
    protected virtual void ApplyEliteProperties()
    {
        // 精英敌人有更多生命值
        maxHealth *= 2f;
        currentHealth = maxHealth;
        
        // 精英敌人造成更多伤害
        attackDamage *= 1.5f;
        
        // 精英敌人移动速度略微提高
        moveSpeed *= 1.2f;
        
        // 精英敌人掉落率提高
        dropRateModifier *= 2f;
        
        // 精英敌人视觉效果
        if (spriteRenderer != null)
        {
            spriteRenderer.color = new Color(1f, 0.8f, 0.2f); // 金色调
            transform.localScale *= 1.3f; // 稍微放大
        }
    }
    
    /// <summary>
    /// 更新AI状态
    /// </summary>
    protected virtual void UpdateAIState()
    {
        // 寻找最近的玩家
        FindClosestPlayer();
        
        // 基础AI状态切换逻辑
        switch (currentState)
        {
            case AIState.Idle:
                // 检测玩家进入仇恨范围
                if (targetPlayer != null && Vector2.Distance(transform.position, targetPlayer.position) <= aggroRange)
                {
                    currentState = AIState.Chase;
                }
                break;
            
            case AIState.Patrol:
                // 巡逻中发现玩家
                if (targetPlayer != null && Vector2.Distance(transform.position, targetPlayer.position) <= aggroRange)
                {
                    currentState = AIState.Chase;
                }
                break;
            
            case AIState.Chase:
                // 追逐玩家，进入攻击范围
                if (targetPlayer != null)
                {
                    float distanceToPlayer = Vector2.Distance(transform.position, targetPlayer.position);
                    if (distanceToPlayer <= attackRange)
                    {
                        Debug.Log($"敌人 {name} 进入攻击范围，距离: {distanceToPlayer:F2}, 攻击范围: {attackRange}");
                        currentState = AIState.Attack;
                    }
                    else if (distanceToPlayer > aggroRange * 1.5f)
                    {
                        // 玩家逃出扩展仇恨范围
                        Debug.Log($"敌人 {name} 玩家逃出仇恨范围，转为闲置状态");
                        currentState = AIState.Idle;
                    }
                }
                else
                {
                    Debug.LogWarning($"敌人 {name} 在追逐状态但没有目标玩家");
                    currentState = AIState.Idle;
                }
                break;
            
            case AIState.Attack:
                // 攻击中，检查玩家是否离开攻击范围
                if (targetPlayer != null)
                {
                    float distanceToPlayer = Vector2.Distance(transform.position, targetPlayer.position);
                    if (distanceToPlayer > attackRange)
                    {
                        currentState = AIState.Chase;
                    }
                }
                else
                {
                    currentState = AIState.Idle;
                }
                break;
            
            case AIState.Retreat:
                // 撤退逻辑，在一定时间后可能返回追逐
                break;
            
            case AIState.Stunned:
                // 眩晕状态处理，时间结束后恢复
                break;
            
            case AIState.Dead:
                // 死亡状态不做处理
                break;
        }
    }
    
    /// <summary>
    /// 根据AI状态处理AI行为
    /// </summary>
    protected virtual void ProcessAI()
    {
        switch (currentState)
        {
            case AIState.Idle:
                // 闲置状态，可能随机移动
                break;
            
            case AIState.Patrol:
                // 巡逻行为
                PatrolBehavior();
                break;
            
            case AIState.Chase:
                // 追逐玩家
                ChaseBehavior();
                break;
            
            case AIState.Attack:
                // 攻击玩家
                AttackBehavior();
                break;
            
            case AIState.Retreat:
                // 撤退行为
                RetreatBehavior();
                break;
            
            case AIState.Stunned:
                // 被眩晕，不执行操作
                break;
            
            case AIState.Dead:
                // 死亡状态不做处理
                break;
        }
    }
    
    /// <summary>
    /// 巡逻行为
    /// </summary>
    protected virtual void PatrolBehavior()
    {
        // 基础巡逻行为 - 可在子类中重写
    }
    
    /// <summary>
    /// 追逐行为
    /// </summary>
    protected virtual void ChaseBehavior()
    {
        if (targetPlayer != null)
        {
            // 计算方向并移动
            Vector2 direction = (targetPlayer.position - transform.position).normalized;
            rb.velocity = direction * moveSpeed;
            
            // 旋转朝向玩家
            RotateTowards(targetPlayer.position);
        }
    }
    
    /// <summary>
    /// 攻击行为
    /// </summary>
    protected virtual void AttackBehavior()
    {
        if (targetPlayer != null)
        {
            // 攻击时停止移动
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
            }
            
            // 面向目标玩家
            RotateTowards(targetPlayer.position);
            
            // 检查攻击冷却时间
            if (Time.time >= lastAttackTime + attackCooldown)
            {
                Debug.Log($"敌人 {name} 开始攻击玩家 {targetPlayer.name}，攻击类型: {enemyType}");
                
                // 执行攻击
                PerformAttack();
                lastAttackTime = Time.time;
            }
        }
        else
        {
            Debug.LogWarning($"敌人 {name} 在攻击状态但没有目标玩家");
            currentState = AIState.Idle;
        }
    }
    
    /// <summary>
    /// 撤退行为
    /// </summary>
    protected virtual void RetreatBehavior()
    {
        // 基础撤退行为 - 可在子类中重写
    }
    
    /// <summary>
    /// 执行攻击
    /// </summary>
    protected virtual void PerformAttack()
    {
        // Boss类型敌人不在此处理，留给子类重写
        if (enemyType == EnemyType.Boss)
        {
            Debug.Log($"Boss敌人 {name} 跳过基础攻击系统");
            return;
        }
        
        Debug.Log($"敌人 {name} 执行 {enemyType} 类型攻击，伤害: {attackDamage}，范围: {attackRange}");
        
        // 播放攻击动画
        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }
        
        // 根据敌人类型执行不同的攻击
        switch (enemyType)
        {
            case EnemyType.Basic:
                PerformBasicAttack();
                break;
            case EnemyType.Fast:
                PerformFastAttack();
                break;
            case EnemyType.Tank:
                PerformTankAttack();
                break;
            case EnemyType.Ranged:
                PerformRangedAttack();
                break;
            default:
                Debug.LogWarning($"未知的敌人类型: {enemyType}，使用基础攻击");
                PerformBasicAttack();
                break;
        }
    }
    
    /// <summary>
    /// 基础敌人攻击 - 简单近战攻击
    /// </summary>
    protected virtual void PerformBasicAttack()
    {
        // 创建攻击触发器
        StartCoroutine(CreateAttackTrigger("BasicAttack", attackRange, attackDamage, 0.2f));
    }
    
    /// <summary>
    /// 快速敌人攻击 - 连续快速攻击
    /// </summary>
    protected virtual void PerformFastAttack()
    {
        // 快速敌人攻击范围稍小但伤害稍低
        float fastAttackRange = attackRange * 0.8f;
        float fastAttackDamage = attackDamage * 0.7f;
        
        // 创建快速攻击触发器，持续时间短
        StartCoroutine(CreateAttackTrigger("FastAttack", fastAttackRange, fastAttackDamage, 0.15f));
    }
    
    /// <summary>
    /// 坦克敌人攻击 - 重型范围攻击
    /// </summary>
    protected virtual void PerformTankAttack()
    {
        // 坦克敌人攻击范围大伤害高但有延迟
        float tankAttackRange = attackRange * 1.5f;
        float tankAttackDamage = attackDamage * 1.5f;
        
        // 延迟0.3秒再创建攻击触发器，给玩家反应时间
        StartCoroutine(DelayedTankAttack(tankAttackRange, tankAttackDamage));
    }
    
    /// <summary>
    /// 远程敌人攻击 - 发射弹射物
    /// </summary>
    protected virtual void PerformRangedAttack()
    {
        if (targetPlayer != null)
        {
            // 计算朝向目标的方向
            Vector2 direction = (targetPlayer.position - transform.position).normalized;
            
            // 创建弹射物
            CreateProjectile(direction);
        }
    }
    
    /// <summary>
    /// 创建攻击触发器协程
    /// </summary>
    protected virtual IEnumerator CreateAttackTrigger(string attackType, float range, float damage, float duration)
    {
        Debug.Log($"创建攻击触发器: {attackType}, 范围: {range}, 伤害: {damage}, 持续时间: {duration}");
        
        // 创建触发器游戏对象
        GameObject attackTrigger = new GameObject($"{attackType}_Trigger");
        attackTrigger.transform.position = transform.position;
        attackTrigger.transform.parent = transform;
        
        // 添加碰撞器并设置为触发器
        CircleCollider2D triggerCollider = attackTrigger.AddComponent<CircleCollider2D>();
        triggerCollider.radius = range;
        triggerCollider.isTrigger = true;
        
        // 添加Rigidbody2D（触发器需要）
        Rigidbody2D triggerRb = attackTrigger.AddComponent<Rigidbody2D>();
        triggerRb.isKinematic = true;
        
        // 添加攻击触发器组件
        AttackTrigger attackTriggerComponent = attackTrigger.AddComponent<AttackTrigger>();
        attackTriggerComponent.Initialize(damage, photonView.ViewID, playerLayer);
        
        Debug.Log($"攻击触发器初始化完成，玩家层级: {playerLayer.value}");
        
        // 可选：添加视觉效果
        if (attackType == "TankAttack")
        {
            // 为坦克攻击添加警告圈效果
            CreateAttackWarningEffect(attackTrigger, range);
        }
        else
        {
            // 为其他攻击也添加简单的视觉效果
            CreateAttackWarningEffect(attackTrigger, range);
        }
        
        // 等待指定时间
        yield return new WaitForSeconds(duration);
        
        Debug.Log($"攻击触发器 {attackType} 持续时间结束，销毁触发器");
        
        // 销毁触发器
        if (attackTrigger != null)
        {
            Destroy(attackTrigger);
        }
    }
    
    /// <summary>
    /// 延迟坦克攻击
    /// </summary>
    protected virtual IEnumerator DelayedTankAttack(float range, float damage)
    {
        // 先创建警告效果
        GameObject warningEffect = CreateTankAttackWarning(range);
        
        // 等待警告时间
        yield return new WaitForSeconds(0.3f);
        
        // 销毁警告效果
        if (warningEffect != null)
        {
            Destroy(warningEffect);
        }
        
        // 执行实际攻击
        StartCoroutine(CreateAttackTrigger("TankAttack", range, damage, 0.3f));
    }
    
    /// <summary>
    /// 创建坦克攻击警告效果
    /// </summary>
    protected virtual GameObject CreateTankAttackWarning(float range)
    {
        GameObject warning = new GameObject("TankAttackWarning");
        warning.transform.position = transform.position;
        warning.transform.parent = transform;
        
        // 添加精灵渲染器显示警告圈
        SpriteRenderer warningRenderer = warning.AddComponent<SpriteRenderer>();
        
        // 创建一个简单的圆形精灵作为警告效果
        Texture2D circleTexture = CreateCircleTexture((int)(range * 100));
        Sprite circleSprite = Sprite.Create(circleTexture, new Rect(0, 0, circleTexture.width, circleTexture.height), Vector2.one * 0.5f);
        warningRenderer.sprite = circleSprite;
        warningRenderer.color = new Color(1f, 0f, 0f, 0.3f); // 半透明红色
        
        // 设置缩放
        warning.transform.localScale = Vector3.one * range / 5f;
        
        return warning;
    }
    
    /// <summary>
    /// 创建攻击警告效果
    /// </summary>
    protected virtual void CreateAttackWarningEffect(GameObject attackTrigger, float range)
    {
        // 为攻击触发器添加视觉效果
        SpriteRenderer effectRenderer = attackTrigger.AddComponent<SpriteRenderer>();
        
        // 创建圆形纹理
        Texture2D circleTexture = CreateCircleTexture((int)(range * 100));
        Sprite circleSprite = Sprite.Create(circleTexture, new Rect(0, 0, circleTexture.width, circleTexture.height), Vector2.one * 0.5f);
        effectRenderer.sprite = circleSprite;
        effectRenderer.color = new Color(1f, 0.5f, 0f, 0.4f); // 半透明橙色
        
        // 设置渲染层级
        effectRenderer.sortingOrder = -1;
    }
    
    /// <summary>
    /// 创建圆形纹理
    /// </summary>
    protected virtual Texture2D CreateCircleTexture(int size)
    {
        Texture2D texture = new Texture2D(size, size);
        Color[] pixels = new Color[size * size];
        
        Vector2 center = Vector2.one * size * 0.5f;
        float radius = size * 0.5f;
        
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                if (distance <= radius)
                {
                    float alpha = 1f - (distance / radius);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
                else
                {
                    pixels[y * size + x] = Color.clear;
                }
            }
        }
        
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }
    
    /// <summary>
    /// 创建弹射物
    /// </summary>
    protected virtual void CreateProjectile(Vector2 direction)
    {
        // 创建弹射物游戏对象
        GameObject projectile = new GameObject("EnemyProjectile");
        projectile.transform.position = transform.position;
        
        // 添加精灵渲染器
        SpriteRenderer projectileRenderer = projectile.AddComponent<SpriteRenderer>();
        
        // 创建简单的弹射物精灵
        Texture2D bulletTexture = CreateBulletTexture();
        Sprite bulletSprite = Sprite.Create(bulletTexture, new Rect(0, 0, bulletTexture.width, bulletTexture.height), Vector2.one * 0.5f);
        projectileRenderer.sprite = bulletSprite;
        projectileRenderer.color = Color.red;
        
        // 添加碰撞器
        CircleCollider2D projectileCollider = projectile.AddComponent<CircleCollider2D>();
        projectileCollider.isTrigger = true;
        projectileCollider.radius = 0.2f;
        
        // 添加刚体
        Rigidbody2D projectileRb = projectile.AddComponent<Rigidbody2D>();
        projectileRb.gravityScale = 0f;
        
        // 添加弹射物组件
        EnemyProjectile projectileComponent = projectile.AddComponent<EnemyProjectile>();
        projectileComponent.Initialize(direction, attackDamage, photonView.ViewID, playerLayer);
    }
    
    /// <summary>
    /// 创建子弹纹理
    /// </summary>
    protected virtual Texture2D CreateBulletTexture()
    {
        int size = 16;
        Texture2D texture = new Texture2D(size, size);
        Color[] pixels = new Color[size * size];
        
        Vector2 center = Vector2.one * size * 0.5f;
        float radius = size * 0.4f;
        
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                if (distance <= radius)
                {
                    pixels[y * size + x] = Color.white;
                }
                else
                {
                    pixels[y * size + x] = Color.clear;
                }
            }
        }
        
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }
    
    /// <summary>
    /// 处理移动
    /// </summary>
    protected virtual void ProcessMovement()
    {
        // 具体移动逻辑在各AI状态处理函数中实现
    }
    
    /// <summary>
    /// 旋转朝向目标点
    /// </summary>
    protected void RotateTowards(Vector3 target)
    {
        Vector2 direction = (target - transform.position).normalized;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        
        // 平滑旋转
        Quaternion targetRotation = Quaternion.Euler(0f, 0f, angle);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
    }
    
    /// <summary>
    /// 查找最近的玩家
    /// </summary>
    protected void FindClosestPlayer()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        float closestDistance = Mathf.Infinity;
        Transform closestPlayer = null;
        
        foreach (GameObject player in players)
        {
            float distance = Vector2.Distance(transform.position, player.transform.position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestPlayer = player.transform;
            }
        }
        
        targetPlayer = closestPlayer;
    }
    
    /// <summary>
    /// 更新生命条
    /// </summary>
    protected void UpdateHealthBar()
    {
        if (healthBar != null)
        {
            // 计算生命百分比
            float healthPercent = currentHealth / maxHealth;
            healthBar.value= healthPercent;
        }
    }
    
    /// <summary>
    /// 客户端移动同步
    /// </summary>
    private void SyncMovement()
    {
        syncTime += Time.deltaTime;
        
        // 插值同步位置和旋转
        transform.position = Vector3.Lerp(transform.position, networkPosition, syncTime / syncDelay);
        transform.rotation = Quaternion.Lerp(transform.rotation, networkRotation, syncTime / syncDelay);
    }
    
    /// <summary>
    /// 接收伤害（向后兼容的桥接方法）
    /// </summary>
    public void TakeDamage(float damage, int shooterID = -1)
    {
        // 调用RPC版本的伤害处理方法
        photonView.RPC("TakeDamageRPC", RpcTarget.All, damage, shooterID);
    }

    /// <summary>
    /// 接收伤害
    /// </summary>
    [PunRPC]
    public void TakeDamageRPC(float damage, int shooterViewID)
    {
        if (isDead) return;
        
        // 应用伤害
        currentHealth -= damage;
        
        // 更新生命条
        UpdateHealthBar();
        
        // 播放受击效果
        PlayHitEffect();
        
        // 检查死亡
        if (currentHealth <= 0)
        {
            Die(shooterViewID);
        }
        else
        {
            // 受伤AI反应
            OnHurt(shooterViewID);
        }
    }
    
    /// <summary>
    /// 造成伤害
    /// </summary>
    [PunRPC]
    protected void DealDamageRPC(int targetViewID, float damageAmount)
    {
        // 根据ViewID查找玩家对象
        PhotonView targetView = PhotonView.Find(targetViewID);
        if (targetView != null)
        {
            // 只有玩家的拥有者客户端才处理伤害
            if (targetView.IsMine)
            {
                PlayerController player = targetView.GetComponent<PlayerController>();
                if (player != null)
                {
                    Debug.Log($"玩家拥有者处理伤害 - 玩家ID: {player.playerID}, 伤害: {damageAmount}, ViewID: {targetViewID}");
                    player.TakeDamage(damageAmount);
                }
                
            }
            else
            {
                Debug.Log($"非玩家拥有者跳过伤害处理, ViewID: {targetViewID}");
            }
        }
        else
        {
            Debug.LogWarning($"找不到目标PhotonView, ViewID: {targetViewID}");
        }
    }
    
    /// <summary>
    /// 受伤时的AI反应
    /// </summary>
    protected virtual void OnHurt(int attackerViewID)
    {
        // 找到攻击者
        PhotonView attackerView = PhotonView.Find(attackerViewID);
        if (attackerView != null)
        {
            // 设置目标为攻击者
            targetPlayer = attackerView.transform;
            
            // 转为追逐状态
            currentState = AIState.Chase;            
            aggroRange *= 1.5f;
        }
    }
    
    /// <summary>
    /// 敌人死亡
    /// </summary>
    protected virtual void Die(int killerViewID)
    {
        if (isDead) return;
        
        isDead = true;
        currentState = AIState.Dead;
        
        // 禁用碰撞
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            col.enabled = false;
        }
        
        // 停止移动
        if (rb != null)
        {
            rb.velocity = Vector2.zero;
        }
        
        // 播放死亡动画
        if (animator != null)
        {
            animator.SetTrigger("Die");
        }
        
        // 记录击杀
        RecordKill(killerViewID);
        
        // 处理掉落
        if (photonView.IsMine && EnemyDropSystem.Instance != null)
        {
            EnemyDropSystem.Instance.ProcessEnemyDrop(this);
        }
        
        // 触发死亡事件
        OnEnemyDeath?.Invoke(this);
        
        // 从敌人管理器中注销
        if (photonView.IsMine && EnemyManager.Instance != null)
        {
            EnemyManager.Instance.UnregisterEnemy(this);
            
            // 如果有指定房间ID，也从该房间注销
            if (spawnRoomID >= 0)
            {
                EnemyManager.Instance.UnregisterEnemyFromRoom(this, spawnRoomID);
            }
        }
        
        // 延迟销毁
        StartCoroutine(DelayedDestroy());
    }
    
    /// <summary>
    /// 记录击杀
    /// </summary>
    protected void RecordKill(int killerViewID)
    {
        // 这里可以统计击杀数、增加分数等
        // 可以通过GameManager或其他系统实现
    }
    
    /// <summary>
    /// 播放受击效果
    /// </summary>
    protected virtual void PlayHitEffect()
    {
        // 播放受击音效
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayRandomEnemyHitSound();
        }
        
        // 受击闪烁效果
        StartCoroutine(HitFlash());
    }
    
    /// <summary>
    /// 延迟销毁
    /// </summary>
    protected virtual IEnumerator DelayedDestroy()
    {
        // 等待死亡动画播放
        yield return new WaitForSeconds(2f);
        
        // 主机负责销毁
        if (photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }
    
    /// <summary>
    /// 受击闪烁效果
    /// </summary>
    protected virtual IEnumerator HitFlash()
    {
        if (spriteRenderer != null)
        {
            // 存储原始颜色
            Color originalColor = spriteRenderer.color;
            
            // 闪白色
            spriteRenderer.color = Color.white;
            
            // 等待一小段时间
            yield return new WaitForSeconds(0.1f);
            
            // 恢复原始颜色
            spriteRenderer.color = originalColor;
        }
    }
    
    /// <summary>
    /// Photon网络变量同步
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 发送数据
            stream.SendNext(transform.position);
            stream.SendNext(transform.rotation);
            stream.SendNext(currentHealth);
            stream.SendNext((int)currentState);
        }
        else
        {
            // 接收数据
            networkPosition = (Vector3)stream.ReceiveNext();
            networkRotation = (Quaternion)stream.ReceiveNext();
            currentHealth = (float)stream.ReceiveNext();
            currentState = (AIState)stream.ReceiveNext();
            
            // 计算同步延迟
            syncDelay = Mathf.Max(0.1f, Mathf.Abs((float)(PhotonNetwork.Time - info.SentServerTime)) * 2f);
            syncTime = 0f;
        }
    }
    
    /// <summary>
    /// 显示敌人信息
    /// </summary>
    public string GetEnemyInfo()
    {
        string eliteText = isEliteEnemy ? "[精英]" : "";
        return $"{enemyName} Lv.{enemyLevel} {eliteText}\n{enemyType.ToString()}\nHP: {currentHealth}/{maxHealth}";
    }
} 