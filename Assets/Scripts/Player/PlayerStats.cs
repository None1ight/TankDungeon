using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using UnityEngine.UI;
using System;

/// <summary>
/// 玩家状态类 - 处理玩家的生命值、护盾和能量
/// </summary>
public class PlayerStats : MonoBehaviourPun, IPunObservable
{
    public static event Action<int> OnPlayerDied; // 玩家ID

    [Header("生命值设置")]
    public float maxHealth = 100f;
    public float currentHealth = 100f;
    public float healthRegenRate = 0f;         // 每秒恢复量
    public float healthRegenDelay = 5f;        // 受伤后多久开始恢复
    
    [Header("状态效果")]
    public bool isInvulnerable = false;        // 是否无敌
    public float invulnerabilityTime = 0.5f;   // 受伤后的无敌时间

    // 🔥 透明度协程管理
    private Coroutine activeTransparencyCoroutine = null;

    [Header("道具属性加成")]
    [Space(5)]
    [Tooltip("基础属性加成")]
    public float maxHealthBonus = 0f;          // 最大生命值加成
    public float healthRegenBonus = 0f;        // 生命回复加成
    public float moveSpeedMultiplier = 1f;     // 移动速度倍数
    public float damageReductionBonus = 0f;    // 伤害减免加成
    
    [Space(5)]
    [Tooltip("武器属性加成")]
    public float damageMultiplier = 1f;        // 伤害倍数
    public float fireRateMultiplier = 1f;      // 射速倍数
    public float bulletSpeedMultiplier = 1f;   // 子弹速度倍数
    public float ammoCapacityMultiplier = 1f;  // 弹药容量倍数
    public float reloadSpeedMultiplier = 1f;   // 装弹速度倍数
    
    [Space(5)]
    [Tooltip("特殊效果加成")]
    public float criticalChanceBonus = 0f;     // 暴击率加成
    public float criticalDamageMultiplier = 1f;// 暴击伤害倍数
    public float pierceChanceBonus = 0f;       // 穿透概率加成
    public int bounceCountBonus = 0;           // 弹跳次数加成
    public float explosionRadiusMultiplier = 1f;// 爆炸半径倍数
    
    [Space(5)]
    [Tooltip("经济属性加成")]
    public float coinMultiplier = 1f;          // 金币倍数
    public float dropRateMultiplier = 1f;      // 掉落率倍数
    public float shopDiscountBonus = 0f;       // 商店折扣加成

    [Header("🔥 新增：子弹特效属性")]
    [Tooltip("分裂子弹数量")]
    public int bulletSplitCount = 0;
    [Tooltip("分裂角度")]
    public float bulletSplitAngle = 60f;
    [Tooltip("分裂伤害比例")]
    public float bulletSplitDamageRatio = 0.5f;
    [Tooltip("穿透次数")]
    public int bulletPierceCount = 0;
    [Tooltip("穿透伤害衰减")]
    public float bulletPierceDamageDecay = 0f;

    
    // 内部状态
    private float lastDamageTime = -999f;      // 上次受伤时间
    private bool isDead = false;               // 是否已死亡
    
    // 公共属性用于外部访问
    public bool IsDead => isDead;
    
