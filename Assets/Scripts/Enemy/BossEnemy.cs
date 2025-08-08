using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using UnityEngine.UI;

/// <summary>
/// Boss敌人类 - 继承自NetworkEnemy，添加Boss特有功能
/// 包含：多阶段系统、增强攻击、特殊技能、Boss UI
/// </summary>
public class BossEnemy : NetworkEnemy
{
    [Header("=== Boss设置 ===")]
    [SerializeField] private string bossName = "Boss";
    [SerializeField] private Sprite bossIcon;
    
    [Header("Boss血条UI")]
    [SerializeField] private Canvas bossHealthCanvas;
    [SerializeField] private Slider bossHealthBar;
    [SerializeField] private Text bossNameText;
    
    [Header("Boss阶段")]
    [SerializeField] private float[] phaseThresholds = { 0.7f, 0.3f }; // 阶段转换血量阈值
    [SerializeField] private int currentPhase = 1;
    
    [Header("Boss技能")]
    [SerializeField] private float skillCooldown = 5f;
    [SerializeField] private float ultimateCooldown = 15f;
    [SerializeField] private bool enableSpecialSkills = true;
    
    [Header("Boss增强")]
    [SerializeField] private float enrageThreshold = 0.2f; // 狂暴阈值
    [SerializeField] private bool enableEnrage = true;
    
    // Boss状态
    private bool isInPhaseTransition = false;
    private bool isEnraged = false;
    private bool isUsingSkill = false;
    private float lastSkillTime = 0f;
    private float lastUltimateTime = 0f;
    
    // Boss事件
    public System.Action<int> OnPhaseChanged;
    public System.Action OnEnrageActivated;
    public System.Action OnBossDefeated;
    
    protected override void Start()
    {
        // 确保是Boss类型
        enemyType = EnemyType.Boss;
        
        // 调用基类Start
        base.Start();
        
        // Boss特殊初始化
        InitializeBoss();
    }
    
    private void InitializeBoss()
    {
        // 设置Boss UI
        SetupBossUI();
        
        // 播放Boss出现效果
        PlayBossAppearEffect();
        
        // 播放Boss音乐
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayBossMusic();
        }
        
