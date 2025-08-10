using UnityEngine;
using Cinemachine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// 简单的打击感效果 - 自动适配动态生成的player摄像机
/// </summary>
public class HitFeedback : MonoBehaviour
{
    public static HitFeedback Instance { get; private set; }
    
    [Header("效果设置")]
    [SerializeField] private float shakeIntensity = 1.5f;
    [SerializeField] private float shakeDuration = 0.2f;
    [SerializeField] private float flashIntensity = 0.4f;
    [SerializeField] private float flashDuration = 0.15f;
    
    [Header("调试")]
    [SerializeField] private bool enableDebug = true;
    
    // 内部组件 - 支持动态查找
    private Camera playerCamera;
    private CinemachineVirtualCamera vcam;
    private CinemachineBasicMultiChannelPerlin noise;
    private GameObject flashUI;
    private Image flashImage;
    
    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            CreateFlashUI();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    private void Start()
    {
        // 延迟查找摄像机，等待player生成
        StartCoroutine(FindPlayerCameraDelayed());
    }
    
    /// <summary>
    /// 延迟查找player摄像机，支持动态生成的player
    /// </summary>
    private IEnumerator FindPlayerCameraDelayed()
    {
        int maxAttempts = 50; // 最多尝试5秒
        int attempts = 0;
        
        while (vcam == null && attempts < maxAttempts)
        {
            FindPlayerCamera();
            
            if (vcam == null)
            {
                yield return new WaitForSeconds(0.1f);
                attempts++;
            }
        }
        
        if (vcam != null && enableDebug)
        {
            Debug.Log($"[HitFeedback] 成功找到player摄像机: {vcam.name}");
        }
        else if (enableDebug)
        {
            Debug.LogWarning("[HitFeedback] 未找到player摄像机，将尝试使用主摄像机");
            SetupMainCamera();
        }
    }
    
    /// <summary>
    /// 查找player身上的摄像机
    /// </summary>
    private void FindPlayerCamera()
    {
        // 方法1: 查找带有Player标签的GameObject下的摄像机
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (GameObject player in players)
        {
            // 检查是否是本地玩家
            PlayerController playerController = player.GetComponent<PlayerController>();
            if (playerController != null && playerController.CanPlayerControl())
            {
                // 查找player下的Cinemachine摄像机
                vcam = player.GetComponentInChildren<CinemachineVirtualCamera>();
                if (vcam != null)
                {
                    SetupCameraShake(vcam);
                    return;
                }
                
                // 查找player下的普通摄像机
                playerCamera = player.GetComponentInChildren<Camera>();
                if (playerCamera != null && enableDebug)
                {
                    Debug.Log("[HitFeedback] 找到player普通摄像机，但建议使用Cinemachine");
                }
            }
        }
        
        // 方法2: 查找所有Cinemachine摄像机，找到跟随player的
        CinemachineVirtualCamera[] allVcams = FindObjectsOfType<CinemachineVirtualCamera>();
        foreach (var cam in allVcams)
        {
            if (cam.Follow != null)
            {
                // 检查Follow目标是否是player
                if (cam.Follow.CompareTag("Player"))
                {
                    PlayerController playerController = cam.Follow.GetComponent<PlayerController>();
                    if (playerController != null && playerController.CanPlayerControl())
                    {
                        vcam = cam;
                        SetupCameraShake(vcam);
                        return;
                    }
                }
            }
        }
        
        // 方法3: 查找激活的Cinemachine摄像机
        if (vcam == null)
        {
            foreach (var cam in allVcams)
            {
                if (cam.Priority > 0 && cam.gameObject.activeInHierarchy)
                {
                    vcam = cam;
                    SetupCameraShake(vcam);
                    return;
                }
            }
        }
    }
    
    /// <summary>
    /// 设置主摄像机震动（备用方案）
    /// </summary>
    private void SetupMainCamera()
    {
        playerCamera = Camera.main;
        if (playerCamera == null)
            playerCamera = FindObjectOfType<Camera>();
            
        if (enableDebug && playerCamera != null)
        {
            Debug.Log("[HitFeedback] 使用主摄像机作为备用方案");
        }
    }
    
    /// <summary>
    /// 设置Cinemachine摄像机震动
    /// </summary>
    private void SetupCameraShake(CinemachineVirtualCamera camera)
    {
        if (camera == null) return;
        
        noise = camera.GetCinemachineComponent<CinemachineBasicMultiChannelPerlin>();
        if (noise == null)
        {
            noise = camera.AddCinemachineComponent<CinemachineBasicMultiChannelPerlin>();
            if (enableDebug)
            {
                Debug.Log("[HitFeedback] 已自动添加震动组件到摄像机");
            }
        }
    }
    