    // 组件引用
    private PlayerController playerController;
    
    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        
        // 初始化状态
        currentHealth = maxHealth;
    }
    
    private void Update()
    {
        if (isDead) return;
        
        // 处理自然恢复，只有当数值改变时才更新UI
        bool needsUIUpdate = false;
        
        float oldHealth = currentHealth;
        
        RegenerateHealth();
        
        // 检查是否有数值发生变化
        if (Mathf.Abs(currentHealth - oldHealth) > 0.01f)
        {
            needsUIUpdate = true;
        }
        
        // 只有在数值发生变化时才更新UI
        if (needsUIUpdate)
        {
            UpdateUI();
        }
    }
    
    /// <summary>
    /// 自然恢复生命值
    /// </summary>
    private void RegenerateHealth()
    {
        float finalRegenRate = healthRegenRate + healthRegenBonus;
        if (finalRegenRate <= 0) return;
        
        if (Time.time > lastDamageTime + healthRegenDelay && currentHealth < maxHealth)
        {
            currentHealth += finalRegenRate * Time.deltaTime;
            currentHealth = Mathf.Min(currentHealth, maxHealth);
        }
    }
    
    /// <summary>
    /// 更新UI（仅限本地玩家）
    /// </summary>
    private void UpdateUI()
    {
        if (!IsLocalPlayer()) return;

        if (UIManager.Instance != null)
        {
            UIManager.Instance.UpdateHealthBar(currentHealth, maxHealth);
            UIManager.Instance.UpdateCoin(WeaponUpgradeSystem.Instance.playerCoins);
            
            // 🔥 新增：更新属性显示
            UpdatePlayerStatsDisplay();
        }

    }
    
    /// <summary>
    /// 🔥 新增：更新玩家属性显示UI
    /// </summary>
    private void UpdatePlayerStatsDisplay()
    {
        if (UIManager.Instance == null || UIManager.Instance.playerStatsText == null) return;
        
        // 构建属性显示文本
        var statsText = "道具效果:\n";
        
        // 获取当前的属性倍数
        if (damageMultiplier > 1f)
            statsText += $"伤害 +{(damageMultiplier - 1f) * 100:F0}%\n";
            
        if (fireRateMultiplier != 1f)
        {
            if (fireRateMultiplier < 1f)
                statsText += $"射速 +{(1f - fireRateMultiplier) * 100:F0}%\n"; // 射速倍数小于1表示更快
            else
                statsText += $"射速 -{(fireRateMultiplier - 1f) * 100:F0}%\n";
        }
            
        if (bulletSpeedMultiplier > 1f)
            statsText += $"弹速 +{(bulletSpeedMultiplier - 1f) * 100:F0}%\n";
            
        if (ammoCapacityMultiplier > 1f)
            statsText += $"弹药 +{(ammoCapacityMultiplier - 1f) * 100:F0}%\n";
            
        if (moveSpeedMultiplier > 1f)
            statsText += $"移速 +{(moveSpeedMultiplier - 1f) * 100:F0}%\n";
            
        if (healthRegenRate > 0f)
            statsText += $"回血 +{healthRegenRate:F1}/s\n";
            
        if (damageReductionBonus > 0f) // Changed from damageReduction to damageReductionBonus
            statsText += $"减伤 {damageReductionBonus * 100:F0}%\n";
        
        // 如果没有任何效果，显示默认文本
        if (statsText == "道具效果:\n")
        {
            statsText = "无道具效果";
        }
        
        UIManager.Instance.playerStatsText.text = statsText.TrimEnd('\n');
    }
    
    /// <summary>
    /// 🔥 新增：强制更新UI（外部调用）
    /// </summary>
    public void ForceUpdateUI()
    {
        if (!IsLocalPlayer()) return;
        
        UpdateUI();
        Debug.Log("PlayerStats: 强制刷新UI完成");
    }
    
    /// <summary>
    /// 检查是否是本地玩家
    /// </summary>
    private bool IsLocalPlayer()
    {
        if (photonView != null)
        {
            return photonView.IsMine;
        }
        // 单人模式
        return true;
    }
    
    /// <summary>
    /// 处理受伤
    /// </summary>
    public void TakeDamage(float damage)
    {
        if (isDead || isInvulnerable) return;
        
        Debug.Log($"PlayerStats.TakeDamage调用RPC - 玩家ID: {playerController?.playerID}, 伤害: {damage}");
        
        // 记录受伤时间
        lastDamageTime = Time.time;
        
        // 计算实际伤害（包含伤害减免）
        float actualDamage = CalculateFinalDamageReceived(damage);
        
        // 扣除生命值
        if (actualDamage > 0)
        {
            float oldHealth = currentHealth;
            currentHealth -= actualDamage;
            
            Debug.Log($"玩家受伤 - 原生命值: {oldHealth}, 实际伤害: {actualDamage}, 新生命值: {currentHealth}");
            
            // 立即更新UI显示血量变化
            UpdateUI();
            
            PlayDamageEffect(actualDamage);
            
            // 检查死亡
            if (currentHealth <= 0)
            {
                Die();
            }
            else
            {
                // 🔥 修复：停止之前的透明度效果，启动新的
                if (activeTransparencyCoroutine != null)
                {
                    StopCoroutine(activeTransparencyCoroutine);
                }
                activeTransparencyCoroutine = StartCoroutine(TemporaryInvulnerability());
            }
        }
        
        // 同步到其他客户端
        if (photonView.IsMine)
        {
            photonView.RPC("SyncStats", RpcTarget.Others, currentHealth);
        }
    }
    
    /// <summary>
    /// 处理受伤RPC版本
    /// </summary>
    [PunRPC]
    public void TakeDamage(float damage, int attackerID)
    {
        Debug.Log($"PlayerStats.TakeDamage RPC调用 - 玩家ID: {playerController?.playerID}, 伤害: {damage}, 攻击者ID: {attackerID}");
        
        // 调用本地的TakeDamage方法
        TakeDamage(damage);
    }
    
    /// <summary>
    /// 恢复生命值
    /// </summary>
    public void RestoreHealth(float amount)
    {
        if (isDead) return;
        
        float oldHealth = currentHealth;
        currentHealth += amount;
        currentHealth = Mathf.Min(currentHealth, maxHealth);
        
        Debug.Log($"玩家恢复生命值 - 原生命值: {oldHealth}, 恢复量: {amount}, 新生命值: {currentHealth}");
        
        // 立即更新UI
        UpdateUI();
        
        // 播放恢复特效
        PlayHealEffect(amount);
        
        // 同步到其他客户端
        if (photonView.IsMine)
        {
            photonView.RPC("SyncStats", RpcTarget.Others, currentHealth);
        }
    }
    
    /// <summary>
    /// 恢复到满血状态（用于关卡切换）
    /// </summary>
    public void RestoreToFullHealth()
    {
        if (isDead && playerController != null) 
        {
            // 如果玩家已死亡，先复活
            playerController.Revive();
        }
        
        float oldHealth = currentHealth;
        currentHealth = maxHealth;
        
        Debug.Log($"玩家 {playerController?.playerID} 恢复到满血 - 原生命值: {oldHealth}, 新生命值: {currentHealth}");
        
        // 立即更新UI
        UpdateUI();
        
        // 如果是网络玩家，同步状态
        if (photonView != null && photonView.IsMine)
        {
            photonView.RPC("SyncHealthRestore", RpcTarget.Others, currentHealth);
        }
    }
    
    /// <summary>
    /// 同步血量恢复状态到其他客户端
    /// </summary>
    [PunRPC]
    void SyncHealthRestore(float newHealth)
    {
        currentHealth = newHealth;
        UpdateUI();
        Debug.Log($"[网络同步] 玩家 {playerController?.playerID} 血量恢复到: {currentHealth}");
    }
    
    /// <summary>
    /// 死亡处理
    /// </summary>
    private void Die()
    {
        if (isDead) return;
        
        Debug.Log($"玩家 {playerController?.playerID} 开始死亡处理");
        
        // 开始死亡流程
        StartCoroutine(DeathSequence());
        
        // 同步到其他客户端
        if (photonView.IsMine)
        {
            photonView.RPC("SyncDeath", RpcTarget.Others);
            
            // 延迟强制同步死亡视觉状态
            StartCoroutine(DelayedDeathVisualSync());
        }
    }
    
    /// <summary>
    /// 死亡流程
    /// </summary>
    private IEnumerator DeathSequence()
    {
        if (isDead) yield break;
        
        Debug.Log($"玩家 {playerController?.playerID} 死亡流程开始");
        
        // === 第一阶段：立即设置死亡状态 ===
        isDead = true;
        currentHealth = 0;
        
        // 修改玩家标签为DeathPlayer，防止敌人继续追踪
        gameObject.tag = "DeathPlayer";
        Debug.Log($"玩家 {playerController?.playerID} 标签已修改为 DeathPlayer，敌人将停止追踪");
        
        // 更新UI显示死亡状态
        UpdateUI();
        
        // === 第二阶段：应用死亡状态（不完全禁用控制，允许缓慢移动）===
        if (playerController != null)
        {
            // 调用PlayerController的Die方法，这会设置死亡状态而不是完全禁用控制
            playerController.Die();
            
            // 停止当前移动，但不禁用Rigidbody
            Rigidbody2D rb = playerController.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
        }
        
        // === 第三阶段：播放死亡效果 ===
        PlayDeathEffect();
        
        // 等待死亡音效开始播放
        yield return new WaitForSeconds(0.1f);
        
        // === 第四阶段：死亡动画和视觉效果 ===
        yield return StartCoroutine(PlayDeathAnimation());
        
        // === 第五阶段：淡出效果 ===
        yield return StartCoroutine(FadeOutPlayer());
        
        // === 第六阶段：通知游戏管理器和触发事件 ===
        if (playerController != null)
        {
            // 触发玩家死亡事件
            OnPlayerDied?.Invoke(playerController.playerID);
            
            Debug.Log($"玩家 {playerController.playerID} 死亡事件已触发");
        }
        
        // 检查游戏结束条件
        if (GameManager.Instance != null)
        {
            GameManager.Instance.CheckGameOver();
        }
        
        // === 第七阶段：等待重生或游戏结束 ===
        yield return StartCoroutine(WaitForRespawnOrGameEnd());
    }
    
    /// <summary>
    /// 播放死亡动画
    /// </summary>
    private IEnumerator PlayDeathAnimation()
    {
        Debug.Log("播放死亡动画");
        
        // 获取动画组件
        Animator animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            // 播放死亡动画
            animator.SetTrigger("Die");
            
            // 等待动画播放完成
            yield return new WaitForSeconds(1.5f);
        }
        else
        {
            // 如果没有动画器，创建简单的旋转死亡效果
            Transform tankBody = transform;
            if (playerController != null && playerController.tankBody != null)
            {
                tankBody = playerController.tankBody;
            }
            
            float rotationTime = 1.0f;
            float startRotation = tankBody.eulerAngles.z;
            float targetRotation = startRotation + 180f;
            
            for (float t = 0; t < rotationTime; t += Time.deltaTime)
            {
                float angle = Mathf.Lerp(startRotation, targetRotation, t / rotationTime);
                tankBody.rotation = Quaternion.Euler(0, 0, angle);
                yield return null;
            }
        }
    }
    
    /// <summary>
    /// 淡出玩家
    /// </summary>
    private IEnumerator FadeOutPlayer()
    {
        Debug.Log("开始淡出玩家");
        
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        
        if (renderers.Length > 0)
        {
            float fadeTime = 1.0f;
            Color[] originalColors = new Color[renderers.Length];
            
            // 记录原始颜色
            for (int i = 0; i < renderers.Length; i++)
            {
                originalColors[i] = renderers[i].color;
            }
            
            // 执行淡出
            for (float t = 0; t < fadeTime; t += Time.deltaTime)
            {
                float alpha = Mathf.Lerp(1f, 0.3f, t / fadeTime);
                
                for (int i = 0; i < renderers.Length; i++)
                {
                    Color newColor = originalColors[i];
                    newColor.a = alpha;
                    renderers[i].color = newColor;
                }
                
                yield return null;
            }
        }
        else
        {
            // 如果没有精灵渲染器，等待一段时间
            yield return new WaitForSeconds(1.0f);
        }
    }
    
    /// <summary>
    /// 等待重生或游戏结束
    /// </summary>
    private IEnumerator WaitForRespawnOrGameEnd()
    {
        Debug.Log("等待重生或游戏结束");
        
        // 设置碰撞器为trigger，避免物理碰撞但保持检测能力
        Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
        foreach (var col in colliders)
        {
            col.isTrigger = true; // 设置为trigger而不是禁用
        }
        
        // 等待游戏管理器的指示或一定时间后允许重生
        float waitTime = 3.0f; // 等待3秒
        yield return new WaitForSeconds(waitTime);
        
        // 检查是否需要重生（这里可以根据游戏模式决定）
        if (GameManager.Instance != null && GameManager.Instance.currentGameState == GameManager.GameState.Playing)
        {
            // 如果游戏仍在进行，可以考虑重生
            Debug.Log("玩家可以重生");
            // 这里可以显示重生按钮或自动重生
        }
    }
    
    /// <summary>
    /// 重生玩家
    /// </summary>
    public void Respawn(Vector3 position)
    {
        if (!isDead) return;
        
        Debug.Log($"玩家 {playerController?.playerID} 开始重生");
        
        // 开始重生流程
        StartCoroutine(RespawnSequence(position));
        
        // 同步到其他客户端
        if (photonView.IsMine)
        {
            photonView.RPC("SyncRespawn", RpcTarget.Others, position);
        }
    }
    
    /// <summary>
    /// 重生流程协程
    /// </summary>
    private IEnumerator RespawnSequence(Vector3 position)
    {
        Debug.Log("重生流程开始");
        
        // === 第一阶段：重置位置和状态 ===
        transform.position = position;
        
        // 重置状态
        isDead = false;
        currentHealth = Mathf.RoundToInt(maxHealth * 0.7f); // 复活时恢复70%血量
        
        // 恢复玩家标签为Player，使敌人能够重新追踪
        gameObject.tag = "Player";
        
        // 恢复PlayerController状态
        if (playerController != null)
        {
            // 调用PlayerController的Revive方法
            playerController.Revive();
        }
        
        // === 第二阶段：恢复视觉效果 ===
        yield return StartCoroutine(FadeInPlayer());
        
        // === 第三阶段：播放重生特效 ===
        PlayRespawnEffect();
        
        // === 第四阶段：重新启用组件 ===
        // 恢复碰撞器正常状态
        Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
        foreach (var col in colliders)
        {
            col.isTrigger = false; // 恢复正常碰撞
        }
        
        // 重新启用玩家控制
        if (playerController != null)
        {
            playerController.SetControlEnabled(true);
        }
        
        // === 第五阶段：更新UI ===
        UpdateUI();
        
        // === 第六阶段：短暂无敌保护 ===
        yield return StartCoroutine(RespawnInvulnerability());
        
        Debug.Log($"玩家 {playerController?.playerID} 重生完成 - 血量恢复至 {currentHealth}/{maxHealth} (70%)");
    }
    
    /// <summary>
    /// 淡入玩家（重生时使用）
    /// </summary>
    private IEnumerator FadeInPlayer()
    {
        Debug.Log("开始淡入玩家");
        
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        
        if (renderers.Length > 0)
        {
            float fadeTime = 1.0f;
            Color[] originalColors = new Color[renderers.Length];
            
            // 记录原始颜色
            for (int i = 0; i < renderers.Length; i++)
            {
                originalColors[i] = renderers[i].color;
            }
            
            // 执行淡入
            for (float t = 0; t < fadeTime; t += Time.deltaTime)
            {
                float alpha = Mathf.Lerp(0.3f, 1f, t / fadeTime);
                
                for (int i = 0; i < renderers.Length; i++)
                {
                    Color newColor = originalColors[i];
                    newColor.a = alpha;
                    renderers[i].color = newColor;
                }
                
                yield return null;
            }
            
            // 确保最终是完全不透明的
            for (int i = 0; i < renderers.Length; i++)
            {
                Color newColor = originalColors[i];
                newColor.a = 1f;
                renderers[i].color = newColor;
            }
        }
        else
        {
            yield return new WaitForSeconds(1.0f);
        }
    }
    
    /// <summary>
    /// 重生无敌保护
    /// </summary>
    private IEnumerator RespawnInvulnerability()
    {
        Debug.Log("重生无敌保护开始");
        
        float protectionTime = 3.0f; // 3秒无敌保护
        isInvulnerable = true;
        
        // 闪烁效果
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        if (renderers.Length > 0)
        {
            // 🔥 修复：保存所有原始颜色，确保正确恢复
            Color[] originalColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                originalColors[i] = renderers[i].color;
            }
            
            for (float t = 0; t < protectionTime; t += 0.2f)
            {
                // 切换透明度
                float alpha = (t % 0.4f < 0.2f) ? 0.5f : 1f;
                
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        Color color = originalColors[i];
                    color.a = alpha;
                        renderers[i].color = color;
                    }
                }
                
                yield return new WaitForSeconds(0.2f);
            }
            
            // 🔥 关键修复：恢复所有原始颜色
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].color = originalColors[i];
                }
            }
        }
        else
        {
            yield return new WaitForSeconds(protectionTime);
        }
        
        isInvulnerable = false;
        activeTransparencyCoroutine = null;
        Debug.Log("重生无敌保护结束");
    }
    
    /// <summary>
    /// 强制恢复所有渲染器的透明度（安全机制）
    /// </summary>
    public void ForceRestoreTransparency()
    {
        // 🔥 简化：停止任何活跃的透明度协程
        if (activeTransparencyCoroutine != null)
        {
            StopCoroutine(activeTransparencyCoroutine);
            activeTransparencyCoroutine = null;
        }
        
        // 强制恢复所有渲染器透明度
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        foreach (var renderer in renderers)
        {
            if (renderer != null)
            {
                Color color = renderer.color;
                color.a = 1f;
                renderer.color = color;
            }
        }
        
        Debug.Log($"强制恢复玩家 {playerController?.playerID} 的透明度");
    }
    
    /// <summary>
    /// 手动触发重生（可以被UI按钮或其他系统调用）
    /// </summary>
    public void RequestRespawn()
    {
        if (!isDead) return;
        
        // 查找重生点
        GameObject respawnPoint = GameObject.FindGameObjectWithTag("RespawnPoint");
        Vector3 respawnPosition = respawnPoint != null ? respawnPoint.transform.position : Vector3.zero;
        
        Debug.Log($"请求重生到位置: {respawnPosition}");
        Respawn(respawnPosition);
    }
    
    /// <summary>
    /// 临时无敌状态
    /// </summary>
    private IEnumerator TemporaryInvulnerability()
    {
        isInvulnerable = true;
        
        // 🔥 修复：使用所有渲染器进行闪烁效果，确保透明度正确恢复
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        if (renderers.Length > 0)
        {
            // 保存所有原始颜色
            Color[] originalColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                originalColors[i] = renderers[i].color;
            }
            
            // 闪烁效果
            for (float t = 0; t < invulnerabilityTime; t += 0.1f)
            {
                float alpha = t % 0.2f < 0.1f ? 0.5f : 1f;
                
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null)
                    {
                        Color color = originalColors[i];
                        color.a = alpha;
                        renderers[i].color = color;
                    }
                }
                
                yield return new WaitForSeconds(0.1f);
            }
            
            // 🔥 关键修复：确保所有渲染器恢复原始颜色
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].color = originalColors[i];
                }
            }
        }
        else
        {
            yield return new WaitForSeconds(invulnerabilityTime);
        }
        
        isInvulnerable = false;
        activeTransparencyCoroutine = null;
    }
    
    #region 网络同步视觉效果
    
    /// <summary>
    /// 网络同步的死亡视觉效果
    /// </summary>
    private IEnumerator NetworkDeathEffects()
    {
        Debug.Log($"[网络同步] 开始玩家 {playerController?.playerID} 死亡视觉效果");
        
        // 等待死亡音效开始播放
        yield return new WaitForSeconds(0.1f);
        
        // 播放死亡动画
        yield return StartCoroutine(PlayDeathAnimation());
        
        // 执行淡出效果
        yield return StartCoroutine(FadeOutPlayer());
        
        // 设置碰撞器为trigger，避免物理碰撞但保持检测能力
        Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
        foreach (var col in colliders)
        {
            col.isTrigger = true; // 设置为trigger而不是禁用
        }
        
        Debug.Log($"[网络同步] 玩家 {playerController?.playerID} 死亡视觉效果完成");
    }
    
    /// <summary>
    /// 延迟强制同步死亡视觉状态
    /// </summary>
    private IEnumerator DelayedDeathVisualSync()
    {
        // 等待死亡视觉效果完成
        yield return new WaitForSeconds(2.5f);
        
        if (isDead && PhotonNetwork.IsConnected && photonView.IsMine)
        {
            // 强制同步为死亡状态，半透明
            photonView.RPC("ForceVisualStateSync", RpcTarget.All, false, 0.3f);
            Debug.Log($"[死亡同步] 强制同步玩家 {playerController?.playerID} 死亡视觉状态");
        }
    }
    
    /// <summary>
    /// 网络同步的重生视觉效果
    /// </summary>
    private IEnumerator NetworkRespawnEffects()
    {
        Debug.Log($"[网络同步] 开始玩家 {playerController?.playerID} 重生视觉效果");
        
        // 先确保基本状态正确
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        if (renderers.Length > 0)
        {
            foreach (var renderer in renderers)
            {
                Color color = renderer.color;
                color.a = 0.3f; // 设置为死亡时的透明度，准备淡入
                renderer.color = color;
            }
        }
        
        // 恢复碰撞器正常状态
        Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
        foreach (var col in colliders)
        {
            col.isTrigger = false; // 恢复正常碰撞
        }
        
        // 恢复视觉效果
        yield return StartCoroutine(FadeInPlayer());
        
        // 重生无敌保护
        yield return StartCoroutine(RespawnInvulnerability());
        
        // 最终确保完全不透明
        if (renderers.Length > 0)
        {
            foreach (var renderer in renderers)
            {
                Color color = renderer.color;
                color.a = 1f;
                renderer.color = color;
            }
        }
        
        // 确保UI正确显示70%血量
        UpdateUI();
        
        Debug.Log($"[网络同步] 玩家 {playerController?.playerID} 重生视觉效果完成 - 血量: {currentHealth}/{maxHealth} (70%)");
    }
    
    #endregion
    
    #region 特效与音效
    
    /// <summary>
    /// 播放受伤特效
    /// </summary>
    private void PlayDamageEffect(float damage)
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayRandomTakeDamageSound();
        }
        
        // 🔥 添加打击感效果 - 屏幕闪红和摄像机震动
        if (HitFeedback.Instance != null)
        {
            HitFeedback.Instance.Hit(damage);
        }
    }
    
    /// <summary>
    /// 播放死亡特效
    /// </summary>
    private void PlayDeathEffect()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayRandomPlayerDieSound();
        }
    }
    
    /// <summary>
    /// 播放治疗特效
    /// </summary>
    private void PlayHealEffect(float amount)
    {
        // 可以在这里添加治疗特效
    }
    
    /// <summary>
    /// 播放重生特效
    /// </summary>
    private void PlayRespawnEffect()
    {
        // TODO:添加重生特效
    }
    
    #endregion
    
    #region 道具属性管理
    
    /// <summary>
    /// 设置基础属性加成
    /// </summary>
    public void SetBasicBonuses(float maxHealthBonus, float healthRegenBonus, float moveSpeedMult, float damageReductionBonus)
    {
        this.maxHealthBonus = maxHealthBonus;
        this.healthRegenBonus = healthRegenBonus;
        this.moveSpeedMultiplier = moveSpeedMult;
        this.damageReductionBonus = damageReductionBonus;
        
        // 应用最大生命值变化
        ApplyMaxHealthChange();
        
        Debug.Log($"基础属性已更新 - 最大生命值: +{maxHealthBonus}, 生命回复: +{healthRegenBonus}/s, 移动速度: x{moveSpeedMult}, 伤害减免: +{damageReductionBonus * 100}%");
    }
    
    /// <summary>
    /// 设置武器属性加成
    /// </summary>
    public void SetWeaponBonuses(float damageMult, float fireRateMult, float bulletSpeedMult, float ammoCapacityMult, float reloadSpeedMult)
    {
        this.damageMultiplier = damageMult;
        this.fireRateMultiplier = fireRateMult;
        this.bulletSpeedMultiplier = bulletSpeedMult;
        this.ammoCapacityMultiplier = ammoCapacityMult;
        this.reloadSpeedMultiplier = reloadSpeedMult;
        
        Debug.Log($"武器属性已更新 - 伤害: x{damageMult}, 射速: x{fireRateMult}, 子弹速度: x{bulletSpeedMult}, 弹药容量: x{ammoCapacityMult}, 装弹速度: x{reloadSpeedMult}");
    }
    
    /// <summary>
    /// 设置特殊效果加成
    /// </summary>
    public void SetSpecialEffectBonuses(float critChanceBonus, float critDamageMult, float pierceChanceBonus, int bounceCountBonus, float explosionRadiusMult)
    {
        this.criticalChanceBonus = critChanceBonus;
        this.criticalDamageMultiplier = critDamageMult;
        this.pierceChanceBonus = pierceChanceBonus;
        this.bounceCountBonus = bounceCountBonus;
        this.explosionRadiusMultiplier = explosionRadiusMult;
        
        Debug.Log($"特殊效果已更新 - 暴击率: +{critChanceBonus * 100}%, 暴击伤害: x{critDamageMult}, 穿透: +{pierceChanceBonus * 100}%, 弹跳: +{bounceCountBonus}, 爆炸半径: x{explosionRadiusMult}");
    }
    
    /// <summary>
    /// 设置经济属性加成
    /// </summary>
    public void SetEconomicBonuses(float coinMult, float dropRateMult, float shopDiscountBonus)
    {
        this.coinMultiplier = coinMult;
        this.dropRateMultiplier = dropRateMult;
        this.shopDiscountBonus = shopDiscountBonus;
        
        Debug.Log($"经济属性已更新 - 金币: x{coinMult}, 掉落率: x{dropRateMult}, 商店折扣: {shopDiscountBonus * 100}%");
    }
    
    /// <summary>
    /// 🔥 新增：设置子弹特效奖励
    /// </summary>
    public void SetBulletEffectBonuses(int splitCount, float splitAngle, float splitDamageRatio, int pierceCount, float pierceDamageDecay)
    {
        bulletSplitCount = splitCount;
        bulletSplitAngle = splitAngle;
        bulletSplitDamageRatio = splitDamageRatio;
        bulletPierceCount = pierceCount;
        bulletPierceDamageDecay = pierceDamageDecay;
        
        Debug.Log($"[PlayerStats] 设置子弹特效 - 分裂:{splitCount}, 角度:{splitAngle}, 伤害比例:{splitDamageRatio}, 穿透:{pierceCount}, 衰减:{pierceDamageDecay}");
    }

    /// <summary>
    /// 应用最大生命值变化
    /// </summary>
    private void ApplyMaxHealthChange()
    {
        float oldMaxHealth = maxHealth;
        float newMaxHealth = 100f + maxHealthBonus; // 假设基础生命值是100
        
        if (Mathf.Abs(newMaxHealth - oldMaxHealth) > 0.1f)
        {
            // 保持当前血量比例
            float healthRatio = currentHealth / oldMaxHealth;
            maxHealth = newMaxHealth;
            currentHealth = maxHealth * healthRatio;
            
            Debug.Log($"最大生命值从 {oldMaxHealth} 变更为 {maxHealth}，当前生命值调整为 {currentHealth}");
        }
    }
    
    /// <summary>
    /// 获取最终移动速度（包含道具加成）
    /// </summary>
    public float GetFinalMoveSpeed(float baseMoveSpeed)
    {
        return baseMoveSpeed * moveSpeedMultiplier;
    }
    
    /// <summary>
    /// 获取最终伤害（包含道具加成）
    /// </summary>
    public float GetFinalDamage(float baseDamage)
    {
        return baseDamage * damageMultiplier;
    }
    
    /// <summary>
    /// 获取最终射速（包含道具加成）
    /// </summary>
    public float GetFinalFireRate(float baseFireRate)
    {
        return baseFireRate / fireRateMultiplier; // 射速倍数越高，间隔时间越短
    }
    
    /// <summary>
    /// 获取最终子弹速度（包含道具加成）
    /// </summary>
    public float GetFinalBulletSpeed(float baseBulletSpeed)
    {
        return baseBulletSpeed * bulletSpeedMultiplier;
    }
    
    /// <summary>
    /// 获取最终弹药容量（包含道具加成）
    /// </summary>
    public int GetFinalAmmoCapacity(int baseAmmoCapacity)
    {
        return Mathf.RoundToInt(baseAmmoCapacity * ammoCapacityMultiplier);
    }
    
    /// <summary>
    /// 获取最终装弹速度（包含道具加成）
    /// </summary>
    public float GetFinalReloadSpeed(float baseReloadTime)
    {
        return baseReloadTime / reloadSpeedMultiplier; // 速度倍数越高，时间越短
    }
    
    /// <summary>
    /// 计算暴击伤害
    /// </summary>
    public float CalculateCriticalDamage(float baseDamage)
    {
        return baseDamage * criticalDamageMultiplier;
    }
    
    /// <summary>
    /// 检查是否暴击
    /// </summary>
    public bool RollCriticalHit()
    {
        return UnityEngine.Random.Range(0f, 1f) < criticalChanceBonus;
    }
    
    /// <summary>
    /// 检查是否穿透
    /// </summary>
    public bool RollPierceHit()
    {
        return UnityEngine.Random.Range(0f, 1f) < pierceChanceBonus;
    }
    
    /// <summary>
    /// 计算最终受到的伤害（包含伤害减免）
    /// </summary>
    public float CalculateFinalDamageReceived(float incomingDamage)
    {
        float damageReduction = Mathf.Clamp01(damageReductionBonus);
        return incomingDamage * (1f - damageReduction);
    }
    
    /// <summary>
    /// 获取最终金币数量（包含金币倍数）
    /// </summary>
    public int GetFinalCoinAmount(int baseCoinAmount)
    {
        return Mathf.RoundToInt(baseCoinAmount * coinMultiplier);
    }
    
    #endregion

    #region 网络同步
    
    /// <summary>
    /// 同步状态
    /// </summary>
    [PunRPC]
    private void SyncStats(float health)
    {
        currentHealth = health;
        
        // 更新UI
        UpdateUI();
    }

    // 已删除 - ApplyAbilityStats方法（能力系统相关）
    
    /// <summary>
    /// 同步死亡
    /// </summary>
    [PunRPC]
    private void SyncDeath()
    {
        isDead = true;
        currentHealth = 0;
        
        // 修改玩家标签为DeathPlayer，防止敌人继续追踪
        gameObject.tag = "DeathPlayer";
        Debug.Log($"[网络同步] 玩家 {playerController?.playerID} 标签已修改为 DeathPlayer");
        
        // 通知玩家控制器（只在远程客户端调用，因为本地已经在Die()方法中调用过了）
        if (playerController != null && !photonView.IsMine)
        {
            playerController.Die();
        }
        
        // 播放死亡特效和音效
        PlayDeathEffect();
        
        // 开始网络同步的死亡视觉效果
        StartCoroutine(NetworkDeathEffects());
    }
    
    /// <summary>
    /// 同步重生
    /// </summary>
    [PunRPC]
    private void SyncRespawn(Vector3 position)
    {
        // 重置状态
        isDead = false;
        currentHealth = Mathf.RoundToInt(maxHealth * 0.7f); // 复活时恢复70%血量
        
        // 恢复玩家标签为Player，使敌人能够重新追踪
        gameObject.tag = "Player";
        Debug.Log($"[网络同步] 玩家 {playerController?.playerID} 标签已恢复为 Player");
        
        // 恢复PlayerController状态  
        if (playerController != null)
        {
            playerController.Revive();
        }
        
        // 设置位置
        transform.position = position;
        
        // 重新激活玩家
        gameObject.SetActive(true);
        
        // 开始网络同步的重生视觉效果
        StartCoroutine(NetworkRespawnEffects());
        
        // 播放重生特效
        PlayRespawnEffect();
        
        // 确保控制器状态正确
        if (playerController != null)
        {
            playerController.Revive();
        }
        
        // 强制更新UI显示血量
        UpdateUI();
        
        Debug.Log($"[网络同步] 重生完成 - 血量恢复至 {currentHealth}/{maxHealth} (70%)");
    }
    
    /// <summary>
    /// 强制同步视觉状态 - 用于修复视觉不一致问题
    /// </summary>
    [PunRPC]
    private void ForceVisualStateSync(bool isAlive, float alpha)
    {
        Debug.Log($"[强制同步] 玩家 {playerController?.playerID} 视觉状态 - 存活: {isAlive}, 透明度: {alpha}");
        
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        if (renderers.Length > 0)
        {
            foreach (var renderer in renderers)
            {
                Color color = renderer.color;
                color.a = alpha;
                renderer.color = color;
            }
        }
        
        // 同步碰撞器状态
        Collider2D[] colliders = GetComponentsInChildren<Collider2D>();
        foreach (var col in colliders)
        {
            col.isTrigger = !isAlive; // 死亡时为trigger，复活时恢复正常
        }
        
        // 同步控制器状态和标签
        if (playerController != null && isAlive)
        {
            playerController.SetControlEnabled(true);
            gameObject.tag = "Player"; // 确保标签正确
        }
        else if (playerController != null && !isAlive)
        {
            gameObject.tag = "DeathPlayer"; // 确保死亡标签正确
        }
    }
    
    #endregion

    #region IPunObservable 实现
    
    /// <summary>
    /// 网络同步数据
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 发送数据
            stream.SendNext(currentHealth);
            stream.SendNext(maxHealth);
            stream.SendNext(isDead);
            
            // 🔥 新增：同步子弹特效属性
            stream.SendNext(bulletSplitCount);
            stream.SendNext(bulletSplitAngle);
            stream.SendNext(bulletSplitDamageRatio);
            stream.SendNext(bulletPierceCount);
            stream.SendNext(bulletPierceDamageDecay);
        }
        else
        {
            // 接收数据
            float networkHealth = (float)stream.ReceiveNext();
            float networkMaxHealth = (float)stream.ReceiveNext();
            bool networkIsDead = (bool)stream.ReceiveNext();
            
            // 🔥 新增：接收子弹特效属性
            int networkSplitCount = (int)stream.ReceiveNext();
            float networkSplitAngle = (float)stream.ReceiveNext();
            float networkSplitDamageRatio = (float)stream.ReceiveNext();
            int networkPierceCount = (int)stream.ReceiveNext();
            float networkPierceDamageDecay = (float)stream.ReceiveNext();
            
            // 应用接收到的数据
            currentHealth = networkHealth;
            maxHealth = networkMaxHealth;
            isDead = networkIsDead;
            
            // 🔥 应用子弹特效属性
            bulletSplitCount = networkSplitCount;
            bulletSplitAngle = networkSplitAngle;
            bulletSplitDamageRatio = networkSplitDamageRatio;
            bulletPierceCount = networkPierceCount;
            bulletPierceDamageDecay = networkPierceDamageDecay;
        }
    }
    
    #endregion

    /// <summary>
    /// 🔥 新增：获取当前玩家的道具效果值
    /// </summary>
    public float GetItemEffectValue(ItemEffectType effectType)
    {
        // 检查ItemManager是否存在
        if (ItemManager.Instance == null)
        {
            return 0f;
        }
        
        // 🔥 重要：只有本地玩家才能从ItemManager获取效果值
        // 远程玩家的道具效果已经通过PlayerStats的属性同步了
        if (IsLocalPlayer())
        {
            return ItemManager.Instance.GetEffectValue(effectType);
        }
        else
        {
            // 🔥 对于远程玩家，从同步的PlayerStats属性中获取
            return GetSyncedEffectValue(effectType);
        }
    }
    
    /// <summary>
    /// 🔥 新增：从同步的PlayerStats属性获取效果值
    /// </summary>
    private float GetSyncedEffectValue(ItemEffectType effectType)
    {
        // 将PlayerStats的同步属性转换回道具效果值
        switch (effectType)
        {
            case ItemEffectType.SplitCount:
                return bulletSplitCount;
                
            case ItemEffectType.SplitAngle:
                return bulletSplitAngle;
                
            case ItemEffectType.SplitDamage:
                return bulletSplitDamageRatio;
                
            case ItemEffectType.PierceCount:
                return bulletPierceCount;
                
            case ItemEffectType.PierceDamageDecay:
                return bulletPierceDamageDecay;
                
            // 对于已经同步的基础属性，可以从倍数计算回原始值
            case ItemEffectType.Damage:
                return damageMultiplier - 1f;
                
            case ItemEffectType.FireRate:
                return 1f - fireRateMultiplier; // 射速的逻辑是相反的
                
            case ItemEffectType.BulletSpeed:
                return bulletSpeedMultiplier - 1f;
                
            case ItemEffectType.AmmoCapacity:
                return ammoCapacityMultiplier - 1f;
                
            case ItemEffectType.MoveSpeed:
                return moveSpeedMultiplier - 1f;
                
            default:
                return 0f;
        }
    }
} 