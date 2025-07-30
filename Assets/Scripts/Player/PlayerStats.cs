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
    
    [Header("UI元素")]
    public Image healthBar;
    public Image shieldBar;
    public Image energyBar;
    
    // 内部状态
    private float lastDamageTime = -999f;      // 上次受伤时间
    private float lastShieldBreakTime = -999f; // 上次护盾破裂时间
    private float lastEnergyUseTime = -999f;   // 上次使用能量的时间
    private bool isDead = false;               // 是否已死亡
    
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
        
        // 处理自然恢复
        RegenerateHealth();
        RegenerateShield();
        RegenerateEnergy();
        
        // 更新UI
        UpdateUI();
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
        if (healthBar != null)
        {
            healthBar.fillAmount = currentHealth / maxHealth;
        }
        
        if (shieldBar != null)
        {
            shieldBar.fillAmount = hasShield ? (currentShield / maxShield) : 0;
        }
        
        if (energyBar != null)
        {
            energyBar.fillAmount = currentEnergy / maxEnergy;
        }
    }
    
    /// <summary>
    /// 处理受伤
    /// </summary>
    public void TakeDamage(float damage)
    {
        if (isDead || isInvulnerable) return;
        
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
            currentHealth -= actualDamage;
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
    /// 恢复生命值
    /// </summary>
    public void RestoreHealth(float amount)
    {
        if (isDead) return;
        
        currentHealth += amount;
        currentHealth = Mathf.Min(currentHealth, maxHealth);
        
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
        
        currentShield += amount;
        currentShield = Mathf.Min(currentShield, maxShield);
        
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
            currentEnergy -= amount;
            lastEnergyUseTime = Time.time;
            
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
        
        currentEnergy += amount;
        currentEnergy = Mathf.Min(currentEnergy, maxEnergy);
        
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
        
        isDead = true;
        currentHealth = 0;
        
        // 通知玩家控制器
        if (playerController != null)
        {
            playerController.Die();
            
            // 触发玩家死亡事件（兼容旧代码）
            OnPlayerDied?.Invoke(playerController.playerID);
        }
        
        // 播放死亡特效和音效
        PlayDeathEffect();
        
        // 同步到其他客户端
        if (photonView.IsMine)
        {
            photonView.RPC("SyncDeath", RpcTarget.Others);
        }
    }
    
    /// <summary>
    /// 重生玩家
    /// </summary>
    public void Respawn(Vector3 position)
    {
        if (!isDead) return;
        
        // 重置状态
        isDead = false;
        currentHealth = maxHealth;
        currentEnergy = maxEnergy;
        
        if (hasShield)
        {
            currentShield = maxShield;
        }
        
        // 设置位置
        transform.position = position;
        
        // 重新激活玩家
        gameObject.SetActive(true);
        
        // 播放重生特效
        PlayRespawnEffect();
        
        // 同步到其他客户端
        if (photonView.IsMine)
        {
            photonView.RPC("SyncRespawn", RpcTarget.Others, position);
        }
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
        // 可以在这里添加重生特效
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
        
        // 通知玩家控制器
        if (playerController != null)
        {
            playerController.Die();
        }
        
        // 播放死亡特效和音效
        PlayDeathEffect();
    }
    
    /// <summary>
    /// 同步重生
    /// </summary>
    [PunRPC]
    private void SyncRespawn(Vector3 position)
    {
        // 重置状态
        isDead = false;
        currentHealth = maxHealth;
        currentEnergy = maxEnergy;
        
        if (hasShield)
        {
            currentShield = maxShield;
        }
        
        // 设置位置
        transform.position = position;
        
        // 重新激活玩家
        gameObject.SetActive(true);
        
        // 播放重生特效
        PlayRespawnEffect();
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