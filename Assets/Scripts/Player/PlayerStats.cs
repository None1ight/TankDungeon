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
    
    [Header("护盾设置")]
    public bool hasShield = false;             // 是否有护盾
    public float maxShield = 50f;              // 最大护盾值
    public float currentShield = 0f;           // 当前护盾值
    public float shieldRegenRate = 5f;         // 护盾每秒恢复量
    public float shieldRegenDelay = 3f;        // 护盾破裂后多久开始恢复
    public float shieldDamageReduction = 0.7f; // 护盾伤害减免 (70%)
    
    [Header("能量设置")]
    public float maxEnergy = 100f;
    public float currentEnergy = 100f;
    public float energyRegenRate = 10f;        // 每秒恢复量
    public float energyRegenDelay = 1f;        // 使用能量后多久开始恢复
    
    [Header("状态效果")]
    public bool isInvulnerable = false;        // 是否无敌
    public float invulnerabilityTime = 0.5f;   // 受伤后的无敌时间

    
    // 内部状态
    private float lastDamageTime = -999f;      // 上次受伤时间
    private float lastShieldBreakTime = -999f; // 上次护盾破裂时间
    private float lastEnergyUseTime = -999f;   // 上次使用能量的时间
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
        currentEnergy = maxEnergy;
        
        if (hasShield)
        {
            currentShield = maxShield;
        }
    }
    
    private void Update()
    {
        if (isDead) return;
        
        // 处理自然恢复，只有当数值改变时才更新UI
        bool needsUIUpdate = false;
        
        float oldHealth = currentHealth;
        float oldShield = currentShield;
        float oldEnergy = currentEnergy;
        
        RegenerateHealth();
        RegenerateShield();
        RegenerateEnergy();
        
        // 检查是否有任何数值发生变化
        if (Mathf.Abs(currentHealth - oldHealth) > 0.01f ||
            Mathf.Abs(currentShield - oldShield) > 0.01f ||
            Mathf.Abs(currentEnergy - oldEnergy) > 0.01f)
        {
            needsUIUpdate = true;
        }
        
        // 只有在数值发生变化时才更新Ui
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
        if (healthRegenRate <= 0) return;
        
        if (Time.time > lastDamageTime + healthRegenDelay && currentHealth < maxHealth)
        {
            currentHealth += healthRegenRate * Time.deltaTime;
            currentHealth = Mathf.Min(currentHealth, maxHealth);
        }
    }
    
    /// <summary>
    /// 自然恢复护盾
    /// </summary>
    private void RegenerateShield()
    {
        if (!hasShield || shieldRegenRate <= 0) return;
        
        if (Time.time > lastShieldBreakTime + shieldRegenDelay && currentShield < maxShield)
        {
            currentShield += shieldRegenRate * Time.deltaTime;
            currentShield = Mathf.Min(currentShield, maxShield);
        }
    }
    
    /// <summary>
    /// 自然恢复能量
    /// </summary>
    private void RegenerateEnergy()
    {
        if (energyRegenRate <= 0) return;
        
        if (Time.time > lastEnergyUseTime + energyRegenDelay && currentEnergy < maxEnergy)
        {
            currentEnergy += energyRegenRate * Time.deltaTime;
            currentEnergy = Mathf.Min(currentEnergy, maxEnergy);
        }
    }
    
    /// <summary>
    /// 更新UI显示
    /// </summary>
    private void UpdateUI()
    {
        // 只有本地玩家才更新UI血条
        if (IsLocalPlayer())
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.UpdateHealthBar(currentHealth, maxHealth);
            }
             // TODO: 其他条的更新
        }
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
        
        // 计算实际伤害
        float actualDamage = damage;
        
        // 如果有护盾，先扣除护盾值
        if (hasShield && currentShield > 0)
        {
            float reducedDamage = damage * shieldDamageReduction;
            float shieldDamage = Mathf.Min(reducedDamage, currentShield);
            
            currentShield -= shieldDamage;
            actualDamage -= shieldDamage / shieldDamageReduction;
            
            if (currentShield <= 0)
            {
                // 护盾破裂
                lastShieldBreakTime = Time.time;
                PlayShieldBreakEffect();
            }
            else
            {
                PlayShieldHitEffect();
            }
        }
        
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
                // 短暂无敌
                StartCoroutine(TemporaryInvulnerability());
            }
        }
        
        // 同步到其他客户端
        if (photonView.IsMine)
        {
            photonView.RPC("SyncStats", RpcTarget.Others, currentHealth, currentShield, currentEnergy);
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
            photonView.RPC("SyncStats", RpcTarget.Others, currentHealth, currentShield, currentEnergy);
        }
    }
    
    /// <summary>
    /// 恢复护盾
    /// </summary>
    public void RestoreShield(float amount)
    {
        if (isDead || !hasShield) return;
        
        float oldShield = currentShield;
        currentShield += amount;
        currentShield = Mathf.Min(currentShield, maxShield);
        
        Debug.Log($"玩家恢复护盾 - 原护盾值: {oldShield}, 恢复量: {amount}, 新护盾值: {currentShield}");
        
        // 立即更新UI
        UpdateUI();
        
        // 播放护盾恢复特效
        PlayShieldRechargeEffect(amount);
        
        // 同步到其他客户端
        if (photonView.IsMine)
        {
            photonView.RPC("SyncStats", RpcTarget.Others, currentHealth, currentShield, currentEnergy);
        }
    }
    
    /// <summary>
    /// 消耗能量
    /// </summary>
    public bool UseEnergy(float amount)
    {
        if (isDead) return false;
        
        if (currentEnergy >= amount)
        {
            float oldEnergy = currentEnergy;
            currentEnergy -= amount;
            lastEnergyUseTime = Time.time;
            
            Debug.Log($"玩家消耗能量 - 原能量值: {oldEnergy}, 消耗量: {amount}, 新能量值: {currentEnergy}");
            
            // 立即更新UI
            UpdateUI();
            
            // 同步到其他客户端
            if (photonView.IsMine)
            {
                photonView.RPC("SyncStats", RpcTarget.Others, currentHealth, currentShield, currentEnergy);
            }
            
            return true;
        }
        
        return false;
    }
    
    /// <summary>
    /// 恢复能量
    /// </summary>
    public void RestoreEnergy(float amount)
    {
        if (isDead) return;
        
        float oldEnergy = currentEnergy;
        currentEnergy += amount;
        currentEnergy = Mathf.Min(currentEnergy, maxEnergy);
        
        Debug.Log($"玩家恢复能量 - 原能量值: {oldEnergy}, 恢复量: {amount}, 新能量值: {currentEnergy}");
        
        // 立即更新UI
        UpdateUI();
        
        // 同步到其他客户端
        if (photonView.IsMine)
        {
            photonView.RPC("SyncStats", RpcTarget.Others, currentHealth, currentShield, currentEnergy);
        }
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
        
        // === 第二阶段：禁用控制和输入 ===
        if (playerController != null)
        {
            // 禁用玩家控制但不立即销毁
            playerController.SetControlEnabled(false);
            
            // 停止所有移动
            Rigidbody2D rb = playerController.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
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
        currentEnergy = maxEnergy;
        
        if (hasShield)
        {
            currentShield = maxShield;
        }
        
        // 恢复玩家标签为Player，使敌人能够重新追踪
        gameObject.tag = "Player";
        
        // 恢复PlayerController状态
        if (playerController != null)
        {
            playerController.SetControlEnabled(true);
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
            for (float t = 0; t < protectionTime; t += 0.2f)
            {
                // 切换透明度
                float alpha = (t % 0.4f < 0.2f) ? 0.5f : 1f;
                
                foreach (var renderer in renderers)
                {
                    Color color = renderer.color;
                    color.a = alpha;
                    renderer.color = color;
                }
                
                yield return new WaitForSeconds(0.2f);
            }
            
            // 恢复完全不透明
            foreach (var renderer in renderers)
            {
                Color color = renderer.color;
                color.a = 1f;
                renderer.color = color;
            }
        }
        else
        {
            yield return new WaitForSeconds(protectionTime);
        }
        
        isInvulnerable = false;
        Debug.Log("重生无敌保护结束");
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
        
        // 闪烁效果
        SpriteRenderer renderer = GetComponentInChildren<SpriteRenderer>();
        if (renderer != null)
        {
            Color originalColor = renderer.color;
            
            for (float t = 0; t < invulnerabilityTime; t += 0.1f)
            {
                renderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, 
                                          t % 0.2f < 0.1f ? 0.5f : 1f);
                yield return new WaitForSeconds(0.1f);
            }
            
            renderer.color = originalColor;
        }
        else
        {
            yield return new WaitForSeconds(invulnerabilityTime);
        }
        
        isInvulnerable = false;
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
    /// 播放护盾受击特效
    /// </summary>
    private void PlayShieldHitEffect()
    {
        // 可以在这里添加护盾受击特效
    }
    
    /// <summary>
    /// 播放护盾破裂特效
    /// </summary>
    private void PlayShieldBreakEffect()
    {
        // 可以在这里添加护盾破裂特效
    }
    
    /// <summary>
    /// 播放护盾充能特效
    /// </summary>
    private void PlayShieldRechargeEffect(float amount)
    {
        // 可以在这里添加护盾充能特效
    }
    
    /// <summary>
    /// 播放重生特效
    /// </summary>
    private void PlayRespawnEffect()
    {
        // TODO:添加重生特效
    }
    
    #endregion
    
    #region 网络同步
    
    /// <summary>
    /// 同步状态
    /// </summary>
    [PunRPC]
    private void SyncStats(float health, float shield, float energy)
    {
        currentHealth = health;
        currentShield = shield;
        currentEnergy = energy;
        
        // 更新UI
        UpdateUI();
    }

    /// <summary>
    /// 应用能力状态（兼容旧代码）
    /// </summary>
    [PunRPC]
    public void ApplyAbilityStats(string abilityName, int abilityType, float value)
    {
        // 将AbilityType与对应的属性值更改关联
        switch (abilityType)
        {
            case 0: // Health
                // 增加最大生命值并恢复相应比例
                float oldMaxHealth = maxHealth;
                maxHealth += value;
                float percentHealth = currentHealth / oldMaxHealth;
                currentHealth = maxHealth * percentHealth;
                break;
                
            case 1: // MoveSpeed
                // 通知PlayerController更新移动速度
                PlayerController pc = GetComponent<PlayerController>();
                if (pc != null)
                {
                    // 如果PlayerController有设置移动速度的方法，可以调用
                }
                break;
                
            case 2: // RotationSpeed
                // 旋转速度可能在PlayerController中
                break;
                
            case 3: // FireRate
                // 射击速度可能在WeaponSystem中
                break;
                
            case 4: // BulletSpeed
                // 子弹速度可能在WeaponSystem中
                break;
                
            case 5: // Damage
                // 伤害值可能在WeaponSystem中
                break;
        }
        
        // 同步到其他客户端
        if (photonView.IsMine)
        {
            photonView.RPC("SyncStats", RpcTarget.Others, currentHealth, currentShield, currentEnergy);
        }
    }
    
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
        
        // 通知玩家控制器
        if (playerController != null)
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
        currentEnergy = maxEnergy;
        
        if (hasShield)
        {
            currentShield = maxShield;
        }
        
        // 恢复玩家标签为Player，使敌人能够重新追踪
        gameObject.tag = "Player";
        Debug.Log($"[网络同步] 玩家 {playerController?.playerID} 标签已恢复为 Player");
        
        // 恢复PlayerController状态  
        if (playerController != null)
        {
            playerController.SetControlEnabled(true);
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
            playerController.SetControlEnabled(true);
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
            // 发送数据到其他客户端
            stream.SendNext(currentHealth);
            stream.SendNext(currentShield);
            stream.SendNext(currentEnergy);
            stream.SendNext(hasShield);
        }
        else
        {
            // 从其他客户端接收数据
            currentHealth = (float)stream.ReceiveNext();
            currentShield = (float)stream.ReceiveNext();
            currentEnergy = (float)stream.ReceiveNext();
            hasShield = (bool)stream.ReceiveNext();
        }
    }
    
    #endregion
} 