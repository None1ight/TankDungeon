using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using UnityEngine.UI;

/// <summary>
/// 网络敌人基类 - 处理敌人基础行为、属性和网络同步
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
    public Image healthBar;
    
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
                        currentState = AIState.Attack;
                    }
                    else if (distanceToPlayer > aggroRange * 1.5f)
                    {
                        // 玩家逃出扩展仇恨范围
                        currentState = AIState.Idle;
                    }
                }
                else
                {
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
        if (targetPlayer != null && Time.time >= lastAttackTime + attackCooldown)
        {
            // 执行攻击
            PerformAttack();
            lastAttackTime = Time.time;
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
        // 基础攻击实现 - 可在子类中重写为不同攻击类型
        
        // 播放攻击动画
        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }
        
        // 伤害检测
        Collider2D[] hitPlayers = Physics2D.OverlapCircleAll(transform.position, attackRange, playerLayer);
        
        foreach (var hit in hitPlayers)
        {
            // 尝试获取玩家控制器并造成伤害
            PlayerController playerController = hit.GetComponent<PlayerController>();
            if (playerController != null)
            {
                // 通过RPC同步伤害
                photonView.RPC("DealDamageRPC", RpcTarget.All, hit.gameObject.GetPhotonView().ViewID, attackDamage);
            }
        }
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
            healthBar.fillAmount = healthPercent;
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
            PlayerController player = targetView.GetComponent<PlayerController>();
            if (player != null)
            {
                player.TakeDamage(damageAmount);
            }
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
            
            // 提高仇恨范围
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