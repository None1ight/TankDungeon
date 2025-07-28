using UnityEngine;
using Photon.Pun;
using System;

[System.Serializable]
public class PlayerStats : MonoBehaviourPun, IPunObservable
{
    [Header("基础属性")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth = 100f;
    [SerializeField] private float baseSpeed = 5f;
    [SerializeField] private float baseDamage = 25f;
    [SerializeField] private float baseFireRate = 0.5f;
    [SerializeField] private float baseBulletSpeed = 10f;
    [SerializeField] private float baseRotationSpeed = 180f;

    [Header("当前属性修正系数")]
    [SerializeField] private float speedMultiplier = 1f;
    [SerializeField] private float damageMultiplier = 1f;
    [SerializeField] private float fireRateMultiplier = 1f;
    [SerializeField] private float bulletSpeedMultiplier = 1f;
    [SerializeField] private float rotationSpeedMultiplier = 1f;
    [SerializeField] private float healthMultiplier = 1f;

    // 事件
    public static event Action<int, float, float> OnHealthChanged; // 玩家ID, 当前血量, 最大血量
    public static event Action<int> OnPlayerDied; // 玩家ID
    public static event Action<int, PlayerStats> OnStatsChanged; // 玩家ID, 新属性

    // 属性访问器
    public float MaxHealth => maxHealth * healthMultiplier;
    public float CurrentHealth => currentHealth;
    public float Speed => baseSpeed * speedMultiplier;
    public float Damage => baseDamage * damageMultiplier;
    public float FireRate => baseFireRate / fireRateMultiplier; // 注意：倍率越高，射击间隔越短
    public float BulletSpeed => baseBulletSpeed * bulletSpeedMultiplier;
    public float RotationSpeed => baseRotationSpeed * rotationSpeedMultiplier;
    public bool IsAlive => currentHealth > 0;

    private PlayerController playerController;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        currentHealth = MaxHealth;
    }

    private void Start()
    {
        // 初始化时通知UI更新
        if (playerController != null)
        {
            OnHealthChanged?.Invoke(playerController.playerID, currentHealth, MaxHealth);
            OnStatsChanged?.Invoke(playerController.playerID, this);
        }
    }

    #region 生命值管理
    [PunRPC]
    public void TakeDamage(float damage, int attackerID)
    {
        if (!IsAlive) return;

        currentHealth = Mathf.Max(0, currentHealth - damage);
        if (playerController != null)
        {
            OnHealthChanged?.Invoke(playerController.playerID, currentHealth, MaxHealth);
        }

        // 播放受伤效果
        if (photonView.IsMine)
        {
            // 只有本地玩家播放受伤效果
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlaySound("TakeDamage");
        }

        if (currentHealth <= 0)
        {
            Die(attackerID);
        }
    }

    [PunRPC]
    public void Heal(float amount)
    {
        if (!IsAlive) return;

        currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
        if (playerController != null)
        {
            OnHealthChanged?.Invoke(playerController.playerID, currentHealth, MaxHealth);
        }
    }

    [PunRPC]
    public void SetHealth(float newHealth)
    {
        currentHealth = Mathf.Clamp(newHealth, 0, MaxHealth);
        if (playerController != null)
        {
            OnHealthChanged?.Invoke(playerController.playerID, currentHealth, MaxHealth);
        }

        if (currentHealth <= 0 && IsAlive)
        {
            Die(-1); // 未知原因死亡
        }
    }

    private void Die(int killerID)
    {
        currentHealth = 0;
        if (playerController != null)
        {
            OnPlayerDied?.Invoke(playerController.playerID);
        }
        Debug.Log("玩家死亡");
        if (photonView.IsMine)
        {
            // 通知游戏管理器
            if (GameManager.Instance != null)
                GameManager.Instance.CheckGameOver();
            
            // 播放死亡音效
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlaySound("PlayerDie");
        }

        // 修复：只在血量真正为0时才禁用控制
        if (playerController != null && currentHealth <= 0)
        {
            playerController.isAlive = false;
            Debug.Log("玩家死亡，禁用控制");
        }
    }
    #endregion

