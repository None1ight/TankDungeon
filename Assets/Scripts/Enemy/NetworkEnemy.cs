using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;

public class NetworkEnemy : MonoBehaviourPun, IPunObservable
{
    [Header("敌人基础属性")]
    public float maxHealth = 100f;
    public float currentHealth;
    public float moveSpeed = 3f;
    public float damage = 20f;
    public float attackRange = 2f;
    public float detectionRange = 8f;
    
    [Header("敌人类型")]
    public EnemyType enemyType = EnemyType.Basic;
    
    [Header("AI设置")]
    public float attackCooldown = 1f;
    public bool canMove = true;
    public bool canAttack = true;
    
    [Header("视觉效果")]
    public GameObject deathEffect;
    public GameObject hitEffect;
    public SpriteRenderer spriteRenderer;
    
    [Header("网络同步设置")]
    public float syncInterval = 0.1f; // 同步间隔
    public float positionThreshold = 0.1f; // 位置变化阈值
    public float rotationThreshold = 5f; // 旋转变化阈值
    
    // 网络同步变量
    private Vector3 networkPosition;
    private Quaternion networkRotation;
    private float networkHealth;
    private EnemyState networkState;
    private bool networkIsDead;
    
    // 本地变量
    protected Transform target;
    protected Rigidbody2D rb;
    protected float lastAttackTime;
    protected bool isDead = false;
    protected EnemyState currentState = EnemyState.Idle;
    
    // 网络同步时间控制
    private float lastSyncTime = 0f;
    private Vector3 lastSyncedPosition;
    private Quaternion lastSyncedRotation;
    private float lastSyncedHealth;
    private EnemyState lastSyncedState;
    
    // 难度调节区域 - 用于后续游戏难度提升
    [System.Serializable]
    public class DifficultySettings
    {
        [Header("基础属性调节")]
        public float healthMultiplier = 1f;
        public float damageMultiplier = 1f;
        public float speedMultiplier = 1f;
        public float attackRangeMultiplier = 1f;
        public float detectionRangeMultiplier = 1f;
        
        [Header("AI行为调节")]
        public float attackCooldownMultiplier = 1f;
        public bool enableAdvancedAI = false;
        public bool enableGroupBehavior = false;
        public bool enableRetreatBehavior = false;
        
        [Header("特殊能力调节")]
        public bool enableRangedAttack = false;
        public bool enableShieldAbility = false;
        public bool enableTeleportAbility = false;
        public bool enableSummonAbility = false;
        
        [Header("掉落奖励调节")]
        public float dropRateMultiplier = 1f;
        public bool enableRareDrops = false;
        public bool enableBossDrops = false;
    }
    
    public DifficultySettings difficultySettings = new DifficultySettings();
    
    public enum EnemyType
    {
        Basic,
        Fast,
        Tank,
        Ranged,
        Boss
    }
    
