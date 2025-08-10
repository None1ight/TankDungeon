using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

public class WeaponSystem : MonoBehaviourPun, IPunObservable
{
    [Header("武器配置")]
    public List<string> equippedWeaponIDs = new List<string>(); // 装备的武器ID列表
    public int currentWeaponIndex = 0;
    
    [Header("弹药状态")]
    public Dictionary<string, int> weaponAmmoCount = new Dictionary<string, int>(); // 每把武器的当前弹药
    public Dictionary<string, bool> weaponReloadStatus = new Dictionary<string, bool>(); // 每把武器的装弹状态
    public Dictionary<string, float> weaponReloadTimer = new Dictionary<string, float>(); // 每把武器的装弹计时器
    
    [Header("状态")]
    public bool isAiming = false; // 是否正在瞄准
    
    private PlayerController playerController;
    private PlayerStats playerStats;
    private float nextFireTime = 0f;
    
    // 获取当前武器数据
    public WeaponData CurrentWeapon 
    { 
        get 
        {
            if (equippedWeaponIDs.Count == 0 || currentWeaponIndex >= equippedWeaponIDs.Count)
                return null;
                
            string weaponID = equippedWeaponIDs[currentWeaponIndex];
            return WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
        }
    }
    
    // 获取当前武器ID
    public string CurrentWeaponID
    {
        get
        {
            if (equippedWeaponIDs.Count == 0 || currentWeaponIndex >= equippedWeaponIDs.Count)
                return "";
            return equippedWeaponIDs[currentWeaponIndex];
        }
    }
    
    // 获取当前弹药数量
    public int CurrentAmmo
    {
        get
        {
            string weaponID = CurrentWeaponID;
            if (string.IsNullOrEmpty(weaponID)) return 0;
            
            weaponAmmoCount.TryGetValue(weaponID, out int ammo);
            return ammo;
        }
    }
    
    // 检查是否正在装弹
    public bool IsReloading
    {
        get
        {
            string weaponID = CurrentWeaponID;
            if (string.IsNullOrEmpty(weaponID)) return false;
            
            weaponReloadStatus.TryGetValue(weaponID, out bool reloading);
            return reloading;
        }
    }
    
    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        playerStats = GetComponent<PlayerStats>();
        