    #region 属性修改
    [PunRPC]
    public void ApplyAbilityStats(string abilityName, int abilityType, float value)
    {
        AbilityType type = (AbilityType)abilityType;
        
        switch (type)
        {
            case AbilityType.Health:
                // 提升最大血量并恢复相应比例的生命值
                float oldMaxHealth = MaxHealth;
                healthMultiplier += value;
                float newMaxHealth = MaxHealth;
                float healthIncrease = newMaxHealth - oldMaxHealth;
                currentHealth += healthIncrease; // 增加当前血量
                break;
                
            case AbilityType.MoveSpeed:
                speedMultiplier += value;
                break;
                
            case AbilityType.RotationSpeed:
                rotationSpeedMultiplier += value;
                break;
                
            case AbilityType.FireRate:
                fireRateMultiplier += value;
                break;
                
            case AbilityType.BulletSpeed:
                bulletSpeedMultiplier += value;
                break;
                
            case AbilityType.Damage:
                damageMultiplier += value;
                break;
        }

        // ✅ 优化：标记属性变化用于网络同步
        MarkStatsChanged();
        
        // 通知属性变化
        if (playerController != null)
        {
            OnStatsChanged?.Invoke(playerController.playerID, this);
            OnHealthChanged?.Invoke(playerController.playerID, currentHealth, MaxHealth);
        }
        
        Debug.Log($"玩家 {(playerController != null ? playerController.playerID : -1)} 应用能力: {abilityName} - {type} +{value}");
    }

    public void ResetStats()
    {
        speedMultiplier = 1f;
        damageMultiplier = 1f;
        fireRateMultiplier = 1f;
        bulletSpeedMultiplier = 1f;
        rotationSpeedMultiplier = 1f;
        healthMultiplier = 1f;
        currentHealth = MaxHealth;
        
        // ✅ 优化：标记属性变化用于网络同步
        MarkStatsChanged();
        
        if (playerController != null)
        {
            OnStatsChanged?.Invoke(playerController.playerID, this);
            OnHealthChanged?.Invoke(playerController.playerID, currentHealth, MaxHealth);
        }
    }
    #endregion

    #region 网络同步
    // 添加同步阈值变量
    private float lastSyncedHealth = -1f;
    private float healthSyncThreshold = 1f; // 血量变化超过1点才同步
    private bool statsChanged = false; // 属性是否有变化
    
    /// <summary>
    /// 网络同步
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // ✅ 优化：只同步必要的数据
            stream.SendNext(currentHealth);
            
            // 只在属性变化时同步修正系数（打包发送）
            stream.SendNext(statsChanged);
            if (statsChanged)
            {
                // 将6个float压缩为一个字符串传输
                string statsData = $"{speedMultiplier:F2}|{damageMultiplier:F2}|{fireRateMultiplier:F2}|{bulletSpeedMultiplier:F2}|{rotationSpeedMultiplier:F2}|{healthMultiplier:F2}";
                stream.SendNext(statsData);
                statsChanged = false; // 重置标记
            }
        }
        else
        {
            // 接收数据
            float networkHealth = (float)stream.ReceiveNext();
            
            // 只在血量有明显变化时更新
            if (Mathf.Abs(networkHealth - currentHealth) >= healthSyncThreshold)
            {
                currentHealth = networkHealth;
            }
            
            // 接收属性变化标记
            bool hasStatsChanged = (bool)stream.ReceiveNext();
            if (hasStatsChanged)
            {
                string statsData = (string)stream.ReceiveNext();
                string[] values = statsData.Split('|');
                
                if (values.Length == 6)
                {
                    speedMultiplier = float.Parse(values[0]);
                    damageMultiplier = float.Parse(values[1]);
                    fireRateMultiplier = float.Parse(values[2]);
                    bulletSpeedMultiplier = float.Parse(values[3]);
                    rotationSpeedMultiplier = float.Parse(values[4]);
                    healthMultiplier = float.Parse(values[5]);
                }
            }
        }
    }
    
    /// <summary>
    /// 标记属性已变化，用于同步优化
    /// </summary>
    private void MarkStatsChanged()
    {
        statsChanged = true;
    }
    #endregion

    #region 调试信息
    
    [ContextMenu("显示当前属性")]
    public void ShowCurrentStats()
    {
        int playerId = playerController != null ? playerController.playerID : -1;
        Debug.Log($"玩家 {playerId} 当前属性:");
        Debug.Log($"生命值: {currentHealth}/{MaxHealth}");
        Debug.Log($"速度: {Speed}");
        Debug.Log($"伤害: {Damage}");
        Debug.Log($"射速: {FireRate}");
        Debug.Log($"子弹速度: {BulletSpeed}");
        Debug.Log($"旋转速度: {RotationSpeed}");
    }
    #endregion
} 