    public enum EnemyState
    {
        Idle,
        Patrol,
        Chase,
        Attack,
        Dead
    }
    
    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        currentHealth = maxHealth;
        
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }
        
        // 初始化网络同步变量
        networkPosition = transform.position;
        networkRotation = transform.rotation;
        networkHealth = currentHealth;
        networkState = currentState;
        networkIsDead = isDead;
    }
    
    protected virtual void Start()
    {
        // 应用难度设置
        ApplyDifficultySettings();
        
        // 寻找最近的玩家作为目标
        FindTarget();
    }
    
    protected virtual void Update()
    {
        if (isDead) return;
        
        // 🔧 网络同步处理
        if (photonView.IsMine)
        {
            // 主控端：更新AI逻辑
            UpdateState();
            UpdateBehavior();
            
            // 检查是否需要同步
            if (Time.time - lastSyncTime >= syncInterval)
            {
                CheckForSync();
            }
        }
        else
        {
            // 非主控端：平滑插值到网络位置
            SmoothInterpolate();
        }
    }
    
    /// <summary>
    /// 应用难度设置
    /// </summary>
    public virtual void ApplyDifficultySettings()
    {
        maxHealth *= difficultySettings.healthMultiplier;
        currentHealth = maxHealth;
        damage *= difficultySettings.damageMultiplier;
        moveSpeed *= difficultySettings.speedMultiplier;
        attackRange *= difficultySettings.attackRangeMultiplier;
        detectionRange *= difficultySettings.detectionRangeMultiplier;
        attackCooldown *= difficultySettings.attackCooldownMultiplier;
        
        Debug.Log($"敌人难度设置应用 - 类型: {enemyType}, 生命值: {maxHealth}, 伤害: {damage}");
    }
    
    /// <summary>
    /// 检查是否需要同步
    /// </summary>
    private void CheckForSync()
    {
        bool needsSync = false;
        
        // 检查位置变化
        if (Vector3.Distance(transform.position, lastSyncedPosition) > positionThreshold)
        {
            networkPosition = transform.position;
            needsSync = true;
        }
        
        // 检查旋转变化
        if (Quaternion.Angle(transform.rotation, lastSyncedRotation) > rotationThreshold)
        {
            networkRotation = transform.rotation;
            needsSync = true;
        }
        
        // 检查生命值变化
        if (Mathf.Abs(currentHealth - lastSyncedHealth) > 0.1f)
        {
            networkHealth = currentHealth;
            needsSync = true;
        }
        
        // 检查状态变化
        if (currentState != lastSyncedState)
        {
            networkState = currentState;
            needsSync = true;
        }
        
        // 检查死亡状态变化
        if (isDead != networkIsDead)
        {
            networkIsDead = isDead;
            needsSync = true;
        }
        
        if (needsSync)
        {
            lastSyncTime = Time.time;
            lastSyncedPosition = transform.position;
            lastSyncedRotation = transform.rotation;
            lastSyncedHealth = currentHealth;
            lastSyncedState = currentState;
        }
    }
    
    /// <summary>
    /// 平滑插值
    /// </summary>
    private void SmoothInterpolate()
    {
        // 位置插值
        transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 10f);
        
        // 旋转插值
        transform.rotation = Quaternion.Lerp(transform.rotation, networkRotation, Time.deltaTime * 10f);
        
        // 生命值插值
        currentHealth = Mathf.Lerp(currentHealth, networkHealth, Time.deltaTime * 5f);
        
        // 状态同步
        currentState = networkState;
        isDead = networkIsDead;
    }
    
    /// <summary>
    /// 网络同步接口实现
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 发送数据
            stream.SendNext(networkPosition);
            stream.SendNext(networkRotation);
            stream.SendNext(networkHealth);
            stream.SendNext((int)networkState);
            stream.SendNext(networkIsDead);
        }
        else
        {
            // 接收数据
            networkPosition = (Vector3)stream.ReceiveNext();
            networkRotation = (Quaternion)stream.ReceiveNext();
            networkHealth = (float)stream.ReceiveNext();
            networkState = (EnemyState)stream.ReceiveNext();
            networkIsDead = (bool)stream.ReceiveNext();
        }
    }
    
    protected virtual void UpdateState()
    {
        if (target == null)
        {
            FindTarget();
            if (target == null)
            {
                currentState = EnemyState.Idle;
                return;
            }
        }
        
        float distanceToTarget = Vector2.Distance(transform.position, target.position);
        
        switch (currentState)
        {
            case EnemyState.Idle:
                if (distanceToTarget <= detectionRange)
                {
                    currentState = EnemyState.Chase;
                }
                break;
                
            case EnemyState.Chase:
                if (distanceToTarget <= attackRange)
                {
                    currentState = EnemyState.Attack;
                }
                else if (distanceToTarget > detectionRange)
                {
                    currentState = EnemyState.Idle;
                }
                break;
                
            case EnemyState.Attack:
                if (distanceToTarget > attackRange)
                {
                    currentState = EnemyState.Chase;
                }
                break;
        }
    }
    
    protected virtual void UpdateBehavior()
    {
        switch (currentState)
        {
            case EnemyState.Idle:
                HandleIdle();
                break;
            case EnemyState.Chase:
                HandleChase();
                break;
            case EnemyState.Attack:
                HandleAttack();
                break;
        }
    }
    
    protected virtual void HandleIdle()
    {
        rb.velocity = Vector2.zero;
    }
    
    protected virtual void HandleChase()
    {
        if (!canMove || target == null) return;
        
        Vector2 direction = (target.position - transform.position).normalized;
        rb.velocity = direction * moveSpeed;
        
        if (direction.x != 0)
        {
            transform.localScale = new Vector3(Mathf.Sign(direction.x), 1, 1);
        }
    }
    
    protected virtual void HandleAttack()
    {
        if (!canAttack || target == null) return;
        
        rb.velocity = Vector2.zero;
        
        if (Time.time >= lastAttackTime + attackCooldown)
        {
            Attack();
            lastAttackTime = Time.time;
        }
    }
    
    protected virtual void Attack()
    {
        if (target != null)
        {
            PlayerController player = target.GetComponent<PlayerController>();
            if (player != null)
            {
                player.TakeDamage(damage);
            }
        }
    }
    /// <summary>
    /// 受伤
    /// </summary>
    /// <param name="damage"> 伤害值 </param>
    /// <param name="shooterID"> 射击者ID </param>
    [PunRPC]
    public virtual void TakeDamage(float damage, int shooterID = -1)
    {
        if (isDead) return;
        
        currentHealth -= damage;
        
        if (hitEffect != null)
        {
            Instantiate(hitEffect, transform.position, Quaternion.identity);
        }
        
        StartCoroutine(FlashRed());
        AudioManager.Instance?.PlaySound("EnemyHit");
        
        if (currentHealth <= 0)
        {
            Die(shooterID);
        }
    }
    
    [PunRPC]
    protected virtual void Die(int killerID = -1)
    {
        isDead = true;
        currentState = EnemyState.Dead;
        
        if (deathEffect != null)
        {
            Instantiate(deathEffect, transform.position, Quaternion.identity);
        }
        
        AudioManager.Instance?.PlaySound("EnemyDeath");
        
        if (killerID != -1)
        {
            GameManager.Instance?.EnemyKilled();
        }
        
        DropLoot();
        
        // 网络销毁
        if (photonView.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }
    
    protected virtual void DropLoot()
    {
        float dropChance = Random.Range(0f, 1f) * difficultySettings.dropRateMultiplier;
        if (dropChance < 0.3f)
        {
            // 掉落逻辑
        }
    }
    
    protected virtual void FindTarget()
    {
        PlayerController[] players = FindObjectsOfType<PlayerController>();
        float closestDistance = float.MaxValue;
        
        foreach (var player in players)
        {
            if (player.isAlive)
            {
                float distance = Vector2.Distance(transform.position, player.transform.position);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    target = player.transform;
                }
            }
        }
    }
    
    protected virtual IEnumerator FlashRed()
    {
        if (spriteRenderer != null)
        {
            Color originalColor = spriteRenderer.color;
            spriteRenderer.color = Color.red;
            yield return new WaitForSeconds(0.1f);
            spriteRenderer.color = originalColor;
        }
    }
    
    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
} 