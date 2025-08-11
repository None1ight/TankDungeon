using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }
    
    [Header("音频设置")]
    public float masterVolume = 1f;
    public float musicVolume = 0.7f;
    public float sfxVolume = 1f;
    
    [Header("音频源")]
    public AudioSource musicSource;
    public AudioSource sfxSource;
    
    [Header("音效库")]
    public AudioClip[] shootSounds;
    public AudioClip[] hitSounds;
    public AudioClip[] bulletHitSounds;
    public AudioClip[] bulletHitWallSounds;
    public AudioClip[] bulletHitEnemySounds;      // 🆕 新增
    public AudioClip[] takeDamageSounds;
    public AudioClip[] playerDieSounds;
    public AudioClip[] enemyHitSounds;
    public AudioClip[] enemyDeathSounds;
    public AudioClip[] powerUpSounds;
    public AudioClip[] explosionSounds;
    public AudioClip[] upgradeSounds;
    public AudioClip[] uiClickSounds;

    // 🆕 新增：购买相关音效
    public AudioClip[] coinSounds;               // 金币拾取
    public AudioClip[] healthSounds;             // 生命值拾取
    public AudioClip[] purchaseSounds;           // 购买成功
    public AudioClip[] purchaseFailedSounds;     // 购买失败
    public AudioClip[] itemPurchaseSounds;       // 物品购买

    // �� 新增：环境音效
    public AudioClip[] crateHitSounds;           // 箱子击中
    public AudioClip[] crateDestroySounds;       // 箱子销毁
    public AudioClip[] chestHitSounds;           // 宝箱击中
    public AudioClip[] chestOpenSounds;          // 宝箱开启

    // 🆕 新增：掉落物品音效
    public AudioClip[] itemAppearSounds;         // 物品出现
    public AudioClip[] itemPickupSounds;         // 物品拾取

    // 🆕 新增：房间门音效
    public AudioClip[] doorOpenSounds;           // 开门
    public AudioClip[] doorCloseSounds;          // 关门
    public AudioClip[] doorLockSounds;           // 锁门
    
    [Header("背景音乐")]
    public AudioClip mainMenuMusic;
    public AudioClip gameplayMusic;
    public AudioClip bossMusic;
    public AudioClip upgradeMusic;
    
    // 音效字典
    private Dictionary<string, AudioClip[]> soundDictionary;
    
    private void Awake()
    {
        // 单例模式
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeAudioManager();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void InitializeAudioManager()
    {
        // 创建音频源
        if (musicSource == null)
        {
            GameObject musicObj = new GameObject("MusicSource");
            musicObj.transform.SetParent(transform);
            musicSource = musicObj.AddComponent<AudioSource>();
            musicSource.loop = true;
            musicSource.playOnAwake = false;
        }
        
        if (sfxSource == null)
        {
            GameObject sfxObj = new GameObject("SFXSource");
            sfxObj.transform.SetParent(transform);
            sfxSource = sfxObj.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
        }
        
        // 初始化音效字典
        InitializeSoundDictionary();
        
        // 设置初始音量
        UpdateVolumes();
    }
    
    private void InitializeSoundDictionary()
    {
        soundDictionary = new Dictionary<string, AudioClip[]>
        {
            // 原有音效
            { "Shoot", shootSounds },
            { "Hit", hitSounds },
            { "BulletHit", bulletHitSounds },
            { "BulletHitWall", bulletHitWallSounds },
            { "BulletHitEnemy", bulletHitEnemySounds },      // 🆕 新增
            { "TakeDamage", takeDamageSounds },
            { "PlayerDie", playerDieSounds },
            { "EnemyHit", enemyHitSounds },
            { "EnemyDeath", enemyDeathSounds },
            { "PowerUp", powerUpSounds },
            { "Explosion", explosionSounds },
            { "Upgrade", upgradeSounds },
            { "UIClick", uiClickSounds },
            
            // 🆕 购买相关音效
            { "Coin", coinSounds },
            { "Health", healthSounds },
            { "Purchase", purchaseSounds },
            { "PurchaseFailed", purchaseFailedSounds },
            { "ItemPurchase", itemPurchaseSounds },
            
            // 🆕 环境音效
            { "CrateHit", crateHitSounds },
            { "CrateDestroy", crateDestroySounds },
            { "ChestHit", chestHitSounds },
            { "ChestOpen", chestOpenSounds },
            
            // 🆕 掉落物品音效
            { "ItemAppear", itemAppearSounds },
            { "ItemPickup", itemPickupSounds },
            
            // 🆕 房间门音效
            { "DoorOpen", doorOpenSounds },
            { "DoorClose", doorCloseSounds },
            { "DoorLock", doorLockSounds }
        };
    }
    
    public void PlaySound(string soundName)
    {
        if (soundDictionary.ContainsKey(soundName))
        {
            AudioClip[] clips = soundDictionary[soundName];
            if (clips != null && clips.Length > 0)
            {
                AudioClip clip = clips[Random.Range(0, clips.Length)];
                if (clip != null)
                {
                    sfxSource.PlayOneShot(clip, sfxVolume * masterVolume);
                }
            }
        }
        else
        {
            Debug.LogWarning($"Sound '{soundName}' not found in AudioManager");
        }
    }
    
    public void PlayMusic(AudioClip musicClip, bool fadeIn = true)
    {
        if (musicClip == null) return;
        
        if (fadeIn)
        {
            StartCoroutine(FadeInMusic(musicClip));
        }
        else
        {
            musicSource.clip = musicClip;
            musicSource.volume = musicVolume * masterVolume;
            musicSource.Play();
        }
    }
    
    public void StopMusic(bool fadeOut = true)
    {
        if (fadeOut)
        {
            StartCoroutine(FadeOutMusic());
        }
        else
        {
            musicSource.Stop();
        }
    }
    
    public void PlayMainMenuMusic()
    {
        PlayMusic(mainMenuMusic);
    }
    
    public void PlayGameplayMusic()
    {
        PlayMusic(gameplayMusic);
    }
    
    public void PlayBossMusic()
    {
        PlayMusic(bossMusic);
    }

    public void PlayUpgradeMusic()
    {
        PlayMusic(upgradeMusic);
    }
    
    public void SetMasterVolume(float volume)
    {
        masterVolume = Mathf.Clamp01(volume);
        UpdateVolumes();
    }
    
    public void SetMusicVolume(float volume)
    {
        musicVolume = Mathf.Clamp01(volume);
        UpdateVolumes();
    }
    
    public void SetSFXVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
        UpdateVolumes();
    }
    
    private void UpdateVolumes()
    {
        if (musicSource != null)
        {
            musicSource.volume = musicVolume * masterVolume;
        }
        
        if (sfxSource != null)
        {
            sfxSource.volume = sfxVolume * masterVolume;
        }
    }
    
    private IEnumerator FadeInMusic(AudioClip musicClip)
    {
        musicSource.clip = musicClip;
        musicSource.volume = 0f;
        musicSource.Play();
        
        float targetVolume = musicVolume * masterVolume;
        float fadeTime = 1f;
        float elapsedTime = 0f;
        
        while (elapsedTime < fadeTime)
        {
            elapsedTime += Time.deltaTime;
            musicSource.volume = Mathf.Lerp(0f, targetVolume, elapsedTime / fadeTime);
            yield return null;
        }
        
        musicSource.volume = targetVolume;
    }
    
    private IEnumerator FadeOutMusic()
    {
        float startVolume = musicSource.volume;
        float fadeTime = 1f;
        float elapsedTime = 0f;
        
        while (elapsedTime < fadeTime)
        {
            elapsedTime += Time.deltaTime;
            musicSource.volume = Mathf.Lerp(startVolume, 0f, elapsedTime / fadeTime);
            yield return null;
        }
        
        musicSource.Stop();
    }
    
    // 便捷音效播放方法
    public void PlayRandomShootSound()
    {
        PlaySound("Shoot");
    }
    
    public void PlayRandomHitSound()
    {
        PlaySound("Hit");
    }

    public void PlayRandomBulletHitSound()
    {
        PlaySound("BulletHit");
    }

    public void PlayRandomBulletHitWallSound()
    {
        PlaySound("BulletHitWall");
    }

    public void PlayRandomTakeDamageSound()
    {
        PlaySound("TakeDamage");
    }

    public void PlayRandomPlayerDieSound()
    {
        PlaySound("PlayerDie");
    }
    
    public void PlayRandomEnemyHitSound()
    {
        PlaySound("EnemyHit");
    }
    
    public void PlayRandomEnemyDeathSound()
    {
        PlaySound("EnemyDeath");
    }
    
    public void PlayRandomPowerUpSound()
    {
        PlaySound("PowerUp");
    }
    
    public void PlayRandomExplosionSound()
    {
        PlaySound("Explosion");
    }

    public void PlayRandomUpgradeSound()
    {
        PlaySound("Upgrade");
    }

    public void PlayRandomUIClickSound()
    {
        PlaySound("UIClick");
    }

    // 🆕 新增便捷音效播放方法
    public void PlayRandomCoinSound()
    {
        PlaySound("Coin");
    }

    public void PlayRandomHealthSound()
    {
        PlaySound("Health");
    }

    public void PlayRandomPurchaseSound()
    {
        PlaySound("Purchase");
    }

    public void PlayRandomPurchaseFailedSound()
    {
        PlaySound("PurchaseFailed");
    }

    public void PlayRandomItemPurchaseSound()
    {
        PlaySound("ItemPurchase");
    }

    public void PlayRandomBulletHitEnemySound()
    {
        PlaySound("BulletHitEnemy");
    }

    public void PlayRandomCrateHitSound()
    {
        PlaySound("CrateHit");
    }

    public void PlayRandomCrateDestroySound()
    {
        PlaySound("CrateDestroy");
    }

    public void PlayRandomChestHitSound()
    {
        PlaySound("ChestHit");
    }

    public void PlayRandomChestOpenSound()
    {
        PlaySound("ChestOpen");
    }

    public void PlayRandomItemAppearSound()
    {
        PlaySound("ItemAppear");
    }

    public void PlayRandomItemPickupSound()
    {
        PlaySound("ItemPickup");
    }

    public void PlayRandomDoorOpenSound()
    {
        PlaySound("DoorOpen");
    }

    public void PlayRandomDoorCloseSound()
    {
        PlaySound("DoorClose");
    }

    public void PlayRandomDoorLockSound()
    {
        PlaySound("DoorLock");
    }

    /// <summary>
    /// 直接播放指定的AudioClip（用于武器系统等需要特定音效的场景）
    /// </summary>
    /// <param name="audioClip">要播放的音效</param>
    /// <param name="volumeScale">音量倍数（0-1）</param>
    public void PlaySoundClip(AudioClip audioClip, float volumeScale = 1f)
    {
        if (audioClip == null)
        {
            Debug.LogWarning("尝试播放空的AudioClip");
            return;
        }

        if (sfxSource == null)
        {
            Debug.LogWarning("SFX音源未初始化");
            return;
        }

        // 直接播放指定的AudioClip
        float finalVolume = Mathf.Clamp01(volumeScale) * sfxVolume * masterVolume;
        sfxSource.PlayOneShot(audioClip, finalVolume);
        
        Debug.Log($"播放武器音效: {audioClip.name}, 音量: {finalVolume:F2}");
    }

    /// <summary>
    /// 专门为武器系统提供的射击音效播放方法
    /// </summary>
    /// <param name="weaponData">武器数据</param>
    public void PlayWeaponShootSound(WeaponData weaponData)
    {
        if (weaponData?.shootSound != null)
        {
            PlaySoundClip(weaponData.shootSound);
            Debug.Log($"[音效播放] 武器射击音效: {weaponData.weaponName} - {weaponData.shootSound.name}");
        }
        else
        {
            // 如果武器没有配置音效，使用通用射击音效
            PlayRandomShootSound();
            Debug.Log($"[音效播放] 使用通用射击音效，武器: {weaponData?.weaponName ?? "未知"}");
        }
    }

    /// <summary>
    /// 专门为武器系统提供的装弹音效播放方法
    /// </summary>
    /// <param name="weaponData">武器数据</param>
    public void PlayWeaponReloadSound(WeaponData weaponData)
    {
        if (weaponData?.reloadSound != null)
        {
            PlaySoundClip(weaponData.reloadSound);
        }
        else
        {
            Debug.Log($"武器 {weaponData?.weaponName} 没有配置装弹音效，使用静默装弹");
        }
    }

    /// <summary>
    /// 🆕 武器切换时播放测试音效，让玩家听到新武器的声音
    /// </summary>
    /// <param name="weaponData">新切换到的武器数据</param>
    public void PlayWeaponSwitchTestSound(WeaponData weaponData)
    {
        if (weaponData?.shootSound != null)
        {
            // 播放较小音量的武器音效作为切换提示
            PlaySoundClip(weaponData.shootSound, 0.6f);
            Debug.Log($"[武器切换] 播放武器测试音效: {weaponData.weaponName}");
        }
        else
        {
            // 如果武器没有配置音效，播放通用切换音效
            PlayRandomUIClickSound();
            Debug.Log($"[武器切换] 武器 {weaponData?.weaponName} 没有音效，播放通用切换音效");
        }
    }

    #region 游戏状态音效管理
    public void OnGameStateChanged(GameManager.GameState newState)
    {
        switch (newState)
        {
            case GameManager.GameState.MainMenu:
                PlayMainMenuMusic();
                break;
            case GameManager.GameState.Playing:
                PlayGameplayMusic();
                break;
            case GameManager.GameState.Upgrading:
                PlayUpgradeMusic();
                break;
            case GameManager.GameState.GameOver:
            case GameManager.GameState.Victory:
                StopMusic();
                break;
        }
    }
    #endregion

    #region 调试功能
    [ContextMenu("播放射击音效")]
    public void TestShootSound()
    {
        PlayRandomShootSound();
    }

    [ContextMenu("播放击中音效")]
    public void TestHitSound()
    {
        PlayRandomHitSound();
    }

    [ContextMenu("播放升级音效")]
    public void TestUpgradeSound()
    {
        PlayRandomUpgradeSound();
    }

    [ContextMenu("播放游戏音乐")]
    public void TestGameplayMusic()
    {
        PlayGameplayMusic();
    }
    #endregion
} 