    /// <summary>
    /// 创建屏幕闪红UI
    /// </summary>
    private void CreateFlashUI()
    {
        // 创建简单的全屏闪红UI
        flashUI = new GameObject("HitFeedback_FlashUI");
        flashUI.transform.SetParent(transform);
        
        Canvas canvas = flashUI.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;
        
        // 添加CanvasScaler支持不同分辨率
        CanvasScaler scaler = flashUI.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        
        GameObject imageObj = new GameObject("FlashImage");
        imageObj.transform.SetParent(flashUI.transform);
        
        flashImage = imageObj.AddComponent<Image>();
        flashImage.color = Color.clear;
        flashImage.raycastTarget = false;
        
        // 设置全屏
        RectTransform rect = flashImage.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        
        flashUI.SetActive(false);
        
        if (enableDebug)
        {
            Debug.Log("[HitFeedback] 屏幕闪红UI创建完成");
        }
    }
    
    /// <summary>
    /// 触发受伤效果 - 一行代码搞定！
    /// </summary>
    /// <param name="damage">伤害值，用于调整效果强度</param>
    public void Hit(float damage = 50f)
    {
        // 动态查找摄像机（如果还没找到）
        if (vcam == null && playerCamera == null)
        {
            FindPlayerCamera();
        }
        
        // 根据伤害调整强度
        float intensity = Mathf.Clamp(damage / 50f, 0.5f, 2f);
        
        // 同时触发震动和闪红
        StartCoroutine(DoShake(intensity));
        StartCoroutine(DoFlash(intensity));
        
        if (enableDebug)
        {
            Debug.Log($"[HitFeedback] 触发打击感效果 - 伤害: {damage}, 强度: {intensity:F2}");
        }
    }
    
    /// <summary>
    /// 摄像机震动效果
    /// </summary>
    private IEnumerator DoShake(float intensityMultiplier = 1f)
    {
        float actualIntensity = shakeIntensity * intensityMultiplier;
        
        if (noise != null)
        {
            // Cinemachine震动
            float originalAmp = noise.m_AmplitudeGain;
            noise.m_AmplitudeGain = actualIntensity;
            
            yield return new WaitForSeconds(shakeDuration);
            
            noise.m_AmplitudeGain = originalAmp;
        }
        else if (playerCamera != null)
        {
            // 普通摄像机震动（备用方案）
            Vector3 originalPos = playerCamera.transform.localPosition;
            
            float elapsed = 0f;
            while (elapsed < shakeDuration)
            {
                float x = Random.Range(-1f, 1f) * actualIntensity * 0.1f;
                float y = Random.Range(-1f, 1f) * actualIntensity * 0.1f;
                
                playerCamera.transform.localPosition = originalPos + new Vector3(x, y, 0);
                
                elapsed += Time.deltaTime;
                yield return null;
            }
            
            playerCamera.transform.localPosition = originalPos;
        }
    }
    
    /// <summary>
    /// 屏幕闪红效果
    /// </summary>
    private IEnumerator DoFlash(float intensityMultiplier = 1f)
    {
        if (flashImage == null) yield break;
        
        float actualIntensity = flashIntensity * intensityMultiplier;
        actualIntensity = Mathf.Clamp01(actualIntensity);
        
        flashUI.SetActive(true);
        
        // 快速闪红效果
        float elapsed = 0f;
        while (elapsed < flashDuration)
        {
            float alpha = Mathf.Lerp(actualIntensity, 0, elapsed / flashDuration);
            flashImage.color = new Color(1, 0, 0, alpha);
            
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        flashImage.color = Color.clear;
        flashUI.SetActive(false);
    }
    
    /// <summary>
    /// 手动刷新摄像机查找（用于player重新生成后）
    /// </summary>
    public void RefreshCamera()
    {
        vcam = null;
        playerCamera = null;
        FindPlayerCamera();
        
        if (enableDebug)
        {
            Debug.Log("[HitFeedback] 手动刷新摄像机查找");
        }
    }
    
    /// <summary>
    /// 快速测试效果
    /// </summary>
    [ContextMenu("测试打击感效果")]
    public void TestEffect()
    {
        Hit(50f);
    }
} 