using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy : MonoBehaviour
{
    [Header("敌人设置")]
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
    
    // 私有变量
    protected Transform target;
    protected Rigidbody2D rb;
    protected float lastAttackTime;
    protected bool isDead = false;
    
    // 状态机
    protected EnemyState currentState = EnemyState.Idle;
    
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
    }
    
    protected virtual void Start()
    {
        // 寻找最近的玩家作为目标
        FindTarget();
    }
    
    protected virtual void Update()
    {
        if (isDead) return;
        
        UpdateState();
        UpdateBehavior();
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
        // 空闲状态，可以添加巡逻逻辑
        rb.velocity = Vector2.zero;
    }
    
    protected virtual void HandleChase()
    {
        if (!canMove || target == null) return;
        
        // 朝向目标移动
        Vector2 direction = (target.position - transform.position).normalized;
        rb.velocity = direction * moveSpeed;
        
        // 更新朝向
        if (direction.x != 0)
        {
            transform.localScale = new Vector3(Mathf.Sign(direction.x), 1, 1);
        }
    }
    
    protected virtual void HandleAttack()
    {
        if (!canAttack || target == null) return;
        
        // 停止移动
        rb.velocity = Vector2.zero;
        
        // 检查攻击冷却
        if (Time.time >= lastAttackTime + attackCooldown)
        {
            Attack();
            lastAttackTime = Time.time;
        }
    }
    
    protected virtual void Attack()
    {
        // 基础攻击：对玩家造成伤害
        if (target != null)
        {
            PlayerController player = target.GetComponent<PlayerController>();
            if (player != null)
            {
                player.TakeDamage(damage);
            }
        }
    }
    
    public virtual void TakeDamage(float damage, int shooterID = -1)
    {
        if (isDead) return;
        
        currentHealth -= damage;
        
        // 创建击中效果
        if (hitEffect != null)
        {
            Instantiate(hitEffect, transform.position, Quaternion.identity);
        }
        
        // 闪烁效果
        StartCoroutine(FlashRed());
        
        // 播放受伤音效
        AudioManager.Instance?.PlaySound("EnemyHit");
        
        if (currentHealth <= 0)
        {
            Die(shooterID);
        }
    }
    
    protected virtual void Die(int killerID = -1)
    {
        isDead = true;
        currentState = EnemyState.Dead;
        
        // 创建死亡效果
        if (deathEffect != null)
        {
            Instantiate(deathEffect, transform.position, Quaternion.identity);
        }
        
        // 播放死亡音效
        AudioManager.Instance?.PlaySound("EnemyDeath");
        
        // 给击杀者加分
        if (killerID != -1)
        {
            GameManager.Instance?.EnemyKilled();
        }
        
        // 掉落道具
        DropLoot();
        
        // 销毁敌人
        Destroy(gameObject);
    }
    
    protected virtual void DropLoot()
    {
        // 基础掉落逻辑，子类可以重写
        float dropChance = Random.Range(0f, 1f);
        if (dropChance < 0.3f) // 30%概率掉落道具
        {
            // 这里可以实例化道具
            // Instantiate(powerUpPrefab, transform.position, Quaternion.identity);
        }
    }
    
    protected virtual void FindTarget()
    {
        // 寻找最近的玩家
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
        // 绘制检测范围
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        
        // 绘制攻击范围
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
} 