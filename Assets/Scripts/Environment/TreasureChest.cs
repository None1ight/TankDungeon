using UnityEngine;
using System.Collections;
using DG.Tweening;

/// <summary>
/// 宝箱
/// 可破坏箱子的高级版本，掉落更好的物品（设置不破坏）
/// 需要射击5次才能打开
/// </summary>
public class TreasureChest : DestructibleCrate
{
    [Header("宝箱特殊配置")]
    public bool canDropWeapons = true;
    public float weaponDropChance = 0.3f; // 30%概率掉落武器
    public string[] possibleWeaponIDs; // 可能掉落的武器ID
    public int minSpecialCoinDrop = 15;
    public int maxSpecialCoinDrop = 30;
    
    [Header("宝箱动画和特效")]
    public Animator chestAnimator;
    public string openBool = "isOpened";
    public AudioClip openSound;
    public Color treasureGlow = Color.yellow;
    
    [Header("击打设置")]
    public int requiredHits = 5; // 需要击打的次数
    
    // 私有变量
    private int currentHits = 0;
    private bool isOpened = false;
    private Vector3 originalPosition;
    
    protected override void Start()
    {
        // 调用父类Start但不设置为可破坏
        base.Start();
        
        // 保存原始位置用于震动效果
        originalPosition = transform.position;
        
        // 覆盖金币掉落范围
        minCoinDrop = minSpecialCoinDrop;
        maxCoinDrop = maxSpecialCoinDrop;
        
        // 获取Animator组件
        if (chestAnimator == null)
        {
            chestAnimator = GetComponent<Animator>();
        }
        
        // 添加宝箱发光效果
        if (spriteRenderer != null)
        {
            StartCoroutine(TreasureGlow());
        }
        
        Debug.Log($"[宝箱初始化] {gameObject.name} 需要 {requiredHits} 次击打才能打开");
    }
    
    /// <summary>
    /// 重写子弹碰撞检测方法
    /// </summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        // 如果已经打开，不再响应碰撞
        if (isOpened || !canBeHitByBullets) 
            return;
        
