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
    public AudioClip[] takeDamageSounds;
    public AudioClip[] playerDieSounds;
    public AudioClip[] enemyHitSounds;
    public AudioClip[] enemyDeathSounds;
    public AudioClip[] powerUpSounds;
    public AudioClip[] explosionSounds;
    public AudioClip[] upgradeSounds;
    public AudioClip[] uiClickSounds;
    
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
            { "Shoot", shootSounds },
            { "Hit", hitSounds },
            { "BulletHit", bulletHitSounds },
            { "BulletHitWall", bulletHitWallSounds },
            { "TakeDamage", takeDamageSounds },
            { "PlayerDie", playerDieSounds },
            { "EnemyHit", enemyHitSounds },
            { "EnemyDeath", enemyDeathSounds },
            { "PowerUp", powerUpSounds },
            { "Explosion", explosionSounds },
            { "Upgrade", upgradeSounds },
            { "UIClick", uiClickSounds }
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