        Debug.Log($"Boss {bossName} 初始化完成，当前阶段: {currentPhase}");
    }
    
    protected override void Update()
    {
        base.Update();
        
        if (isDead) return;
        
        // Boss特有更新逻辑
        UpdateBossLogic();
    }
    
    private void UpdateBossLogic()
    {
        // 检查阶段转换
        if (!isInPhaseTransition)
        {
            CheckPhaseTransition();
        }
        
        // 检查狂暴模式
        if (enableEnrage && !isEnraged)
        {
            CheckEnrageMode();
        }
        
        // 更新Boss UI
        UpdateBossUI();
    }
    
    protected override void ProcessAI()
    {
        if (isDead || isInPhaseTransition || isUsingSkill) return;
        
        // Boss AI增强：根据阶段调整行为
        AdjustAIForPhase();
        
        // 尝试使用技能
        TryUseSkill();
        
        // 调用基类AI
        base.ProcessAI();
    }
    
    protected override void PerformAttack()
    {
        if (isDead || isInPhaseTransition || isUsingSkill) return;
        
        // Boss攻击：根据阶段选择攻击模式
        PerformBossAttack();
    }
    
    #region Boss攻击系统
    
    private void PerformBossAttack()
    {
        if (targetPlayer == null) return;
        
        // 根据阶段和距离选择攻击模式
        float distanceToPlayer = Vector3.Distance(transform.position, targetPlayer.position);
        
        if (distanceToPlayer <= attackRange)
        {
            // 近距离：使用近战攻击
            StartCoroutine(PerformMeleeAttack());
        }
        else if (distanceToPlayer <= attackRange * 2f)
        {
            // 中距离：使用范围攻击
            StartCoroutine(PerformAreaAttack());
        }
        else
        {
            // 远距离：使用投射物攻击
            PerformRangedAttack();
        }
        
        lastAttackTime = Time.time;
    }
    
    private IEnumerator PerformMeleeAttack()
    {
        // 播放攻击动画
        if (animationController != null)
        {
            animationController.TriggerAttack();
        }
        
        yield return new WaitForSeconds(0.3f);
        
        // 增强的近战攻击
        float damage = attackDamage * GetPhaseDamageMultiplier();
        float range = attackRange * GetPhaseRangeMultiplier();
        
        CreateAttackArea(range, damage, Color.red);
    }
    
    private IEnumerator PerformAreaAttack()
    {
        Debug.Log($"Boss {bossName} 使用范围攻击");
        
        // 预警效果
        CreateWarningEffect(targetPlayer.position, attackRange * 1.5f);
        
        yield return new WaitForSeconds(1f);
        
        // 范围攻击
        float damage = attackDamage * 1.2f * GetPhaseDamageMultiplier();
        float range = attackRange * 1.5f * GetPhaseRangeMultiplier();
        
                 CreateAttackArea(targetPlayer.position, range, damage, new Color(1f, 0.5f, 0f)); // Orange color
    }
    
    protected override void PerformRangedAttack()
    {
        if (targetPlayer != null)
        {
            StartCoroutine(PerformBossRangedAttack());
        }
    }
    
    private IEnumerator PerformBossRangedAttack()
    {
        Debug.Log($"Boss {bossName} 使用远程攻击");
        
        // 发射多个投射物
        int projectileCount = 1 + currentPhase;
        float angleStep = 30f;
        
        for (int i = 0; i < projectileCount; i++)
        {
            Vector3 direction = (targetPlayer.position - transform.position).normalized;
            float angle = (i - projectileCount / 2f) * angleStep;
            Vector3 rotatedDirection = Quaternion.Euler(0, 0, angle) * direction;
            
            CreateBossProjectile(rotatedDirection);
            
            yield return new WaitForSeconds(0.1f);
        }
    }
    
    private void CreateAttackArea(float range, float damage, Color effectColor)
    {
        CreateAttackArea(transform.position, range, damage, effectColor);
    }
    
    private void CreateAttackArea(Vector3 position, float range, float damage, Color effectColor)
    {
        // 创建攻击区域
        GameObject attackArea = new GameObject("BossAttackArea");
        attackArea.transform.position = position;
        
        // 添加碰撞检测
        CircleCollider2D collider = attackArea.AddComponent<CircleCollider2D>();
        collider.radius = range;
        collider.isTrigger = true;
        
        // 添加攻击触发器
        var trigger = attackArea.AddComponent<AttackTrigger>();
        trigger.Initialize(damage, photonView.ViewID, playerLayer);
        
        // 创建视觉效果
        CreateAttackEffect(attackArea, range, effectColor);
        
        // 0.5秒后销毁
        Destroy(attackArea, 0.5f);
    }
    
    private void CreateBossProjectile(Vector3 direction)
    {
        // 创建Boss投射物
        GameObject projectile = new GameObject("BossProjectile");
        projectile.transform.position = transform.position;
        
        var projectileScript = projectile.AddComponent<EnemyProjectile>();
        float damage = attackDamage * 0.8f * GetPhaseDamageMultiplier();
        
        projectileScript.Initialize(direction, damage, photonView.ViewID, playerLayer);
    }
    
    #endregion
    
    #region Boss技能系统
    
    private void TryUseSkill()
    {
        if (!enableSpecialSkills) return;
        
        // 普通技能
        if (Time.time - lastSkillTime >= skillCooldown)
        {
            UseRandomSkill();
            lastSkillTime = Time.time;
        }
        
        // 终极技能
        if (currentPhase >= 2 && Time.time - lastUltimateTime >= ultimateCooldown)
        {
            UseUltimateSkill();
            lastUltimateTime = Time.time;
        }
    }
    
    private void UseRandomSkill()
    {
        if (targetPlayer == null) return;
        
        // 根据阶段选择技能
        switch (currentPhase)
        {
            case 1:
                StartCoroutine(UseFireball());
                break;
            case 2:
                if (Random.value > 0.5f)
                    StartCoroutine(UseShockwave());
                else
                    StartCoroutine(UseFireball());
                break;
            case 3:
                float random = Random.value;
                if (random > 0.6f)
                    StartCoroutine(UseFireball());
                else if (random > 0.3f)
                    StartCoroutine(UseShockwave());
                else
                    StartCoroutine(UseSummonMinions());
                break;
        }
    }
    
    private void UseUltimateSkill()
    {
        StartCoroutine(UseFireStorm());
    }
    
    private IEnumerator UseFireball()
    {
        isUsingSkill = true;
        Debug.Log($"Boss {bossName} 使用火球术");
        
        yield return new WaitForSeconds(0.5f);
        
        Vector3 direction = (targetPlayer.position - transform.position).normalized;
        CreateBossProjectile(direction);
        
        isUsingSkill = false;
    }
    
    private IEnumerator UseShockwave()
    {
        isUsingSkill = true;
        Debug.Log($"Boss {bossName} 使用冲击波");
        
        yield return new WaitForSeconds(0.8f);
        
        // 360度冲击波
        float damage = attackDamage * 1.5f;
        float range = attackRange * 3f;
        
        CreateAttackArea(range, damage, Color.yellow);
        
        isUsingSkill = false;
    }
    
    private IEnumerator UseSummonMinions()
    {
        isUsingSkill = true;
        Debug.Log($"Boss {bossName} 召唤小怪");
        
        yield return new WaitForSeconds(1f);
        
        // 在Boss周围创建召唤特效（实际召唤逻辑可以后续添加）
        for (int i = 0; i < 3; i++)
        {
            Vector2 randomOffset = Random.insideUnitCircle * 5f;
            Vector3 spawnPos = transform.position + new Vector3(randomOffset.x, randomOffset.y, 0);
            CreateSummonEffect(spawnPos);
        }
        
        isUsingSkill = false;
    }
    
    private IEnumerator UseFireStorm()
    {
        isUsingSkill = true;
        Debug.Log($"Boss {bossName} 使用火焰风暴");
        
        yield return new WaitForSeconds(1f);
        
        // 持续5秒的火焰风暴
        float duration = 5f;
        float elapsed = 0f;
        
        while (elapsed < duration)
        {
            // 在随机位置创建火焰
            Vector2 randomOffset = Random.insideUnitCircle * 10f;
            Vector3 firePos = transform.position + new Vector3(randomOffset.x, randomOffset.y, 0);
            
            CreateAttackArea(firePos, 2f, attackDamage * 0.5f, Color.red);
            
            elapsed += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }
        
        isUsingSkill = false;
    }
    
    #endregion
    
    #region Boss阶段系统
    
    private void CheckPhaseTransition()
    {
        float healthPercentage = currentHealth / maxHealth;
        int newPhase = currentPhase;
        
        // 检查是否需要进入下一阶段
        for (int i = 0; i < phaseThresholds.Length; i++)
        {
            if (healthPercentage <= phaseThresholds[i] && currentPhase <= i + 1)
            {
                newPhase = i + 2;
                break;
            }
        }
        
        if (newPhase != currentPhase)
        {
            StartCoroutine(TransitionToPhase(newPhase));
        }
    }
    
    private IEnumerator TransitionToPhase(int newPhase)
    {
        isInPhaseTransition = true;
        
        Debug.Log($"Boss {bossName} 转换到阶段 {newPhase}");
        
        // 阶段转换特效
        PlayPhaseTransitionEffect();
        
        yield return new WaitForSeconds(1.5f);
        
        // 更新阶段
        currentPhase = newPhase;
        
        // 应用阶段加成
        ApplyPhaseBuffs();
        
        // 触发事件
        OnPhaseChanged?.Invoke(newPhase);
        
        isInPhaseTransition = false;
    }
    
    private void ApplyPhaseBuffs()
    {
        // 每阶段提升属性
        float phaseMultiplier = 1f + (currentPhase - 1) * 0.15f;
        
        // 提升攻击力和速度
        // 注意：这里应该基于基础值计算，避免重复叠加
        Debug.Log($"阶段 {currentPhase} 加成: {phaseMultiplier}x");
    }
    
    private void CheckEnrageMode()
    {
        float healthPercentage = currentHealth / maxHealth;
        
        if (healthPercentage <= enrageThreshold)
        {
            ActivateEnrage();
        }
    }
    
    private void ActivateEnrage()
    {
        if (isEnraged) return;
        
        isEnraged = true;
        Debug.Log($"Boss {bossName} 进入狂暴模式！");
        
        // 狂暴加成
        moveSpeed *= 1.3f;
        attackCooldown *= 0.7f;
        skillCooldown *= 0.5f;
        
        // 改变Boss颜色
        var spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.red;
        }
        
        // 触发狂暴事件
        OnEnrageActivated?.Invoke();
    }
    
    private void AdjustAIForPhase()
    {
        // 根据阶段调整AI行为
        switch (currentPhase)
        {
            case 2:
                aggroRange *= 1.2f;
                moveSpeed *= 1.1f;
                break;
            case 3:
                aggroRange *= 1.5f;
                moveSpeed *= 1.2f;
                break;
        }
    }
    
    #endregion
    
    #region Boss UI系统
    
    private void SetupBossUI()
    {
        if (bossHealthCanvas != null)
        {
            bossHealthCanvas.gameObject.SetActive(true);
            
            if (bossHealthBar != null)
            {
                bossHealthBar.maxValue = maxHealth;
                bossHealthBar.value = currentHealth;
            }
            
            if (bossNameText != null)
            {
                bossNameText.text = bossName;
            }
        }
    }
    
    private void UpdateBossUI()
    {
        if (bossHealthBar != null)
        {
            bossHealthBar.value = currentHealth;
        }
    }
    
    #endregion
    
    #region 特效系统
    
    private void PlayBossAppearEffect()
    {
        Debug.Log($"Boss {bossName} 出现特效");
        // 这里可以添加Boss出现的特效
    }
    
    private void PlayPhaseTransitionEffect()
    {
        Debug.Log($"Boss {bossName} 阶段转换特效");
        // 创建阶段转换特效
        CreateTransitionEffect();
    }
    
    private void CreateWarningEffect(Vector3 position, float range)
    {
        // 创建预警特效
        GameObject warning = new GameObject("BossWarning");
        warning.transform.position = position;
        
        SpriteRenderer renderer = warning.AddComponent<SpriteRenderer>();
        
        // 创建圆形警告纹理
        Texture2D texture = CreateCircleTexture((int)(range * 100), Color.yellow);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * 0.5f);
        renderer.sprite = sprite;
        
        Color warningColor = Color.yellow;
        warningColor.a = 0.3f;
        renderer.color = warningColor;
        
        // 1秒后销毁
        Destroy(warning, 1f);
    }
    
    private void CreateAttackEffect(GameObject parent, float range, Color color)
    {
        GameObject effect = new GameObject("BossAttackEffect");
        effect.transform.position = parent.transform.position;
        effect.transform.parent = parent.transform;
        
        SpriteRenderer renderer = effect.AddComponent<SpriteRenderer>();
        
        Texture2D texture = CreateCircleTexture((int)(range * 100), color);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * 0.5f);
        renderer.sprite = sprite;
        
        color.a = 0.6f;
        renderer.color = color;
        renderer.sortingOrder = 10;
        
        // 添加动画效果
        StartCoroutine(AnimateAttackEffect(effect));
    }
    
    private void CreateTransitionEffect()
    {
        GameObject effect = new GameObject("BossTransitionEffect");
        effect.transform.position = transform.position;
        
        SpriteRenderer renderer = effect.AddComponent<SpriteRenderer>();
        
        Texture2D texture = CreateCircleTexture(300, GetPhaseColor());
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * 0.5f);
        renderer.sprite = sprite;
        
        renderer.sortingOrder = 15;
        
        StartCoroutine(AnimateTransitionEffect(effect));
    }
    
    private void CreateSummonEffect(Vector3 position)
    {
        GameObject effect = new GameObject("BossSummonEffect");
        effect.transform.position = position;
        
        SpriteRenderer renderer = effect.AddComponent<SpriteRenderer>();
        
                 Texture2D texture = CreateCircleTexture(100, new Color(0.5f, 0f, 1f)); // Purple color
         Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * 0.5f);
         renderer.sprite = sprite;
         
         Color effectColor = new Color(0.5f, 0f, 1f); // Purple color
        effectColor.a = 0.7f;
        renderer.color = effectColor;
        
        Destroy(effect, 2f);
    }
    
    private IEnumerator AnimateAttackEffect(GameObject effect)
    {
        float duration = 0.3f;
        float elapsed = 0f;
        Vector3 startScale = Vector3.zero;
        Vector3 endScale = Vector3.one;
        
        SpriteRenderer renderer = effect.GetComponent<SpriteRenderer>();
        
        while (elapsed < duration && effect != null)
        {
            elapsed += Time.deltaTime;
            float progress = elapsed / duration;
            
            effect.transform.localScale = Vector3.Lerp(startScale, endScale, progress);
            
            if (renderer != null)
            {
                Color color = renderer.color;
                color.a = Mathf.Lerp(0.8f, 0f, progress);
                renderer.color = color;
            }
            
            yield return null;
        }
    }
    
    private IEnumerator AnimateTransitionEffect(GameObject effect)
    {
        float duration = 1.5f;
        float elapsed = 0f;
        
        SpriteRenderer renderer = effect.GetComponent<SpriteRenderer>();
        
        while (elapsed < duration && effect != null)
        {
            elapsed += Time.deltaTime;
            float progress = elapsed / duration;
            
            // 缩放动画
            float scale = Mathf.Sin(progress * Mathf.PI) * 2f;
            effect.transform.localScale = Vector3.one * scale;
            
            // 透明度动画
            if (renderer != null)
            {
                Color color = renderer.color;
                color.a = Mathf.Sin(progress * Mathf.PI) * 0.8f;
                renderer.color = color;
            }
            
            yield return null;
        }
        
        if (effect != null)
        {
            Destroy(effect);
        }
    }
    
    #endregion
    
    #region 工具方法
    
    private float GetPhaseDamageMultiplier()
    {
        return 1f + (currentPhase - 1) * 0.2f;
    }
    
    private float GetPhaseRangeMultiplier()
    {
        return 1f + (currentPhase - 1) * 0.15f;
    }
    
    private Color GetPhaseColor()
    {
        switch (currentPhase)
        {
            case 1: return Color.green;
                         case 2: return new Color(1f, 0.5f, 0f); // Orange color
            case 3: return Color.red;
            default: return Color.white;
        }
    }
    
    private Texture2D CreateCircleTexture(int size, Color color)
    {
        Texture2D texture = new Texture2D(size, size);
        Color[] pixels = new Color[size * size];
        
        Vector2 center = Vector2.one * size * 0.5f;
        float radius = size * 0.5f;
        
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Vector2 point = new Vector2(x, y);
                float distance = Vector2.Distance(point, center);
                
                if (distance <= radius)
                {
                    float alpha = 1f - (distance / radius);
                    alpha = Mathf.Pow(alpha, 1.5f);
                    pixels[y * size + x] = new Color(color.r, color.g, color.b, alpha);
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
    
    #endregion
    
    #region 重写基类方法
    
    protected override void Die(int killerViewID)
    {
        Debug.Log($"Boss {bossName} 被击败！");
        
        // 触发Boss败北事件
        OnBossDefeated?.Invoke();
        
        // 停止Boss音乐
        if (AudioManager.Instance != null)
        {
            // 可以在这里播放胜利音乐
        }
        
        // 隐藏Boss UI
        if (bossHealthCanvas != null)
        {
            bossHealthCanvas.gameObject.SetActive(false);
        }
        
        // 调用基类死亡逻辑
        base.Die(killerViewID);
    }
    
    protected new void UpdateHealthBar()
    {
        base.UpdateHealthBar();
        UpdateBossUI();
    }
    
    public new string GetEnemyInfo()
    {
        return base.GetEnemyInfo() + 
               $"\nBoss名称: {bossName}" +
               $"\n当前阶段: {currentPhase}" +
               $"\n是否狂暴: {isEnraged}" +
               $"\n血量百分比: {(currentHealth / maxHealth):P1}";
    }
    
    #endregion
    
    #region 公共接口
    
    public bool IsInPhaseTransition() => isInPhaseTransition;
    public bool IsEnraged() => isEnraged;
    public bool IsUsingSkill() => isUsingSkill;
    public int GetCurrentPhase() => currentPhase;
    public float GetHealthPercentage() => currentHealth / maxHealth;
    public string GetBossName() => bossName;
    
    #endregion
} 