        // 检查是否是玩家的子弹
        Bullet bullet = other.GetComponent<Bullet>();
        if (bullet != null && IsPlayerBullet(bullet))
        {
            Debug.Log($"[宝箱碰撞] 玩家子弹击中宝箱: {gameObject.name}");
            HandleBulletHit();
        }
    }
    
    /// <summary>
    /// 判断是否是玩家子弹
    /// </summary>
    private bool IsPlayerBullet(Bullet bullet)
    {
        // 检查子弹来源是否是玩家
        return bullet.bulletSource == Bullet.BulletSource.Player;
    }
    
    /// <summary>
    /// 处理子弹击中宝箱
    /// </summary>
    private void HandleBulletHit()
    {
        // 如果已经打开，不再响应击打
        if (isOpened)
            return;
            
        // 增加击打次数
        currentHits++;
        
        Debug.Log($"[宝箱击打] {gameObject.name} 被击打 {currentHits}/{requiredHits} 次");
        
        // 播放击打音效
        if (hitSound != null)
        {
            AudioSource.PlayClipAtPoint(hitSound, transform.position);
        }
        
        // 震动效果
        ShakeChest();
        
        // 检查是否达到开启条件
        if (currentHits >= requiredHits)
        {
            OpenChest();
        }
    }
    
    /// <summary>
    /// 宝箱震动效果
    /// </summary>
    private void ShakeChest()
    {
        // 停止之前的震动
        transform.DOKill();
        
        // 重置位置到原始位置
        transform.position = originalPosition;
        
        // 执行震动动画
        transform.DOShakePosition(0.3f, 0.1f, 10, 90, false, true)
            .SetEase(Ease.OutQuad)
            .OnComplete(() => {
                // 确保震动结束后回到原始位置
                transform.position = originalPosition;
            });
    }
    
    /// <summary>
    /// 打开宝箱
    /// </summary>
    private void OpenChest()
    {
        if (isOpened)
            return;
            
        isOpened = true;
        Debug.Log($"[宝箱开启] {gameObject.name} 达到开启条件，播放开箱动画");
        
        // 停止发光效果
        StopCoroutine(TreasureGlow());
        
        // 恢复原始颜色
        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.white;
        }
        
        // 触发开箱动画
        if (chestAnimator != null)
        {
            chestAnimator.SetBool(openBool, true);
        }
        else
        {
            Debug.LogWarning($"[宝箱警告] {gameObject.name} 缺少Animator组件或openTrigger参数！");
        }
        
        // 播放开箱音效
        if (openSound != null)
        {
            AudioSource.PlayClipAtPoint(openSound, transform.position);
        }
        
        // 延迟生成掉落物
        StartCoroutine(DelayedGenerateDrops());
    }
    
    /// <summary>
    /// 宝箱发光效果
    /// </summary>
    private IEnumerator TreasureGlow()
    {
        Color originalColor = spriteRenderer.color;
        
        while (!isOpened)
        {
            // 渐变到发光颜色
            float duration = 1f;
            float elapsed = 0f;
            
            while (elapsed < duration && !isOpened)
            {
                float t = elapsed / duration;
                Color currentColor = Color.Lerp(originalColor, treasureGlow, Mathf.Sin(t * Mathf.PI) * 0.3f);
                if (spriteRenderer != null)
                {
                    spriteRenderer.color = currentColor;
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
            
            yield return new WaitForSeconds(0.5f);
        }
    }
    
    /// <summary>
    /// 延迟生成掉落物协程
    /// </summary>
    private IEnumerator DelayedGenerateDrops()
    {
        Debug.Log($"[宝箱掉落] {gameObject.name} 开始延迟生成掉落物，等待0.5秒...");
        yield return new WaitForSeconds(0.5f);
        
        GenerateDrops();
    }
    
    /// <summary>
    /// 重写掉落生成逻辑 - 使用抛物线动画
    /// </summary>
    protected override void GenerateDrops()
    {
        Vector3 chestPosition = transform.position;
        Debug.Log($"[宝箱掉落] {gameObject.name} 开始生成掉落物在位置: {chestPosition}");
        
        // 金币掉落（宝箱必定掉落金币）
        int coinAmount = Random.Range(minCoinDrop, maxCoinDrop + 1);
        GenerateCoinDropWithAnimation(chestPosition, coinAmount);
        
        // 武器掉落
        if (canDropWeapons && Random.value <= weaponDropChance)
        {
            string weaponID = null;
            if (possibleWeaponIDs != null && possibleWeaponIDs.Length > 0)
            {
                weaponID = possibleWeaponIDs[Random.Range(0, possibleWeaponIDs.Length)];
            }
            GenerateWeaponDropWithAnimation(chestPosition, weaponID);
        }
        
        // 生命掉落（更高概率）
        if (Random.value <= healthDropChance * 2f)
        {
            GenerateHealthDropWithAnimation(chestPosition);
        }
        
        Debug.Log($"[宝箱掉落] {gameObject.name} 特殊掉落物生成完成");
    }
    
    /// <summary>
    /// 计算随机掉落目标位置
    /// </summary>
    private Vector3 GetRandomDropPosition(Vector3 sourcePosition)
    {
        // 在宝箱周围1.5单位半径内随机生成位置
        float dropRadius = 1.5f;
        Vector2 randomDirection = Random.insideUnitCircle * dropRadius;
        Vector3 targetPosition = sourcePosition + new Vector3(randomDirection.x, randomDirection.y, 0);
        return targetPosition;
    }
    
    /// <summary>
    /// 为掉落物添加抛物线动画
    /// </summary>
    private void AnimateDropItem(GameObject dropItem, Vector3 startPosition, Vector3 endPosition)
    {
        if (dropItem == null)
        {
            Debug.LogError("[宝箱动画] 掉落物对象为空，无法应用动画");
            return;
        }
        
        Debug.Log($"[宝箱动画] 开始为 {dropItem.name} 应用抛物线动画");
        Debug.Log($"[宝箱动画] 起点: {startPosition}, 终点: {endPosition}");
        
        // 设置初始位置
        dropItem.transform.position = startPosition;
        
        // 计算抛物线的最高点
        Vector3 midPoint = (startPosition + endPosition) * 0.5f;
        midPoint.y += Random.Range(0.5f, 1.2f); // 随机高度，创建不同的弧线
        
        Debug.Log($"[宝箱动画] 中间点: {midPoint}");
        
        // 创建抛物线路径
        Vector3[] path = new Vector3[] { startPosition, midPoint, endPosition };
        
        // 执行抛物线动画
        float animationDuration = Random.Range(0.6f, 1.0f); // 随机动画时长
        Debug.Log($"[宝箱动画] 动画时长: {animationDuration}秒");
        
        try
        {
            dropItem.transform.DOPath(path, animationDuration, PathType.CatmullRom)
                .SetEase(Ease.OutQuad)
                .OnStart(() => {
                    Debug.Log($"[宝箱动画] {dropItem.name} 抛物线动画开始");
                })
                .OnComplete(() => {
                    Debug.Log($"[宝箱动画] {dropItem.name} 抛物线动画完成，添加落地弹跳");
                    // 添加轻微的落地弹跳效果
                    dropItem.transform.DOPunchScale(Vector3.one * 0.1f, 0.2f, 2, 0.5f);
                });
                
            // 添加随机旋转动画
            float rotationAmount = Random.Range(-360f, 360f);
            Debug.Log($"[宝箱动画] {dropItem.name} 旋转角度: {rotationAmount}");
            dropItem.transform.DORotate(new Vector3(0, 0, rotationAmount), animationDuration, RotateMode.FastBeyond360)
                .SetEase(Ease.OutQuad);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[宝箱动画] DOTween动画应用失败: {e.Message}");
        }
    }
    
    /// <summary>
    /// 生成带动画的金币掉落
    /// </summary>
    private void GenerateCoinDropWithAnimation(Vector3 sourcePosition, int amount)
    {
        Debug.Log($"[宝箱掉落] 开始生成金币动画，数量: {amount}");
        
        // 计算最终掉落位置
        Vector3 finalPosition = GetRandomDropPosition(sourcePosition);
        
        // 直接创建金币掉落物
        GameObject coinDropPrefab = Resources.Load<GameObject>("Prefabs/DropItem/CoinDrop");
        if (coinDropPrefab == null)
        {
            Debug.LogError("[宝箱掉落] 无法加载金币掉落预制体: Prefabs/DropItem/CoinDrop");
            return;
        }
        
        // 在源位置实例化金币掉落物
        GameObject coinObj = Instantiate(coinDropPrefab, sourcePosition, Quaternion.identity);
        Debug.Log($"[宝箱掉落] 金币掉落物实例化完成: {coinObj.name} 起始位置: {sourcePosition}");
        
        // 设置金币数量
        CoinDropItem coinItem = coinObj.GetComponent<CoinDropItem>();
        if (coinItem != null)
        {
            coinItem.SetCoinAmount(amount);
            Debug.Log($"[宝箱掉落] 设置金币数量: {amount}");
        }
        else
        {
            Debug.LogError("[宝箱掉落] 金币掉落物缺少CoinDropItem组件！");
        }
        
        // 立即添加抛物线动画
        AnimateDropItem(coinObj, sourcePosition, finalPosition);
    }
    
    /// <summary>
    /// 生成带动画的武器掉落
    /// </summary>
    private void GenerateWeaponDropWithAnimation(Vector3 sourcePosition, string weaponID = null)
    {
        if (WeaponUpgradeSystem.Instance == null)
        {
            Debug.LogWarning("WeaponUpgradeSystem.Instance 为空，无法生成武器掉落");
            return;
        }
        
        // 使用Resources加载武器掉落预制体
        GameObject weaponDropPrefab = Resources.Load<GameObject>("Prefabs/DropItem/WeaponDropItem");
        if (weaponDropPrefab == null)
        {
            Debug.LogError("无法加载武器掉落预制体: Prefabs/DropItem/WeaponDropItem");
            return;
        }
        
        // 如果没有指定武器ID，随机选择一个
        if (string.IsNullOrEmpty(weaponID))
        {
            var availableWeapons = WeaponUpgradeSystem.Instance.allWeapons;
            if (availableWeapons != null && availableWeapons.Count > 0)
            {
                var randomWeapon = availableWeapons[Random.Range(0, availableWeapons.Count)];
                weaponID = randomWeapon.weaponID;
            }
            else
            {
                Debug.LogWarning("没有可用的武器进行掉落");
                return;
            }
        }
        
        // 计算最终掉落位置
        Vector3 finalPosition = GetRandomDropPosition(sourcePosition);
        
        // 在源位置实例化武器掉落物
        GameObject weaponObj = Instantiate(weaponDropPrefab, sourcePosition, Quaternion.identity);
        Debug.Log($"[宝箱掉落] 武器掉落物实例化完成: {weaponObj.name} 起始位置: {sourcePosition}");
        
        // 设置武器ID
        WeaponDropItem weaponItem = weaponObj.GetComponent<WeaponDropItem>();
        if (weaponItem != null)
        {
            Debug.Log($"[宝箱掉落] 设置武器ID: {weaponID}");
            weaponItem.SetWeaponID(weaponID);
        }
        else
        {
            Debug.LogError("[宝箱掉落] 武器掉落物缺少WeaponDropItem组件！");
        }
        
        // 添加抛物线动画
        AnimateDropItem(weaponObj, sourcePosition, finalPosition);
    }
    
    /// <summary>
    /// 生成带动画的生命掉落
    /// </summary>
    private void GenerateHealthDropWithAnimation(Vector3 sourcePosition)
    {
        Debug.Log($"[宝箱掉落] 开始生成生命掉落动画");
        
        // 计算最终掉落位置
        Vector3 finalPosition = GetRandomDropPosition(sourcePosition);
        
        // 直接创建生命掉落物
        GameObject healthDropPrefab = Resources.Load<GameObject>("Prefabs/DropItem/HealthDropItem");
        if (healthDropPrefab == null)
        {
            Debug.LogError("[宝箱掉落] 无法加载生命掉落预制体: Prefabs/DropItem/HealthDropItem");
            return;
        }
        
        // 在源位置实例化生命掉落物
        GameObject healthObj = Instantiate(healthDropPrefab, sourcePosition, Quaternion.identity);
        Debug.Log($"[宝箱掉落] 生命掉落物实例化完成: {healthObj.name} 起始位置: {sourcePosition}");
        
        // 立即添加抛物线动画
        AnimateDropItem(healthObj, sourcePosition, finalPosition);
    }
    
} 