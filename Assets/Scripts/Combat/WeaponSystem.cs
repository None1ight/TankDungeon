using System.Collections.Generic;
using UnityEngine;

public class WeaponSystem : MonoBehaviour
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
        if (WeaponUpgradeSystem.Instance == null) return;
        
        // 装备所有已拥有的武器
        equippedWeaponIDs.Clear();
        foreach (var weapon in WeaponUpgradeSystem.Instance.ownedWeapons)
        {
            EquipWeapon(weapon.weaponID);
        }
        
        // 如果没有武器，给予起始武器
        if (equippedWeaponIDs.Count == 0)
        {
            var startingWeapons = WeaponUpgradeSystem.Instance.allWeapons.FindAll(w => w.source == WeaponSource.StartingWeapon);
            foreach (var weapon in startingWeapons)
            {
                WeaponUpgradeSystem.Instance.UnlockWeapon(weapon.weaponID);
                EquipWeapon(weapon.weaponID);
            }
        }
        
        Debug.Log($"武器系统初始化完成，装备武器数量: {equippedWeaponIDs.Count}");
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
                weaponAmmoCount[weaponID] = weaponData.GetFinalMaxAmmo();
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
        if (weaponIndex >= 0 && weaponIndex < equippedWeaponIDs.Count)
        {
            currentWeaponIndex = weaponIndex;
            
            var weapon = CurrentWeapon;
            if (weapon != null)
            {
                Debug.Log($"切换到武器: {weapon.weaponName}");
                
                // 通知玩家控制器更新移动速度
                UpdatePlayerMoveSpeed();
            }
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
        if (CurrentWeapon == null) return false;
        if (IsReloading) return false;
        if (CurrentAmmo <= 0) return false;
        if (Time.time < nextFireTime) return false;
        
        return true;
    }
    
    /// <summary>
    /// 开火
    /// </summary>
    public void Fire(Vector3 firePosition, Vector2 direction, int shooterID)
    {
        if (!CanFire()) return;
        
        var weapon = CurrentWeapon;
        string weaponID = CurrentWeaponID;
        
        // 创建子弹
        GameObject bullet = Instantiate(weapon.bulletPrefab, firePosition, Quaternion.identity);
        
        if (bullet.TryGetComponent<Bullet>(out Bullet bulletScript))
        {
            // 使用升级后的属性
            bulletScript.Initialize(
                weapon.GetFinalSpeed(),
                weapon.GetFinalDamage(),
                shooterID
            );
            
            // 设置子弹特性
            bulletScript.SetBulletProperties(
                weapon.GetFinalCanBounce(),
                weapon.GetFinalMaxBounces(),
                weapon.GetFinalCanPenetrate(),
                weapon.GetFinalMaxPenetrations(),
                weapon.GetFinalBulletLifetime(),
                weapon.destroyOnWallHit
            );
            
            bulletScript.SetDirection(direction);
        }
        else
        {
            Debug.LogError("子弹组件不存在");
        }
        
        // 消耗弹药
        weaponAmmoCount[weaponID]--;
        nextFireTime = Time.time + weapon.GetFinalFireRate();
        
        // 播放效果
        if (weapon.muzzleFlash != null)
        {
            Instantiate(weapon.muzzleFlash, firePosition, Quaternion.identity);
        }

        if (weapon.shootSound != null)
        {
            AudioManager.Instance?.PlaySound(weapon.shootSound.name);
        }

        // 检查是否需要自动装弹
        if (weaponAmmoCount[weaponID] <= 0)
        {
            StartReload();
        }
        
        Debug.Log($"发射: {weapon.weaponName}, 剩余弹药: {weaponAmmoCount[weaponID]}");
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
        if (IsReloading || weaponAmmoCount[weaponID] >= weapon.GetFinalMaxAmmo()) return;
        
        weaponReloadStatus[weaponID] = true;
        weaponReloadTimer[weaponID] = weapon.GetFinalReloadTime();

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
    /// 完成装弹
    /// </summary>
    private void CompleteReload(string weaponID)
    {
        var weaponData = WeaponUpgradeSystem.Instance?.GetWeaponData(weaponID);
        if (weaponData == null) return;
        
        weaponAmmoCount[weaponID] = weaponData.GetFinalMaxAmmo();
        weaponReloadStatus[weaponID] = false;
        weaponReloadTimer[weaponID] = 0f;
        
        Debug.Log($"装弹完成: {weaponData.weaponName}");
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
        
        float reloadTime = weapon.GetFinalReloadTime();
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
    /// 获取武器状态信息（用于UI显示）
    /// </summary>
    public string GetWeaponStatusText()
    {
        var weapon = CurrentWeapon;
        if (weapon == null) return "无武器";
        
        string status = $"{weapon.weaponName}\n";
        status += $"弹药: {CurrentAmmo}/{weapon.GetFinalMaxAmmo()}\n";
        
        if (IsReloading)
        {
            float progress = GetReloadProgress();
            status += $"装弹中... {(progress * 100):F0}%";
        }
        
        return status;
    }
} 