        // 等待WeaponUpgradeSystem初始化
        if (WeaponUpgradeSystem.Instance == null)
        {
            StartCoroutine(WaitForUpgradeSystem());
        }
        else
        {
            InitializeWeaponSystem();
        }
    }
    
    private System.Collections.IEnumerator WaitForUpgradeSystem()
    {
        while (WeaponUpgradeSystem.Instance == null)
        {
            yield return null;
        }
        InitializeWeaponSystem();
    }
    
    private void InitializeWeaponSystem()
    {
        if (WeaponUpgradeSystem.Instance == null) 
        {
            Debug.LogWarning("WeaponUpgradeSystem.Instance 为空，无法初始化武器系统");
            return;
        }
        
        // 装备所有已拥有的武器
        equippedWeaponIDs.Clear();
        foreach (var weapon in WeaponUpgradeSystem.Instance.GetOwnedWeapons())
        {
            EquipWeapon(weapon.weaponID);
        }
        
        // 如果没有武器，给予起始武器
        if (equippedWeaponIDs.Count == 0)
        {
            var startingWeapons = WeaponUpgradeSystem.Instance.allWeapons.FindAll(w => w.source == WeaponSource.StartingWeapon);
            if (startingWeapons.Count == 0)
            {
                Debug.LogWarning("没有找到起始武器，尝试装备第一把可用武器");
                // 如果没有起始武器，装备第一把可用武器
                if (WeaponUpgradeSystem.Instance.allWeapons.Count > 0)
                {
                    var firstWeapon = WeaponUpgradeSystem.Instance.allWeapons[0];
                    WeaponUpgradeSystem.Instance.UnlockWeapon(firstWeapon.weaponID);
                    EquipWeapon(firstWeapon.weaponID);
                }
            }
            else
            {
                foreach (var weapon in startingWeapons)
                {
                    WeaponUpgradeSystem.Instance.UnlockWeapon(weapon.weaponID);
                    EquipWeapon(weapon.weaponID);
                }
            }
        }
        
        Debug.Log($"武器系统初始化完成，装备武器数量: {equippedWeaponIDs.Count}");
        
        // 如果仍然没有武器，输出详细信息
        if (equippedWeaponIDs.Count == 0)
        {
            Debug.LogError($"武器系统初始化失败！WeaponUpgradeSystem可用武器数量: {WeaponUpgradeSystem.Instance.allWeapons.Count}");
        }
        else
        {
            // 初始化后应用当前武器的炮台
            var weapon = CurrentWeapon;
            if (weapon != null && playerController != null)
            {
                // 如果有炮台预制体，更新炮台预制体
                if (weapon.turretPrefab != null)
                {
                    playerController.UpdateTurret(weapon.turretPrefab, weapon.weaponID);
                }
                
                // 更新炮台Sprite为当前武器图标
                playerController.UpdateTurretSprite(weapon.weaponID);
            }
        }
    }
    
    /// <summary>
    /// 装备武器
    /// </summary>
    public void EquipWeapon(string weaponID)
    {
        if (string.IsNullOrEmpty(weaponID)) return;
        
        if (!equippedWeaponIDs.Contains(weaponID))
        {
            equippedWeaponIDs.Add(weaponID);
        }
        
        // 初始化弹药
        if (!weaponAmmoCount.ContainsKey(weaponID))
        {
            var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
            if (weaponData != null)
            {
                int maxAmmo = GetFinalMaxAmmo(weaponData);
                weaponAmmoCount[weaponID] = maxAmmo;
                weaponReloadStatus[weaponID] = false;
                weaponReloadTimer[weaponID] = 0f;
            }
        }
    }
    
    /// <summary>
    /// 卸下武器
    /// </summary>
    public void UnequipWeapon(string weaponID)
    {
        if (equippedWeaponIDs.Contains(weaponID))
        {
            int index = equippedWeaponIDs.IndexOf(weaponID);
            equippedWeaponIDs.RemoveAt(index);
            
            // 调整当前武器索引
            if (currentWeaponIndex >= index && currentWeaponIndex > 0)
            {
                currentWeaponIndex--;
            }
            else if (equippedWeaponIDs.Count == 0)
            {
                currentWeaponIndex = 0;
            }
            else if (currentWeaponIndex >= equippedWeaponIDs.Count)
            {
                currentWeaponIndex = equippedWeaponIDs.Count - 1;
            }
        }
    }
    
    /// <summary>
    /// 切换武器
    /// </summary>
    public void SwitchWeapon(int weaponIndex)
    {
        Debug.Log($"[WeaponSystem] 尝试切换到武器索引: {weaponIndex}, 总装备武器数: {equippedWeaponIDs.Count}");
        
        if (weaponIndex >= 0 && weaponIndex < equippedWeaponIDs.Count)
        {
            int previousIndex = currentWeaponIndex;
            currentWeaponIndex = weaponIndex;
            
            Debug.Log($"[WeaponSystem] 武器索引从 {previousIndex} 切换到 {currentWeaponIndex}");
            
            // 网络同步武器切换
            if (photonView != null && photonView.IsMine)
            {
                photonView.RPC("SyncWeaponSwitch", RpcTarget.Others, weaponIndex, CurrentWeaponID);
            }
            
            var weapon = CurrentWeapon;
            if (weapon != null)
            {
                Debug.Log($"[WeaponSystem] 成功切换到武器: {weapon.weaponName} (ID: {weapon.weaponID})");
                
                // 通知玩家控制器更新移动速度
                UpdatePlayerMoveSpeed();
                
                // 通知玩家控制器更新炮台外观
                if (playerController != null)
                {
                    // 如果有炮台预制体，使用预制体更新
                    if (weapon.turretPrefab != null)
                    {
                        playerController.UpdateTurret(weapon.turretPrefab, weapon.weaponID);
                        Debug.Log($"[WeaponSystem] 更新炮台预制体: {weapon.weaponName}");
                    }
                    
                    // 更新炮台Sprite为当前武器图标
                    playerController.UpdateTurretSprite(weapon.weaponID);
                    Debug.Log($"[WeaponSystem] 更新炮台Sprite: {weapon.weaponName}");
                }
                else
                {
                    Debug.LogWarning("[WeaponSystem] playerController为空，无法更新炮台外观");
                }
            }
            else
            {
                Debug.LogError($"[WeaponSystem] 切换后CurrentWeapon为空，索引: {weaponIndex}");
            }
        }
        else
        {
            Debug.LogWarning($"[WeaponSystem] 无效的武器索引: {weaponIndex}, 有效范围: 0-{equippedWeaponIDs.Count - 1}");
        }
    }
    
    /// <summary>
    /// 下一把武器
    /// </summary>
    public void NextWeapon()
    {
        if (equippedWeaponIDs.Count > 1)
        {
            int nextIndex = (currentWeaponIndex + 1) % equippedWeaponIDs.Count;
            SwitchWeapon(nextIndex);
        }
    }
    
    /// <summary>
    /// 上一把武器
    /// </summary>
    public void PreviousWeapon()
    {
        if (equippedWeaponIDs.Count > 1)
        {
            int prevIndex = currentWeaponIndex - 1;
            if (prevIndex < 0) prevIndex = equippedWeaponIDs.Count - 1;
            SwitchWeapon(prevIndex);
        }
    }
    
    /// <summary>
    /// 检查是否可以开火
    /// </summary>
    public bool CanFire()
    {
        // 检查武器升级系统是否可用
        if (WeaponUpgradeSystem.Instance == null)
        {
            return false;
        }
        
        // 检查是否有装备的武器
        if (equippedWeaponIDs.Count == 0)
        {
            return false;
        }
        
        // 检查当前武器
        var currentWeapon = CurrentWeapon;
        if (currentWeapon == null) 
        {
            return false;
        }
        
        // 检查装弹状态
        if (IsReloading) 
        {
            return false;
        }
        
        // 检查弹药
        if (CurrentAmmo <= 0) 
        {
            return false;
        }
        
        // 检查射击冷却
        if (Time.time < nextFireTime) 
        {
            return false;
        }
        
        return true;
    }
    
    /// <summary>
    /// 开火 - 简化版本
    /// </summary>
    public void Fire(Vector3 firePosition, Vector2 direction, int shooterID)
    {
        try
        {
            if (!CanFire()) return;
            
            var weapon = CurrentWeapon;
            string weaponID = CurrentWeaponID;
                
            if (weapon == null)
            {
                Debug.LogError("当前武器为空，无法开火");
                return;
            }
            
            if (weapon.bulletPrefab == null)
            {
                Debug.LogError($"武器 {weapon.weaponName} 的子弹预制体为空");
                return;
            }
            
            if (string.IsNullOrEmpty(weaponID))
            {
                Debug.LogError("武器ID为空，无法开火");
                return;
            }
        
            // 🔥 简化：统一的子弹创建方法
            GameObject bullet = CreateBullet(firePosition, direction, weapon, shooterID);
            
            if (bullet == null)
            {
                Debug.LogError($"武器 {weapon.weaponName} 创建子弹失败");
                return;
            }
            
            // 安全地消耗弹药
            if (weaponAmmoCount.ContainsKey(weaponID))
            {
                weaponAmmoCount[weaponID]--;
            }
            else
            {
                Debug.LogError($"武器 {weaponID} 的弹药数据不存在");
                return;
            }
                
            // 计算最终射速（包含道具加成）
            float baseFireRate = weapon.GetCurrentFireRate();
            if (playerStats != null)
            {
                baseFireRate = playerStats.GetFinalFireRate(baseFireRate);
            }
            nextFireTime = Time.time + baseFireRate;
        
            // 播放效果
            PlayWeaponEffects(weapon, firePosition);

            // 检查是否需要自动装弹
            if (weaponAmmoCount.ContainsKey(weaponID) && weaponAmmoCount[weaponID] <= 0)
            {
                StartReload();
            }
            
            Debug.Log($"发射: {weapon.weaponName}, 剩余弹药: {(weaponAmmoCount.ContainsKey(weaponID) ? weaponAmmoCount[weaponID] : 0)}");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"武器开火时发生错误: {e.Message}\n堆栈跟踪: {e.StackTrace}");
        }
    }
    
    /// <summary>
    /// 🔥 统一的子弹创建方法 - 简化版本
    /// </summary>
    private GameObject CreateBullet(Vector3 firePosition, Vector2 direction, WeaponData weapon, int shooterID)
    {
        // 计算子弹属性（包含道具加成）
        float baseBulletSpeed = weapon.GetCurrentSpeed();
        float baseDamage = weapon.GetCurrentDamage();
        
        // 应用PlayerStats道具加成
        if (playerStats != null)
        {
            baseBulletSpeed = playerStats.GetFinalBulletSpeed(baseBulletSpeed);
            baseDamage = playerStats.GetFinalDamage(baseDamage);
        }
        
        // 🔥 简化决策：只检查是否有增强系统
        var enhancements = GetComponent<WeaponSystemEnhancements>();
        bool useEnhancedSystem = (enhancements != null && enhancements.IsAmmoModificationEnabled());
        
        GameObject bullet = null;
        
        if (useEnhancedSystem)
        {
            // 使用增强系统创建子弹
            bullet = enhancements.CreateEnhancedBullet(firePosition, Quaternion.identity, baseDamage, shooterID, weapon.weaponID, baseBulletSpeed);
            if (bullet != null)
            {
                SetBulletDirection(bullet, direction);
                Debug.Log($"[增强子弹] 创建成功: {weapon.weaponName}");
                return bullet;
            }
        }
        
        // 降级到普通子弹创建
        bullet = Instantiate(weapon.bulletPrefab, firePosition, Quaternion.identity);
        InitializeNormalBullet(bullet, weapon, baseBulletSpeed, baseDamage, shooterID, direction);
        Debug.Log($"[普通子弹] 创建成功: {weapon.weaponName}");
        
        return bullet;
    }
    
    /// <summary>
    /// 初始化普通子弹
    /// </summary>
    private void InitializeNormalBullet(GameObject bullet, WeaponData weapon, float speed, float damage, int shooterID, Vector2 direction)
    {
        Bullet bulletScript = bullet.GetComponent<Bullet>();
        if (bulletScript != null)
        {
            bulletScript.Initialize(speed, damage, shooterID);
            bulletScript.SetBulletProperties(
                weapon.GetCurrentCanBounce(),
                weapon.GetCurrentMaxBounces(),
                weapon.GetCurrentCanPenetrate(),
                weapon.GetCurrentMaxPenetrations(),
                weapon.GetCurrentBulletLifetime(),
                weapon.destroyOnWallHit
            );
            bulletScript.SetDirection(direction);
        }
    }
    
    /// <summary>
    /// 设置子弹方向（统一方法）
    /// </summary>
    private void SetBulletDirection(GameObject bullet, Vector2 direction)
    {
        // 检查增强子弹
        EnhancedBullet enhancedScript = bullet.GetComponent<EnhancedBullet>();
        if (enhancedScript != null)
        {
            enhancedScript.SetDirection(direction);
            return;
        }
        
        // 检查普通子弹
        Bullet bulletScript = bullet.GetComponent<Bullet>();
        if (bulletScript != null)
        {
            bulletScript.SetDirection(direction);
        }
    }
    
    /// <summary>
    /// 播放武器效果
    /// </summary>
    private void PlayWeaponEffects(WeaponData weapon, Vector3 firePosition)
    {
        if (weapon.muzzleFlash != null)
        {
            Instantiate(weapon.muzzleFlash, firePosition, Quaternion.identity);
        }

        if (weapon.shootSound != null)
        {
            AudioManager.Instance?.PlaySound(weapon.shootSound.name);
        }
    }
    
    /// <summary>
    /// 开始装弹
    /// </summary>
    public void StartReload()
    {
        string weaponID = CurrentWeaponID;
        if (string.IsNullOrEmpty(weaponID)) return;
        
        var weapon = CurrentWeapon;
        if (weapon == null) return;
        
        // 检查是否需要装弹
        int maxAmmo = GetFinalMaxAmmo(weapon);
        if (IsReloading || weaponAmmoCount[weaponID] >= maxAmmo) return;
        
        weaponReloadStatus[weaponID] = true;
        weaponReloadTimer[weaponID] = weapon.GetCurrentReloadTime();

        if (weapon.reloadSound != null)
        {
            AudioManager.Instance?.PlaySound(weapon.reloadSound.name);
        }
        
        Debug.Log($"开始装弹: {weapon.weaponName}");
    }
    
    /// <summary>
    /// 设置瞄准状态
    /// </summary>
    public void SetAiming(bool aiming)
    {
        if (isAiming != aiming)
        {
            isAiming = aiming;
            UpdatePlayerMoveSpeed();
        }
    }
    
    /// <summary>
    /// 更新玩家移动速度
    /// </summary>
    private void UpdatePlayerMoveSpeed()
    {
        if (playerController == null) return;
        
        float speedMultiplier = 1f;
        
        if (CurrentWeapon != null)
        {
            speedMultiplier = WeaponUpgradeSystem.Instance.GetWeaponMoveSpeedMultiplier(CurrentWeaponID, isAiming);
        }
        
        // 应用移动速度倍数到玩家控制器
        playerController.SetWeaponSpeedMultiplier(speedMultiplier);
    }

    private void Update()
    {
        // 检查系统是否需要重新初始化
        if (equippedWeaponIDs.Count == 0 && WeaponUpgradeSystem.Instance != null)
        {
            Debug.Log("检测到武器系统未初始化，尝试重新初始化...");
            InitializeWeaponSystem();
        }
        
        // 处理换弹输入（仅本地玩家）
        if (photonView != null && photonView.IsMine)
        {
            HandleReloadInput();
        }
        
        // 处理所有武器的装弹计时器
        var weaponIDs = new List<string>(weaponReloadTimer.Keys);
        foreach (string weaponID in weaponIDs)
        {
            if (weaponReloadStatus.ContainsKey(weaponID) && weaponReloadStatus[weaponID])
            {
                weaponReloadTimer[weaponID] -= Time.deltaTime;
                if (weaponReloadTimer[weaponID] <= 0)
                {
                    CompleteReload(weaponID);
                }
            }
        }
    }
    
    /// <summary>
    /// 处理换弹输入
    /// </summary>
    private void HandleReloadInput()
    {
        // 检测R键输入
        if (Input.GetKeyDown(KeyCode.R))
        {
            // 检查是否可以换弹
            if (CanStartReload())
            {
                StartReload();
                Debug.Log("通过键盘触发换弹");
            }
            else
            {
                // 给出反馈为什么不能换弹
                if (IsReloading)
                {
                    Debug.Log("正在换弹中，无法重复换弹");
                }
                else if (CurrentWeapon == null)
                {
                    Debug.Log("没有当前武器，无法换弹");
                }
                else if (CurrentAmmo >= CurrentWeapon.GetCurrentMaxAmmo())
                {
                    Debug.Log("弹药已满，无需换弹");
                }
            }
        }
    }
    
    /// <summary>
    /// 检查是否可以开始换弹
    /// </summary>
    public bool CanStartReload()
    {
        // 检查基本条件
        if (IsReloading) return false;
        if (CurrentWeapon == null) return false;
        
        // 检查弹药是否已满
        int maxAmmo = GetFinalMaxAmmo(CurrentWeapon);
        return CurrentAmmo < maxAmmo;
    }
    
    /// <summary>
    /// 完成装弹
    /// </summary>
    private void CompleteReload(string weaponID)
    {
        var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
        if (weaponData == null) return;
        
        int maxAmmo = GetFinalMaxAmmo(weaponData);
        weaponAmmoCount[weaponID] = maxAmmo;
        weaponReloadStatus[weaponID] = false;
        weaponReloadTimer[weaponID] = 0f;
        
        Debug.Log($"装弹完成: {weaponData.weaponName}, 弹药: {maxAmmo}");
    }
    
    /// <summary>
    /// 获取装弹进度
    /// </summary>
    public float GetReloadProgress()
    {
        string weaponID = CurrentWeaponID;
        if (string.IsNullOrEmpty(weaponID) || !IsReloading) return 1f;
        
        var weapon = CurrentWeapon;
        if (weapon == null) return 1f;
        
        float reloadTime = weapon.GetCurrentReloadTime();
        float remainingTime = weaponReloadTimer[weaponID];
        
        return 1f - (remainingTime / reloadTime);
    }
    
    /// <summary>
    /// 当获得新武器时调用
    /// </summary>
    public void OnWeaponUnlocked(string weaponID)
    {
        EquipWeapon(weaponID);
    }
    
    /// <summary>
    /// 切换到指定武器ID
    /// </summary>
    public bool SwitchToWeaponByID(string weaponID)
    {
        if (string.IsNullOrEmpty(weaponID))
        {
            Debug.LogWarning("武器ID不能为空");
            return false;
        }
        
        // 首先确保武器已装备
        if (!equippedWeaponIDs.Contains(weaponID))
        {
            EquipWeapon(weaponID);
        }
        
        // 找到武器在装备列表中的索引
        int weaponIndex = equippedWeaponIDs.IndexOf(weaponID);
        if (weaponIndex >= 0)
        {
            // 切换到该武器
            SwitchWeapon(weaponIndex);
            Debug.Log($"成功切换到武器: {weaponID}");
            return true;
        }
        else
        {
            Debug.LogWarning($"无法切换到武器: {weaponID}，武器未在装备列表中");
            return false;
        }
    }
    
    /// <summary>
    /// 获取武器状态信息（用于UI显示）
    /// </summary>
    public string GetWeaponStatusText()
    {
        var weapon = CurrentWeapon;
        if (weapon == null) return "无武器";
        
        string status = $"{weapon.weaponName}\n";
        int maxAmmo = GetFinalMaxAmmo(weapon);
        status += $"弹药: {CurrentAmmo}/{maxAmmo}\n";
        
        if (IsReloading)
        {
            float progress = GetReloadProgress();
            status += $"装弹中... {(progress * 100):F0}%";
        }
        
        return status;
    }
    
    /// <summary>
    /// 调试：验证武器同步状态
    /// </summary>
    [ContextMenu("验证武器同步状态")]
    public void ValidateWeaponSyncStatus()
    {
        Debug.Log("=== 武器同步状态验证 ===");
        Debug.Log($"PhotonView存在: {photonView != null}");
        Debug.Log($"是本地玩家: {photonView?.IsMine}");
        Debug.Log($"当前武器索引: {currentWeaponIndex}");
        Debug.Log($"当前武器ID: {CurrentWeaponID}");
        Debug.Log($"装备武器数量: {equippedWeaponIDs.Count}");
        
        var weapon = CurrentWeapon;
        if (weapon != null)
        {
            Debug.Log($"当前武器: {weapon.weaponName} (类型: {weapon.weaponType})");
        }
        else
        {
            Debug.Log("当前武器: null");
        }
    }
    
    #region 网络同步
    /// <summary>
    /// 同步武器切换RPC
    /// </summary>
    [PunRPC]
    private void SyncWeaponSwitch(int weaponIndex, string weaponID)
    {
        Debug.Log($"[网络同步] 接收到武器切换: 索引={weaponIndex}, 武器ID={weaponID}");
        
        // 确保武器已装备
        if (!string.IsNullOrEmpty(weaponID) && !equippedWeaponIDs.Contains(weaponID))
        {
            EquipWeapon(weaponID);
        }
        
        // 切换武器但不触发网络同步（避免循环）
        if (weaponIndex >= 0 && weaponIndex < equippedWeaponIDs.Count)
        {
            currentWeaponIndex = weaponIndex;
            
            var weapon = CurrentWeapon;
            if (weapon != null)
            {
                Debug.Log($"[网络同步] 成功切换到武器: {weapon.weaponName}");
                
                // 只更新移动速度，外观更新由PlayerController的RPC处理
                UpdatePlayerMoveSpeed();
            }
        }
    }
    
    /// <summary>
    /// 网络同步当前武器索引
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 发送当前武器索引和武器ID
            stream.SendNext(currentWeaponIndex);
            stream.SendNext(CurrentWeaponID);
        }
        else
        {
            // 接收并应用武器状态
            int networkWeaponIndex = (int)stream.ReceiveNext();
            string networkWeaponID = (string)stream.ReceiveNext();
            
            // 只有当武器索引或ID发生变化时才更新
            if (networkWeaponIndex != currentWeaponIndex || networkWeaponID != CurrentWeaponID)
            {
                // 确保武器已装备
                if (!string.IsNullOrEmpty(networkWeaponID) && !equippedWeaponIDs.Contains(networkWeaponID))
                {
                    EquipWeapon(networkWeaponID);
                }
                
                // 更新武器索引
                if (networkWeaponIndex >= 0 && networkWeaponIndex < equippedWeaponIDs.Count)
                {
                    currentWeaponIndex = networkWeaponIndex;
                    Debug.Log($"[网络同步] 武器切换到索引: {currentWeaponIndex}, 武器ID: {CurrentWeaponID}");
                    
                    // 新增：触发武器切换事件，确保UI更新
                    if (WeaponSwitchManager.Instance != null)
                    {
                        WeaponSwitchManager.Instance.TriggerWeaponSwitchedEvent(CurrentWeaponID);
                    }
                }
            }
        }
    }
    #endregion
    
    /// <summary>
    /// 获取最终弹药容量（包含道具加成）
    /// </summary>
    private int GetFinalMaxAmmo(WeaponData weapon)
    {
        int baseAmmo = weapon.GetCurrentMaxAmmo();
        
        // 应用PlayerStats道具加成
        if (playerStats != null)
        {
            int finalAmmo = Mathf.RoundToInt(baseAmmo * playerStats.ammoCapacityMultiplier);
            return Mathf.Max(1, finalAmmo);
        }
        
        return baseAmmo;
    }
    
    /// <summary>
    /// 获取当前武器的最大弹药（包含道具加成），供UI调用
    /// </summary>
    public int GetCurrentWeaponMaxAmmo()
    {
        var weapon = CurrentWeapon;
        if (weapon == null) return 0;
        return GetFinalMaxAmmo(weapon);
    }
} 