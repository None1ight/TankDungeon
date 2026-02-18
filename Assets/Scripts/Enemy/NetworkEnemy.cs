using System.Collections;
using EPOOutline;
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
    public LayerMask playerLayer;

    [Header("范围设置")]
    [Tooltip("索敌/仇恨范围")]
    public float aggroRange = 10f;            // 索敌/仇恨范围
    public float loseTargetRange = 15f;       // 失去目标范围（通常是aggroRange的1.5倍）

    // 新增：远程专用设置
    [Header("远程攻击设置")]
    [Tooltip("远程敌人开火触发距离（进入此距离即可射击）")]
    public float rangedAttackRange = 10f;

    [Tooltip("远程敌人希望保持的最小安全距离（过近会后撤）")]
    public float rangedKeepMinDistance = 7f;

    [Tooltip("远程敌人弹射物飞行速度")]
    public float projectileSpeed = 5f;
    
    [Header("范围可视化")]
    public bool showRanges = true;            // 是否显示范围
    [Space(5)]
    public bool showAttackRange = true;       // 显示攻击范围（红色）
    public bool showAggroRange = true;        // 显示索敌范围（黄色）
    public bool showLoseTargetRange = false;  // 显示失去目标范围（灰色）

    [Header("AI设置")]
    public float patrolSpeed = 1.5f;

    [Header("动画设置")]
    [Tooltip("是否使用Animator/动画驱动的攻击流程。如果关闭，将使用无动画的即时攻击逻辑")]
    public bool useAnimator = true;
    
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

    [Header("新难度配置系统 (推荐)")]
    public EnemyDifficultyConfig difficultyConfig;
    
    // 保留旧字段用于向后兼容，但隐藏在Inspector中
    [System.Obsolete("使用 difficultyConfig 替代")]
    [HideInInspector]
    public DifficultySettings difficultySettings;

    // 状态标记
    protected bool isAggro = false;
    protected bool isDead = false;
    protected bool isAttacking = false;
    protected float lastAttackTime = 0;
    protected Transform targetPlayer;

    // 组件引用
    protected Rigidbody2D rb;
    protected SpriteRenderer spriteRenderer;
    protected Outlinable outlinable;
    protected Animator animator;
    protected EnemyAnimationController animationController;
    
    [Header("2D 旋转设置")]
    [Tooltip("是否启用整体旋转（3D风格）")]
    public bool useRotation = false;
    
    [Tooltip("是否启用精灵翻转（2D侧面视角）")]
    public bool useFlip = true;
    
    [Tooltip("精灵默认朝向是否为右侧")]
    public bool defaultFacingRight = true;

    // 网络同步变量
    private Vector3 networkPosition;
    private Quaternion networkRotation;
    private float syncDelay = 0;
    private float syncTime = 0;
    
    // 转向相关变量
    private bool facingRight;
    
    // Buff系统
    [Header("受击效果设置")]
    [SerializeField] private float slowDownMultiplier = 0.5f;    // 减速倍数
    [SerializeField] private float slowDownDuration = 0.5f;      // 减速持续时间
    [SerializeField] private float colorRestoreSpeed = 0.1f;     // 颜色恢复速度
    private float slowDownEndTime = 0f;        // 减速结束时间
    private bool isSlowedDown = false;         // 是否正在减速
    private float originalMoveSpeed;           // 原始移动速度
    private float originalPatrolSpeed;         // 原始巡逻速度
    private Color originalSpriteColor;         // 原始精灵颜色
    private Coroutine hitEffectCoroutine;      // 受击效果协程

    // 敌人类型枚举
    public enum EnemyType
    {
        Basic,      // 基本敌人
        Fast,       // 快速敌人
        Tank,       // 坦克敌人
        Ranged,     // 远程敌人
        Boss        // Boss敌人
    }

    // AI状态枚举 - 与动画状态保持一致
    public enum AIState
    {
        Idle,       // 空闲状态
        Move,       // 移动状态 (包含Patrol和Chase)
        Attack,     // 攻击状态
        TakeDamage, // 受伤状态
        Dead        // 死亡状态
    }

    protected AIState currentState = AIState.Idle;
    protected AIState previousState = AIState.Idle;

    // 房间关联
    public int spawnRoomID = -1;

    // 事件
    public event System.Action<NetworkEnemy> OnEnemyDeath;
    

    private void Awake()
    {
        // 获取组件引用
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        animator = GetComponentInChildren<Animator>();
        animationController = GetComponent<EnemyAnimationController>();
        outlinable = GetComponentInChildren<Outlinable>();

        // 初始化状态
        currentHealth = maxHealth;
        
        // 初始化转向状态
        facingRight = defaultFacingRight;
        
        // 保存原始速度和颜色
        originalMoveSpeed = moveSpeed;
        originalPatrolSpeed = patrolSpeed;
        
        // 保存原始颜色（延迟到Start中，确保SpriteRenderer已初始化）
        
        // 自动设置失去目标范围（如果没有手动设置）
        if (loseTargetRange <= aggroRange)
        {
            loseTargetRange = aggroRange * 1.5f;
        }

        // 验证范围设置合理性
        ValidateRangeSettings();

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
        // 保存原始精灵颜色
        if (spriteRenderer != null)
        {
            originalSpriteColor = spriteRenderer.color;
        }
        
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

        // 检查PhotonView是否存在
        if (photonView == null)
        {
            Debug.LogError($"敌人 {name} 缺少PhotonView组件！");
            return;
        }

        if (photonView.IsMine)
        {
            // 主机负责AI逻辑
            UpdateAIState();
            ProcessAI();
        }
        else
        {
            // 客户端插值同步位置和旋转（仅在移动状态时）
            SyncMovement();
        }

        // 更新生命条
        UpdateHealthBar();
        
        // 更新Buff状态
        UpdateBuffs();
    }

    protected virtual void FixedUpdate()
    {
        if (isDead) return;

        // 检查PhotonView是否存在
        if (photonView == null)
        {
            Debug.LogError($"敌人 {name} 缺少PhotonView组件！");
            return;
        }

        if (!photonView.IsMine) return;

        // 移动逻辑现在在各状态的行为函数中处理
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

        // 优先使用新的难度配置系统
        if (difficultyConfig != null)
        {
            ApplyDifficultyConfig(difficultyConfig);
        }
        // 保留旧难度系统的兼容性
        else if (difficultySettings != null)
        {
#pragma warning disable CS0618 // 类型或成员已过时，但保留用于向后兼容
            maxHealth *= difficultySettings.healthMultiplier;
            attackDamage *= difficultySettings.damageMultiplier;
            moveSpeed *= difficultySettings.speedMultiplier;
            attackRange *= difficultySettings.attackRangeMultiplier;
            aggroRange *= difficultySettings.detectionRangeMultiplier;
            attackCooldown *= difficultySettings.attackCooldownMultiplier;
            dropRateModifier *= difficultySettings.dropRateMultiplier;
#pragma warning restore CS0618
        }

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

        // 新增：远程射程同样受难度影响
        if (enemyType == EnemyType.Ranged)
        {
            rangedAttackRange *= config.attackRangeMultiplier;
        }
        
        // 应用掉落设置
        dropRateModifier *= config.dropRateMultiplier;

        // 叠加倍率后重新校验范围有效性
        ValidateRangeSettings();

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
        // 寻找最近的玩家（包含范围限制）
        FindClosestPlayer();

        // 简化的AI状态切换逻辑
        switch (currentState)
        {
            case AIState.Idle:
                // 检测玩家进入仇恨范围，切换到移动状态
                if (targetPlayer != null)
                {
                    float distanceToPlayer = Vector2.Distance(transform.position, targetPlayer.position);
                    if (distanceToPlayer <= aggroRange)
                {
                        SetState(AIState.Move);
                    }
                }
                break;

            case AIState.Move:
                // 移动状态中，检查是否应该攻击或返回空闲
                if (targetPlayer != null)
                {
                    float distanceToPlayer = Vector2.Distance(transform.position, targetPlayer.position);
                    // 修改：远程使用 rangedAttackRange 作为触发范围
                    float triggerRange = enemyType == EnemyType.Ranged ? rangedAttackRange : attackRange;

                    if (distanceToPlayer <= triggerRange && Time.time >= lastAttackTime + attackCooldown)
                    {
                        SetState(AIState.Attack);
                    }
                    else if (distanceToPlayer > loseTargetRange)
                    {
                        // 玩家超出失去目标范围，清除目标并转为空闲
                        targetPlayer = null;
                        SetState(AIState.Idle);
                    }
                }
                else
                {
                    // 没有目标，转为空闲
                    SetState(AIState.Idle);
                }
                break;

            case AIState.Attack:
                // 攻击完成后，检查是否继续移动或返回空闲
                if (!isAttacking)
                {
                if (targetPlayer != null)
                {
                    float distanceToPlayer = Vector2.Distance(transform.position, targetPlayer.position);
                        if (distanceToPlayer <= loseTargetRange)
                    {
                            SetState(AIState.Move);
                        }
                        else
                        {
                            // 玩家超出范围，清除目标并转为空闲
                            targetPlayer = null;
                            SetState(AIState.Idle);
                    }
                }
                else
                {
                        SetState(AIState.Idle);
                    }
                }
                break;

            // TakeDamage状态已移除 - 受击时不再切换状态，继续原有行为

            case AIState.Dead:
                // 死亡状态不做处理
                break;
        }
    }

    /// <summary>
    /// 设置AI状态并触发动画
    /// </summary>
    protected virtual void SetState(AIState newState)
    {
        if (currentState == newState) return;
        
        previousState = currentState;
        currentState = newState;
        
        // 控制移动：只有在Move状态下才允许移动
        if (newState != AIState.Move && rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }
        
        // 同步动画状态
        if (animationController != null)
        {
            switch (newState)
            {
                case AIState.Idle:
                    animationController.SetIdle();
                    break;
                case AIState.Move:
                    animationController.SetMovement(moveSpeed);
                    break;
                case AIState.Attack:
                    animationController.TriggerAttack();
                    break;
                // TakeDamage动画现在在受击时直接触发
            case AIState.Dead:
                    animationController.TriggerDeath();
                break;
            }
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
                // 闲置状态
                break;

            case AIState.Move:
                // 移动状态，包含追逐和巡逻
                MoveBehavior();
                break;

            case AIState.Attack:
                // 攻击玩家
                AttackBehavior();
                break;

            // TakeDamage状态已移除 - 受击时继续执行原有AI行为

            case AIState.Dead:
                // 死亡状态不做处理
                break;
        }
    }

    /// <summary>
    /// 移动行为 - 整合了巡逻和追逐
    /// </summary>
    protected virtual void MoveBehavior()
    {
        // 只在移动状态下执行移动逻辑
        if (currentState != AIState.Move)
        {
            // 非移动状态下停止移动
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
            }
            return;
        }

        if (targetPlayer != null)
        {
            // 追逐玩家前再次检查距离
            float distanceToPlayer = Vector2.Distance(transform.position, targetPlayer.position);
            
            if (distanceToPlayer <= loseTargetRange)
            {
                if (enemyType == EnemyType.Ranged)
                {
                    // 远程逻辑：过近后撤，过远前压，处于带内悬停
                    if (distanceToPlayer < rangedKeepMinDistance)
                    {
                        Vector2 retreatDir = (transform.position - targetPlayer.position).normalized; // 后撤
                        rb.linearVelocity = retreatDir * moveSpeed;
                        FaceTarget(targetPlayer.position);
                    }
                    else if (distanceToPlayer > rangedAttackRange)
                    {
                        Vector2 approachDir = (targetPlayer.position - transform.position).normalized; // 前压
                        rb.linearVelocity = approachDir * moveSpeed;
                        FaceTarget(targetPlayer.position);
                    }
                    else
                    {
                        // 在[保持最小距离, 触发射击距离]带内：悬停并面向玩家
                        rb.linearVelocity = Vector2.zero;
                        FaceTarget(targetPlayer.position);
                    }
                }
                else
                {
                    // 原有近战/其他逻辑：持续接近
                    Vector2 direction = (targetPlayer.position - transform.position).normalized;
                    rb.linearVelocity = direction * moveSpeed;
                    FaceTarget(targetPlayer.position);
                }
            }
            else
            {
                // 超出范围，清除目标并停止移动
                targetPlayer = null;
                if (rb != null)
                {
                    rb.linearVelocity = Vector2.zero;
                }
            }
        }
        else
        {
            // 没有目标时的巡逻行为
            if (Random.value < 0.02f) // 2%概率改变方向
            {
                Vector2 randomDirection = new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)).normalized;
                rb.linearVelocity = randomDirection * patrolSpeed;
            }
            else if (Random.value < 0.005f) // 更小概率停下来
            {
                rb.linearVelocity = Vector2.zero;
            }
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
                rb.linearVelocity = Vector2.zero;
            }

            // 检查攻击冷却时间
            if (Time.time >= lastAttackTime + attackCooldown)
            {
                Debug.Log($"敌人 {name} 开始攻击玩家 {targetPlayer.name}，攻击类型: {enemyType}");

                // 在攻击开始瞬间转向目标
                FaceTargetForAttack(targetPlayer.position);

                // 执行攻击
                PerformAttack();
                lastAttackTime = Time.time;
            }
        }
        else
        {
            Debug.LogWarning($"敌人 {name} 在攻击状态但没有目标玩家");
            SetState(AIState.Idle);
        }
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

        // 仅当开启时才触发动画
        if (useAnimator)
        {
            if (animationController != null)
            {
                animationController.TriggerAttack();
            }
            else if (animator != null)
            {
                animator.SetTrigger("Attack");
            }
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
        if (useAnimator)
        {
            StartCoroutine(DelayedAttack("BasicAttack", attackRange, attackDamage, 0.4f));
        }
        else
        {
            // 无动画：立即结算近战伤害（在攻击范围内）
            TryApplyMeleeDamageInstant(attackRange, attackDamage);
        }
    }

    /// <summary>
    /// 快速敌人攻击 - 连续快速攻击
    /// </summary>
    protected virtual void PerformFastAttack()
    {
        // 快速敌人攻击范围稍小但伤害稍低
        float fastAttackRange = attackRange * 0.8f;
        float fastAttackDamage = attackDamage * 0.7f;

        if (useAnimator)
        {
            StartCoroutine(DelayedAttack("FastAttack", fastAttackRange, fastAttackDamage, 0.4f));
        }
        else
        {
            TryApplyMeleeDamageInstant(fastAttackRange, fastAttackDamage);
        }
    }

    /// <summary>
    /// 坦克敌人攻击 - 重型范围攻击
    /// </summary>
    protected virtual void PerformTankAttack()
    {
        // 坦克敌人攻击范围大伤害高但有延迟
        float tankAttackRange = attackRange * 1.5f;
        float tankAttackDamage = attackDamage * 1.5f;

        if (useAnimator)
        {
            StartCoroutine(DelayedAttack("TankAttack", tankAttackRange, tankAttackDamage, 0.4f));
        }
        else
        {
            TryApplyMeleeDamageInstant(tankAttackRange, tankAttackDamage);
        }
    }

    /// <summary>
    /// 远程敌人攻击 - 发射弹射物
    /// </summary>
    protected virtual void PerformRangedAttack()
    {
        if (targetPlayer == null) return;

        if (useAnimator)
        {
            StartCoroutine(PerformAnimationBasedRangedAttack());
        }
        else
        {
            Vector2 dir = (targetPlayer.position - transform.position).normalized;
            CreateProjectile(dir);
        }
    }
    
    /// <summary>
    /// 基于动画进度的远程攻击
    /// </summary>
    protected virtual IEnumerator PerformAnimationBasedRangedAttack()
    {
        Debug.Log($"开始基于动画的远程攻击");
        
        // 攻击期间强制停止移动
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }
        
        bool projectileFired = false;
        float timeoutDuration = 3f;
        float elapsedTime = 0f;
        float triggerProgress = 0.5f; // 动画中途发射
        
        while (elapsedTime < timeoutDuration && targetPlayer != null)
        {
            // 持续确保攻击期间不移动
            if (rb != null && rb.linearVelocity.magnitude > 0.1f)
            {
                rb.linearVelocity = Vector2.zero;
            }
            // 检查动画控制器是否存在
            if (animationController != null)
            {
                // 基于动画进度发射弹射物
                if (!projectileFired && animationController.IsAttackAnimationAtProgress(triggerProgress))
                {
                    Debug.Log($"动画进度达到 {triggerProgress}，发射弹射物");
                    Vector2 direction = (targetPlayer.position - transform.position).normalized;
                    CreateProjectile(direction);
                    projectileFired = true;
                }
                
                // 检查攻击动画是否完成
                if (projectileFired && animationController.IsAttackAnimationComplete())
                {
                    Debug.Log($"远程攻击动画完成");
                    break;
                }
            }
            else
            {
                // 没有动画控制器，使用时间延迟
                if (!projectileFired && elapsedTime >= triggerProgress)
                {
                    Debug.Log($"基于时间发射弹射物（无动画控制器）");
                    Vector2 direction = (targetPlayer.position - transform.position).normalized;
                    CreateProjectile(direction);
                    projectileFired = true;
                }
                
                if (projectileFired && elapsedTime >= 1f)
                {
                    break;
                }
            }
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        if (!projectileFired && targetPlayer != null)
        {
            Debug.LogWarning($"远程攻击超时未触发，强制执行");
            Vector2 direction = (targetPlayer.position - transform.position).normalized;
            CreateProjectile(direction);
        }
    }

    /// <summary>
    /// 简单的延迟攻击系统
    /// </summary>
    protected virtual IEnumerator DelayedAttack(string attackType, float range, float damage, float delayTime)
    {
        Debug.Log($"开始延迟攻击: {attackType}, 延迟: {delayTime}秒, 目标: {(targetPlayer != null ? targetPlayer.name : "无")}");
        
        // 攻击期间停止移动
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }
        
        // 等待延迟时间
        yield return new WaitForSeconds(delayTime);
        
        // 检查目标是否仍然存在且在范围内
        if (targetPlayer != null)
        {
            float distanceToTarget = Vector2.Distance(transform.position, targetPlayer.position);
            Debug.Log($"延迟后检查距离: {distanceToTarget}, 攻击范围: {range}");
            
            if (distanceToTarget <= range)
            {
                Debug.Log($"目标在范围内，执行攻击: {attackType}");
                CreateInstantAttackTrigger(attackType, range, damage);
            }
            else
            {
                Debug.Log($"目标超出攻击范围，取消攻击: {attackType}, 距离: {distanceToTarget}, 范围: {range}");
            }
        }
        else
        {
            Debug.Log($"目标丢失，取消攻击: {attackType}");
        }
        
        Debug.Log($"延迟攻击处理完成: {attackType}");
    }

    /// <summary>
    /// 基于动画进度的攻击系统
    /// </summary>
    protected virtual IEnumerator PerformAnimationBasedAttack(string attackType, float range, float damage, float triggerProgress)
    {
        Debug.Log($"开始基于动画的攻击: {attackType}, 触发进度: {triggerProgress}");
        
        // 攻击期间强制停止移动
        Vector2 originalVelocity = rb != null ? rb.linearVelocity : Vector2.zero;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }
        
        bool attackTriggered = false;
        float timeoutDuration = 3f; // 防止无限等待
        float elapsedTime = 0f;
        
        while (elapsedTime < timeoutDuration)
        {
            // 持续确保攻击期间不移动
            if (rb != null && rb.linearVelocity.magnitude > 0.1f)
            {
                rb.linearVelocity = Vector2.zero;
            }
            // 检查动画控制器是否存在
            if (animationController != null)
            {
                // 基于动画进度触发攻击
                if (!attackTriggered && animationController.IsAttackAnimationAtProgress(triggerProgress))
                {
                    Debug.Log($"动画进度达到 {triggerProgress}，触发攻击");
                    CreateInstantAttackTrigger(attackType, range, damage);
                    attackTriggered = true;
                }
                
                // 检查攻击动画是否完成
                if (attackTriggered && animationController.IsAttackAnimationComplete())
                {
                    Debug.Log($"攻击动画完成: {attackType}");
                    break;
                }
            }
            else
            {
                // 没有动画控制器，使用时间延迟
                if (!attackTriggered && elapsedTime >= triggerProgress)
                {
                    Debug.Log($"基于时间触发攻击（无动画控制器）");
                    CreateInstantAttackTrigger(attackType, range, damage);
                    attackTriggered = true;
                }
                
                if (attackTriggered && elapsedTime >= 1f)
                {
                    break;
                }
            }
            
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        
        if (!attackTriggered)
        {
            Debug.LogWarning($"攻击 {attackType} 超时未触发，强制执行");
            CreateInstantAttackTrigger(attackType, range, damage);
        }
    }
    
    /// <summary>
    /// 创建即时攻击触发器（不需要持续时间）
    /// </summary>
    protected virtual void CreateInstantAttackTrigger(string attackType, float range, float damage)
    {
        Debug.Log($"创建即时攻击触发器: {attackType}, 范围: {range}, 伤害: {damage}");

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

        Debug.Log($"即时攻击触发器初始化完成，玩家层级: {playerLayer.value}");

        // 添加视觉效果
        CreateAttackWarningEffect(attackTrigger, range);

        // 短暂延迟后销毁触发器
        StartCoroutine(DestroyAttackTriggerAfterDelay(attackTrigger, 0.3f));
    }
    
    /// <summary>
    /// 延迟销毁攻击触发器
    /// </summary>
    protected virtual IEnumerator DestroyAttackTriggerAfterDelay(GameObject attackTrigger, float delay)
    {
        yield return new WaitForSeconds(delay);
        
        if (attackTrigger != null)
        {
            Debug.Log($"销毁攻击触发器: {attackTrigger.name}");
            Destroy(attackTrigger);
        }
    }

    /// <summary>
    /// 创建攻击触发器协程（旧版本，保留兼容性）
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
        // 优先使用网络实例化，确保跨客户端同步与销毁
        if (PhotonNetwork.IsConnected)
        {
            // 修正路径：将投射物预制体放在 Resources/Prefabs/Enemy/EnemyProjectile.prefab
            // 预制体需包含：SpriteRenderer、Rigidbody2D、Collider2D(Trigger)、EnemyProjectile、PhotonView
            GameObject projectile = null;
            try
            {
                projectile = PhotonNetwork.Instantiate("Prefabs/Enemy/EnemyProjectile", transform.position, Quaternion.identity, 0);
                Debug.Log($"[EnemyProjectile] 成功创建网络子弹，ViewID: {projectile.GetComponent<PhotonView>()?.ViewID}");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[EnemyProjectile] PhotonNetwork.Instantiate 失败，回退本地创建: {e.Message}");
            }

            if (projectile != null)
            {
                PhotonView pv = projectile.GetComponent<PhotonView>();
                if (pv != null)
                {
                    pv.RPC("RPC_Init", RpcTarget.All, direction.x, direction.y, attackDamage, photonView.ViewID, (int)playerLayer, projectileSpeed);
                    return;
                }
                else
                {
                    // 预制体缺少PhotonView，回退本地初始化
                    var comp = projectile.GetComponent<EnemyProjectile>();
                    if (comp != null)
                    {
                        comp.Initialize(direction, attackDamage, photonView.ViewID, playerLayer, projectileSpeed);
                        return;
                    }
                }
            }
        }

        // 本地回退：程序化创建（仅用于无预制体时）
        GameObject localProjectile = new GameObject("EnemyProjectile");
        localProjectile.transform.position = transform.position;

        SpriteRenderer projectileRenderer = localProjectile.AddComponent<SpriteRenderer>();
        Texture2D bulletTexture = CreateBulletTexture();
        Sprite bulletSprite = Sprite.Create(bulletTexture, new Rect(0, 0, bulletTexture.width, bulletTexture.height), Vector2.one * 0.5f);
        projectileRenderer.sprite = bulletSprite;
        projectileRenderer.color = Color.red;

        CircleCollider2D projectileCollider = localProjectile.AddComponent<CircleCollider2D>();
        projectileCollider.isTrigger = true;
        projectileCollider.radius = 0.2f;

        Rigidbody2D projectileRb = localProjectile.AddComponent<Rigidbody2D>();
        projectileRb.gravityScale = 0f;

        EnemyProjectile projectileComponent = localProjectile.AddComponent<EnemyProjectile>();
        projectileComponent.Initialize(direction, attackDamage, photonView.ViewID, playerLayer, projectileSpeed);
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
    /// 旋转朝向目标点（已弃用，使用FaceTarget替代）
    /// </summary>
    [System.Obsolete("使用FaceTarget方法替代，支持2D翻转和3D旋转")]
    protected void RotateTowards(Vector3 target)
    {
        // 转发到新的转向系统
        FaceTarget(target);
    }

    /// <summary>
    /// 查找最近的玩家（只在有效范围内）
    /// </summary>
    protected void FindClosestPlayer()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        float closestDistance = Mathf.Infinity;
        Transform closestPlayer = null;

        // 根据当前状态确定搜索范围
        float searchRange = currentState == AIState.Idle ? aggroRange : loseTargetRange;

        foreach (GameObject player in players)
        {
            float distance = Vector2.Distance(transform.position, player.transform.position);
            
            // 只考虑在搜索范围内的玩家
            if (distance <= searchRange && distance < closestDistance)
            {
                closestDistance = distance;
                closestPlayer = player.transform;
            }
        }

        // 如果当前有目标但新的最近玩家为null，检查当前目标是否仍在范围内
        if (closestPlayer == null && targetPlayer != null)
        {
            float currentTargetDistance = Vector2.Distance(transform.position, targetPlayer.position);
            if (currentTargetDistance <= searchRange)
            {
                // 当前目标仍在范围内，保持追踪
                return;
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
            healthBar.value = healthPercent;
        }
    }

    /// <summary>
    /// 客户端移动同步
    /// </summary>
    private void SyncMovement()
    {
        // 只在移动状态时执行位置同步
        if (currentState == AIState.Move)
    {
        syncTime += Time.deltaTime;

        // 插值同步位置和旋转
        transform.position = Vector3.Lerp(transform.position, networkPosition, syncTime / syncDelay);
        transform.rotation = Quaternion.Lerp(transform.rotation, networkRotation, syncTime / syncDelay);
        }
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
            // 不切换状态，继续当前行为但应用减速效果
            // 触发受伤动画（通过动画控制器）
            if (animationController != null)
            {
                animationController.TriggerTakeDamage();
            }
            
            // 应用减速效果
            ApplySlowDownEffect();
            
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
            // 检查攻击者是否在合理范围内
            float distanceToAttacker = Vector2.Distance(transform.position, attackerView.transform.position);
            
            if (distanceToAttacker <= loseTargetRange * 2f) // 扩大一些范围以应对受伤反应
        {
            // 设置目标为攻击者
            targetPlayer = attackerView.transform;

                // 转为移动状态，提高警觉
                SetState(AIState.Move);
                
            // 受到攻击后提高索敌范围，但不超过失去目标范围
            if (aggroRange < loseTargetRange)
            {
                    aggroRange = Mathf.Min(aggroRange * 1.2f, loseTargetRange * 0.8f);
            }
            }
            // 如果攻击者距离太远，不设置为目标，避免无限追踪
        }
    }

    /// <summary>
    /// 敌人死亡
    /// </summary>
    protected virtual void Die(int killerViewID)
    {
        if (isDead) return;

        isDead = true;
        SetState(AIState.Dead);

        // 清理buff效果
        ClearAllBuffs();

        // 禁用碰撞
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            col.enabled = false;
        }

        // 停止移动
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }

        // 播放死亡动画
        if (animationController != null)
        {
            animationController.TriggerDeath();
        }
        // 兼容旧的动画系统
        // else if (animator != null)
        // {
        //     animator.SetTrigger("Die");
        // }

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
        // 播放受击动画
        if (animationController != null)
        {
            animationController.TriggerTakeDamage();
        }
        
        // 播放受击音效
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayRandomEnemyHitSound();
        }

        // 注意：受击视觉效果现在由buff系统处理
    }

    /// <summary>
    /// 延迟销毁
    /// </summary>
    protected virtual IEnumerator DelayedDestroy()
    {
        if (spriteRenderer != null)
        {
            // 敌人死亡精灵动画 慢慢淡化
            Color originalColor = spriteRenderer.color;
            float fadeTime = 1f;
            
            for (float t = 0; t < fadeTime; t += Time.deltaTime)
            {
                float progress = t / fadeTime; // 确保progress从0到1
                
                // 透明度渐变
                Color currentColor = Color.Lerp(originalColor, Color.clear, progress);
                spriteRenderer.color = currentColor;
                //outline外轮廓
                outlinable.OutlineParameters.Color = currentColor;

                
                yield return null;
            }
            
            // 确保最终状态
            spriteRenderer.color = Color.clear;
        }
        
        // 等待一小段时间再销毁
        yield return new WaitForSeconds(0.5f);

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

            spriteRenderer.color = Color.gray;

            // 等待一小段时间
            yield return new WaitForSeconds(0.2f);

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
            // 只在移动状态时同步位置，始终同步状态和生命值
            if (currentState == AIState.Move)
            {
            stream.SendNext(transform.position);
            stream.SendNext(transform.rotation);
            }
            else
            {
                // 非移动状态发送当前位置作为静态位置
                stream.SendNext(transform.position);
                stream.SendNext(transform.rotation);
            }
            stream.SendNext(currentHealth);
            stream.SendNext((int)currentState);
            
            // 同步精灵朝向状态（仅在使用翻转模式时）
            if (useFlip)
            {
                stream.SendNext(facingRight);
            }
        }
        else
        {
            // 接收数据
            Vector3 receivedPosition = (Vector3)stream.ReceiveNext();
            Quaternion receivedRotation = (Quaternion)stream.ReceiveNext();
            currentHealth = (float)stream.ReceiveNext();
            AIState receivedState = (AIState)stream.ReceiveNext();

            // 只在移动状态时更新位置插值
            if (receivedState == AIState.Move)
            {
                networkPosition = receivedPosition;
                networkRotation = receivedRotation;
            syncDelay = Mathf.Max(0.1f, Mathf.Abs((float)(PhotonNetwork.Time - info.SentServerTime)) * 2f);
            syncTime = 0f;
            }
            // 非移动状态下不同步位置，保持当前位置

            // 如果状态改变，更新本地状态
            if (currentState != receivedState)
            {
                SetState(receivedState);
            }
            
            // 同步精灵朝向状态（仅在使用翻转模式时）
            if (useFlip)
            {
                bool receivedFacingRight = (bool)stream.ReceiveNext();
                if (facingRight != receivedFacingRight)
                {
                    facingRight = receivedFacingRight;
                    ApplyFacingDirection();
                }
            }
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

    #region 转向系统

    /// <summary>
    /// 朝向目标位置
    /// </summary>
    public void FaceTarget(Vector3 targetPosition)
    {
        Vector3 direction = targetPosition - transform.position;
        FaceDirection(direction);
    }

    /// <summary>
    /// 攻击时的专用转向方法（忽略状态限制）
    /// </summary>
    private void FaceTargetForAttack(Vector3 targetPosition)
    {
        Vector3 direction = targetPosition - transform.position;
        if (direction.x == 0) return;

        bool shouldFaceRight = direction.x > 0;

        if (useRotation)
        {
            // 使用3D风格的整体旋转
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
        }
        else if (useFlip)
        {
            // 使用2D风格的精灵翻转
            if (shouldFaceRight != facingRight)
            {
                Flip();
            }
        }
    }

    /// <summary>
    /// 朝向指定方向（仅在允许的状态下执行）
    /// </summary>
    public void FaceDirection(Vector3 direction)
    {
        // 只在移动状态时允许转向，攻击状态下禁止持续转向
        if (currentState != AIState.Move) return;
        
        if (direction.x == 0) return; // 没有水平方向，不需要转向

        bool shouldFaceRight = direction.x > 0;

        if (useRotation)
        {
            // 使用3D风格的整体旋转
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
        }
        else if (useFlip)
        {
            // 使用2D风格的精灵翻转
            if (shouldFaceRight != facingRight)
            {
                Flip();
            }
        }
    }

    /// <summary>
    /// 翻转精灵
    /// </summary>
    private void Flip()
    {
        facingRight = !facingRight;
        ApplyFacingDirection();
    }
    
    /// <summary>
    /// 应用朝向方向到精灵渲染器（不触发网络同步）
    /// </summary>
    private void ApplyFacingDirection()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = !facingRight;
        }
        else
        {
            // 如果没有SpriteRenderer，使用transform缩放
            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * (facingRight ? 1 : -1);
            transform.localScale = scale;
        }
    }

    /// <summary>
    /// 检查是否面向目标
    /// </summary>
    public bool IsFacingTarget(Vector3 targetPosition)
    {
        Vector3 direction = targetPosition - transform.position;
        if (direction.x == 0) return true;

        bool targetIsRight = direction.x > 0;
        return facingRight == targetIsRight;
    }

    #endregion

    #region 范围计算辅助方法

    /// <summary>
    /// 获取当前有效攻击范围（考虑敌人类型修正）
    /// </summary>
    public float GetEffectiveAttackRange()
    {
        switch (enemyType)
        {
            case EnemyType.Fast:
                return attackRange * 0.8f;
            case EnemyType.Tank:
                return attackRange * 1.5f;
            case EnemyType.Ranged:
                return rangedAttackRange; // 新增
            default:
                return attackRange;
        }
    }

    /// <summary>
    /// 获取当前有效索敌范围
    /// </summary>
    public float GetEffectiveAggroRange()
    {
        return aggroRange;
    }

    /// <summary>
    /// 获取失去目标范围
    /// </summary>
    public float GetLoseTargetRange()
    {
        return loseTargetRange;
    }

    #endregion

    #region Buff系统

    /// <summary>
    /// 应用减速效果
    /// </summary>
    private void ApplySlowDownEffect()
    {
        // 设置减速状态
        isSlowedDown = true;
        slowDownEndTime = Time.time + slowDownDuration;
        
        // 应用减速
        moveSpeed = originalMoveSpeed * slowDownMultiplier;
        patrolSpeed = originalPatrolSpeed * slowDownMultiplier;
        
        // 停止旧的受击效果协程
        if (hitEffectCoroutine != null)
        {
            StopCoroutine(hitEffectCoroutine);
        }
        
        // 启动新的受击效果
        hitEffectCoroutine = StartCoroutine(HitSlowDownEffect());
    }

    /// <summary>
    /// 受击减速和变红效果
    /// </summary>
    private IEnumerator HitSlowDownEffect()
    {
        if (spriteRenderer != null)
        {
            // 立即变红
            spriteRenderer.color = Color.red;
            
            Debug.Log($"敌人 {name} 受击减速：速度 {originalMoveSpeed} -> {moveSpeed}，持续 {slowDownDuration} 秒");
            
            // 等待减速持续时间
            while (Time.time < slowDownEndTime)
            {
                yield return null;
            }
            
            // 恢复速度
            RestoreOriginalSpeed();
            
            // 快速恢复颜色
            float elapsed = 0f;
            
            while (elapsed < colorRestoreSpeed)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / colorRestoreSpeed;
                spriteRenderer.color = Color.Lerp(Color.red, originalSpriteColor, t);
                yield return null;
            }
            
            // 确保完全恢复到原始颜色
            spriteRenderer.color = originalSpriteColor;
            
            Debug.Log($"敌人 {name} 受击效果结束，速度恢复到 {moveSpeed}");
        }
        else
        {
            // 如果没有SpriteRenderer，等待时间后直接恢复速度
            yield return new WaitForSeconds(slowDownDuration);
            RestoreOriginalSpeed();
        }
        
        hitEffectCoroutine = null;
    }

    /// <summary>
    /// 恢复原始速度
    /// </summary>
    private void RestoreOriginalSpeed()
    {
        isSlowedDown = false;
        moveSpeed = originalMoveSpeed;
        patrolSpeed = originalPatrolSpeed;
    }

    /// <summary>
    /// 更新Buff状态（在Update中调用）
    /// </summary>
    private void UpdateBuffs()
    {
        // 检查减速是否到期
        if (isSlowedDown && Time.time >= slowDownEndTime)
        {
            RestoreOriginalSpeed();
            
            // 如果受击效果协程还在运行，让它知道时间到了
            if (hitEffectCoroutine != null)
            {
                StopCoroutine(hitEffectCoroutine);
                hitEffectCoroutine = null;
                
                // 恢复颜色
                if (spriteRenderer != null)
                {
                    spriteRenderer.color = originalSpriteColor;
                }
            }
        }
    }

    /// <summary>
    /// 清理所有buff效果（用于死亡或重置）
    /// </summary>
    private void ClearAllBuffs()
    {
        // 停止减速效果
        if (hitEffectCoroutine != null)
        {
            StopCoroutine(hitEffectCoroutine);
            hitEffectCoroutine = null;
        }
        
        // 恢复原始状态
        RestoreOriginalSpeed();
        
        // 恢复原始颜色
        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalSpriteColor;
        }
    }

    /// <summary>
    /// 获取当前是否处于减速状态（调试用）
    /// </summary>
    public bool IsSlowedDown()
    {
        return isSlowedDown;
    }

    /// <summary>
    /// 获取当前移动速度倍数（调试用）
    /// </summary>
    public float GetCurrentSpeedMultiplier()
    {
        if (originalMoveSpeed > 0)
        {
            return moveSpeed / originalMoveSpeed;
        }
        return 1f;
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 验证范围设置的合理性
    /// </summary>
    private void ValidateRangeSettings()
    {
        // 按类型选择有效的攻击触发范围
        float attackTriggerRange = (enemyType == EnemyType.Ranged) ? rangedAttackRange : attackRange;

        // 确保攻击范围 < 索敌范围 < 失去目标范围
        if (attackTriggerRange > aggroRange)
        {
            Debug.LogWarning($"敌人 {name}: 攻击触发范围({attackTriggerRange}) 大于索敌范围({aggroRange})，自动调整");
            aggroRange = attackTriggerRange * 1.2f;
        }

        if (aggroRange > loseTargetRange)
        {
            Debug.LogWarning($"敌人 {name}: 索敌范围({aggroRange}) 大于失去目标范围({loseTargetRange})，自动调整");
            loseTargetRange = aggroRange * 1.5f;
        }

        // 确保最小范围值合理
        if (attackRange < 1f)
        {
            Debug.LogWarning($"敌人 {name}: 攻击范围过小({attackRange})，调整为1.0");
            attackRange = 1f;
        }

            if (enemyType == EnemyType.Ranged && rangedAttackRange < 2f)
    {
        Debug.LogWarning($"敌人 {name}: 远程攻击范围过小({rangedAttackRange})，调整为2.0");
        rangedAttackRange = 2f;
    }

    // 维持原有：最小索敌范围校验
    if (aggroRange < 2f)
    {
        Debug.LogWarning($"敌人 {name}: 索敌范围过小({aggroRange})，调整为2.0");
        aggroRange = 2f;
    }

    // 保证远程保持距离小于触发射击距离，避免逻辑冲突
    if (enemyType == EnemyType.Ranged && rangedKeepMinDistance >= rangedAttackRange)
    {
        rangedKeepMinDistance = Mathf.Max(1f, rangedAttackRange * 0.7f);
    }
}

    /// <summary>
    /// 强制清除目标（用于调试或特殊情况）
    /// </summary>
    public void ClearTarget()
    {
        targetPlayer = null;
        if (currentState == AIState.Move || currentState == AIState.Attack)
        {
            SetState(AIState.Idle);
        }
    }

    #endregion

    #region Gizmos可视化

    /// <summary>
    /// 在Scene视图中绘制范围
    /// </summary>
    private void OnDrawGizmosSelected()
    {
        if (!showRanges) return;

        Vector3 position = transform.position;

        // 攻击范围 - 红色（显示有效攻击范围）
        if (showAttackRange)
        {
            Gizmos.color = Color.red;
            DrawWireCircle(position, GetEffectiveAttackRange());
        }

        // 索敌范围 - 黄色
        if (showAggroRange)
        {
            Gizmos.color = Color.yellow;
            DrawWireCircle(position, aggroRange);
        }

        // 失去目标范围 - 灰色
        if (showLoseTargetRange)
        {
            Gizmos.color = Color.gray;
            DrawWireCircle(position, loseTargetRange);
        }
    }

    /// <summary>
    /// 绘制线框圆形
    /// </summary>
    private void DrawWireCircle(Vector3 center, float radius)
    {
        int segments = 32;
        float angleStep = 360f / segments;
        Vector3 prevPoint = center + new Vector3(radius, 0, 0);

        for (int i = 1; i <= segments; i++)
        {
            float angle = angleStep * i * Mathf.Deg2Rad;
            Vector3 newPoint = center + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0);
            Gizmos.DrawLine(prevPoint, newPoint);
            prevPoint = newPoint;
        }
    }

    /// <summary>
    /// 运行时显示范围（可选）
    /// </summary>
    private void OnDrawGizmos()
    {
        if (!showRanges || !Application.isPlaying) return;

        Vector3 position = transform.position;

        // 当有目标时，用更明亮的颜色显示攻击范围
        if (targetPlayer != null && showAttackRange)
        {
            Gizmos.color = new Color(1f, 0f, 0f, 0.3f); // 半透明红色
            Gizmos.DrawSphere(position, GetEffectiveAttackRange());
        }
    }

    #endregion

    private void TryApplyMeleeDamageInstant(float range, float damage)
    {
        if (targetPlayer == null) return;
        float distance = Vector2.Distance(transform.position, targetPlayer.position);
        if (distance <= range)
        {
            PhotonView playerView = targetPlayer.GetComponent<PhotonView>();
            if (playerView != null)
            {
                photonView.RPC("DealDamageRPC", RpcTarget.All, playerView.ViewID, damage);
            }
        }
    }
}