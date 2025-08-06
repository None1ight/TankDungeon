using UnityEngine;
using Photon.Pun;

/// <summary>
/// 通用敌人动画控制器 - 支持多种敌人类型的动画系统
/// 基于标准化的Animator参数设计，可复用于不同敌人
/// </summary>
public class EnemyAnimationController : MonoBehaviourPun
{
    [Header("动画组件")]
    public Animator animator;
    
    [Header("动画参数配置")]
    [Tooltip("是否使用移动布尔参数（如isMoving），如果false则使用Speed浮点参数")]
    public bool useMovingBool = true;
    
    [Header("布尔参数名称 (当useMovingBool=true时使用)")]
    [SerializeField] private string movingBoolParameter = "isMoving";
    
    [Header("浮点参数名称 (当useMovingBool=false时使用)")]
    [SerializeField] private string speedFloatParameter = "Speed";
    
    [Header("触发器参数名称")]
    [SerializeField] private string attackTriggerParameter = "attackTrigger";
    [SerializeField] private string takeDamageTriggerParameter = "takeDamageTrigger";
    [SerializeField] private string deathTriggerParameter = "deathTrigger";
    
    [Header("状态名称 (可选，用于精确状态检查)")]
    [SerializeField] private string idleStateName = "";
    [SerializeField] private string movementStateName = "";
    [SerializeField] private string attackStateName = "";
    [SerializeField] private string takeDamageStateName = "";
    [SerializeField] private string deathStateName = "";
    
    [Header("动画设置")]
    [SerializeField] private float movementThreshold = 0.1f; // 移动速度阈值
    [SerializeField] private bool enableStateChecking = true; // 是否启用状态检查
    [SerializeField] private bool enableNetworkSync = true; // 是否启用网络同步
    
    private NetworkEnemy networkEnemy;
    private bool isInitialized = false;
    private bool currentMovingState = false;
    private bool isDead = false;
    
    // 动画状态缓存
    private AnimatorStateInfo currentStateInfo;
    private int lastStateHash = 0;
    
    private void Awake()
    {
        InitializeComponents();
    }
    
    private void Start()
    {
        if (isInitialized)
        {
            // 初始化为停止状态
            SetMovement(0f);
        }
    }
    
    /// <summary>
    /// 初始化组件
    /// </summary>
    private void InitializeComponents()
    {
        // 获取Animator组件
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
        
        // 获取NetworkEnemy组件
        networkEnemy = GetComponent<NetworkEnemy>();
        
        if (animator == null)
        {
            Debug.LogError($"敌人 {name} 没有找到Animator组件！请确保GameObject上有Animator组件。");
            return;
        }
        
        // 验证参数是否存在
        ValidateAnimatorParameters();
        
        isInitialized = true;
        Debug.Log($"敌人动画控制器 {name} 初始化完成，使用{(useMovingBool ? "布尔" : "浮点")}参数模式");
    }
    
    /// <summary>
    /// 验证Animator参数是否存在
    /// </summary>
    private void ValidateAnimatorParameters()
    {
        if (!animator) return;
        
        // 检查移动参数
        if (useMovingBool)
        {
            if (!HasParameter(movingBoolParameter, AnimatorControllerParameterType.Bool))
            {
                Debug.LogWarning($"敌人 {name}: 未找到布尔参数 '{movingBoolParameter}'");
            }
        }
        else
        {
            if (!HasParameter(speedFloatParameter, AnimatorControllerParameterType.Float))
            {
                Debug.LogWarning($"敌人 {name}: 未找到浮点参数 '{speedFloatParameter}'");
            }
        }
        
        // 检查触发器参数
        if (!HasParameter(attackTriggerParameter, AnimatorControllerParameterType.Trigger))
        {
            Debug.LogWarning($"敌人 {name}: 未找到触发器参数 '{attackTriggerParameter}'");
        }
        
        if (!HasParameter(takeDamageTriggerParameter, AnimatorControllerParameterType.Trigger))
        {
            Debug.LogWarning($"敌人 {name}: 未找到触发器参数 '{takeDamageTriggerParameter}'");
        }
        
        if (!HasParameter(deathTriggerParameter, AnimatorControllerParameterType.Trigger))
        {
            Debug.LogWarning($"敌人 {name}: 未找到触发器参数 '{deathTriggerParameter}'");
        }
        

    }
    
    /// <summary>
    /// 检查Animator是否有指定参数
    /// </summary>
    private bool HasParameter(string paramName, AnimatorControllerParameterType paramType)
    {
        if (!animator || string.IsNullOrEmpty(paramName)) return false;
        
        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.name == paramName && param.type == paramType)
            {
                return true;
            }
        }
        return false;
    }
    
    /// <summary>
    /// 设置移动动画
    /// </summary>
    /// <param name="speed">移动速度</param>
    public void SetMovement(float speed)
    {
        if (!isInitialized || isDead) return;
        
        bool shouldMove = speed > movementThreshold;
        
        if (useMovingBool)
        {
            // 使用布尔参数控制移动
            if (currentMovingState != shouldMove)
            {
                currentMovingState = shouldMove;
                animator.SetBool(movingBoolParameter, shouldMove);
                
                if (enableNetworkSync && photonView.IsMine)
                {
                    photonView.RPC("SyncMovementBool", RpcTarget.Others, shouldMove);
                }
            }
        }
        else
        {
            // 使用浮点参数控制移动
            animator.SetFloat(speedFloatParameter, speed);
            
            if (enableNetworkSync && photonView.IsMine)
            {
                photonView.RPC("SyncMovementFloat", RpcTarget.Others, speed);
            }
        }
    }
    
    /// <summary>
    /// 设置空闲动画
    /// </summary>
    public void SetIdle()
    {
        SetMovement(0f);
    }
    
    /// <summary>
    /// 触发攻击动画
    /// </summary>
    public void TriggerAttack()
    {
        if (!isInitialized || isDead) return;
        
        // 状态检查（如果启用）
        if (enableStateChecking && !CanAttack())
        {
            Debug.LogWarning($"敌人 {name} 当前状态不允许攻击");
            return;
        }
        
        animator.SetTrigger(attackTriggerParameter);
        
        if (enableNetworkSync && photonView.IsMine)
        {
            photonView.RPC("SyncAttackTrigger", RpcTarget.Others);
        }
    }
    
    /// <summary>
    /// 触发受伤动画
    /// </summary>
    public void TriggerTakeDamage()
    {
        if (!isInitialized || isDead) return;
        
        animator.SetTrigger(takeDamageTriggerParameter);
        
        if (enableNetworkSync && photonView.IsMine)
        {
            photonView.RPC("SyncTakeDamageTrigger", RpcTarget.Others);
        }
    }
    
    /// <summary>
    /// 触发死亡动画
    /// </summary>
    public void TriggerDeath()
    {
        if (!isInitialized) return;
        
        isDead = true;
        animator.SetTrigger(deathTriggerParameter);
        
        if (enableNetworkSync && photonView.IsMine)
        {
            photonView.RPC("SyncDeathTrigger", RpcTarget.Others);
        }
    }
    
    /// <summary>
    /// 检查是否可以攻击
    /// </summary>
    private bool CanAttack()
    {
        if (!enableStateChecking) return true;
        
        // 如果没有指定状态名称，跳过检查
        if (string.IsNullOrEmpty(attackStateName) && string.IsNullOrEmpty(idleStateName) && string.IsNullOrEmpty(movementStateName))
        {
            return true;
        }
        
        currentStateInfo = animator.GetCurrentAnimatorStateInfo(0);
        
        // 检查是否在允许攻击的状态
        return IsInState(idleStateName) || IsInState(movementStateName);
    }
    
    /// <summary>
    /// 检查是否在指定状态
    /// </summary>
    private bool IsInState(string stateName)
    {
        if (string.IsNullOrEmpty(stateName)) return false;
        return currentStateInfo.IsName(stateName);
    }
    
    /// <summary>
    /// 检查攻击动画是否完成
    /// </summary>
    public bool IsAttackAnimationComplete()
    {
        if (!isInitialized) return true;
        
        // 如果没有指定攻击状态名称，使用通用判断
        if (string.IsNullOrEmpty(attackStateName))
        {
            return true;
        }
        
        currentStateInfo = animator.GetCurrentAnimatorStateInfo(0);
        
        if (IsInState(attackStateName))
        {
            return currentStateInfo.normalizedTime >= 1.0f;
        }
        
        return true;
    }
    
    /// <summary>
    /// 获取当前动画状态名称（调试用）
    /// </summary>
    public string GetCurrentStateName()
    {
        if (!isInitialized) return "未初始化";
        
        currentStateInfo = animator.GetCurrentAnimatorStateInfo(0);
        
        // 如果有指定状态名称，使用精确匹配
        if (!string.IsNullOrEmpty(idleStateName) && IsInState(idleStateName)) return "Idle";
        if (!string.IsNullOrEmpty(movementStateName) && IsInState(movementStateName)) return "Movement";
        if (!string.IsNullOrEmpty(attackStateName) && IsInState(attackStateName)) return "Attack";
        if (!string.IsNullOrEmpty(takeDamageStateName) && IsInState(takeDamageStateName)) return "TakeDamage";
        if (!string.IsNullOrEmpty(deathStateName) && IsInState(deathStateName)) return "Death";
        
        // 否则返回Unity状态名称
        return currentStateInfo.shortNameHash.ToString();
    }
    
    /// <summary>
    /// 重置动画控制器（复活时使用）
    /// </summary>
    public void ResetAnimationController()
    {
        if (!isInitialized) return;
        
        isDead = false;
        currentMovingState = false;
        
        if (useMovingBool)
        {
            animator.SetBool(movingBoolParameter, false);
        }
        else
        {
            animator.SetFloat(speedFloatParameter, 0f);
        }
        
        Debug.Log($"敌人 {name} 动画控制器已重置");
    }
    
    /// <summary>
    /// 应用动画配置
    /// </summary>
    public void ApplyConfig(EnemyAnimationConfig config)
    {
        if (config == null)
        {
            Debug.LogError("动画配置为空");
            return;
        }
        
        useMovingBool = config.useMovingBool;
        movingBoolParameter = config.movingBoolParameter;
        speedFloatParameter = config.speedFloatParameter;
        attackTriggerParameter = config.attackTriggerParameter;
        takeDamageTriggerParameter = config.takeDamageTriggerParameter;
        deathTriggerParameter = config.deathTriggerParameter;
        
        idleStateName = config.idleStateName;
        movementStateName = config.movementStateName;
        attackStateName = config.attackStateName;
        takeDamageStateName = config.takeDamageStateName;
        deathStateName = config.deathStateName;
        
        movementThreshold = config.movementThreshold;
        enableStateChecking = config.enableStateChecking;
        enableNetworkSync = config.enableNetworkSync;
        
        // 重新验证参数
        ValidateAnimatorParameters();
        
        Debug.Log($"已应用配置 '{config.configName}' 到 {name}");
    }
    
    #region 网络同步RPC方法
    
    [PunRPC]
    private void SyncMovementBool(bool isMoving)
    {
        if (animator != null && useMovingBool)
        {
            animator.SetBool(movingBoolParameter, isMoving);
            currentMovingState = isMoving;
        }
    }
    
    [PunRPC]
    private void SyncMovementFloat(float speed)
    {
        if (animator != null && !useMovingBool)
        {
            animator.SetFloat(speedFloatParameter, speed);
        }
    }
    
    [PunRPC]
    private void SyncAttackTrigger()
    {
        if (animator != null)
        {
            animator.SetTrigger(attackTriggerParameter);
        }
    }
    
    [PunRPC]
    private void SyncTakeDamageTrigger()
    {
        if (animator != null)
        {
            animator.SetTrigger(takeDamageTriggerParameter);
        }
    }
    
    [PunRPC]
    private void SyncDeathTrigger()
    {
        if (animator != null)
        {
            isDead = true;
            animator.SetTrigger(deathTriggerParameter);
        }
    }
    
    #endregion
    
    #region 调试和测试功能
    
    [ContextMenu("测试攻击动画")]
    private void TestAttackAnimation()
    {
        TriggerAttack();
    }
    
    [ContextMenu("测试受伤动画")]
    private void TestTakeDamageAnimation()
    {
        TriggerTakeDamage();
    }
    
    [ContextMenu("测试死亡动画")]
    private void TestDeathAnimation()
    {
        TriggerDeath();
    }
    
    [ContextMenu("测试移动动画")]
    private void TestMovementAnimation()
    {
        SetMovement(5f);
    }
    
    [ContextMenu("测试空闲动画")]
    private void TestIdleAnimation()
    {
        SetIdle();
    }
    
    [ContextMenu("显示当前状态")]
    private void ShowCurrentState()
    {
        Debug.Log($"敌人 {name} 当前动画状态: {GetCurrentStateName()}");
        if (useMovingBool)
        {
            Debug.Log($"移动状态: {currentMovingState}");
        }
        Debug.Log($"死亡状态: {isDead}");
    }
    
    [ContextMenu("重置动画控制器")]
    private void TestResetController()
    {
        ResetAnimationController();
    }
    
               [ContextMenu("验证参数")]
           private void TestValidateParameters()
           {
               ValidateAnimatorParameters();
           }
           
           [ContextMenu("显示攻击动画进度")]
           private void ShowAttackAnimationProgress()
           {
               float progress = GetAttackAnimationProgress();
               Debug.Log($"敌人 {name} 攻击动画进度: {progress:F2} ({progress * 100:F1}%)");
               Debug.Log($"当前动画状态: {GetCurrentStateName()}");
           }
    
               #endregion
           
           #region 动画进度检测
           
           /// <summary>
           /// 获取攻击动画的进度（0-1）
           /// </summary>
           public float GetAttackAnimationProgress()
           {
               if (!isInitialized || string.IsNullOrEmpty(attackStateName)) 
                   return 1f; // 如果没有指定攻击状态，返回完成状态
               
               currentStateInfo = animator.GetCurrentAnimatorStateInfo(0);
               
               if (IsInState(attackStateName))
               {
                   return Mathf.Clamp01(currentStateInfo.normalizedTime);
               }
               
               return 0f; // 不在攻击状态
           }
           
           /// <summary>
           /// 检查攻击动画是否达到指定进度
           /// </summary>
           public bool IsAttackAnimationAtProgress(float targetProgress)
           {
               float currentProgress = GetAttackAnimationProgress();
               return currentProgress >= targetProgress;
           }
           
           /// <summary>
           /// 获取当前动画的进度（0-1）
           /// </summary>
           public float GetCurrentAnimationProgress()
           {
               if (!isInitialized) return 1f;
               
               currentStateInfo = animator.GetCurrentAnimatorStateInfo(0);
               return Mathf.Clamp01(currentStateInfo.normalizedTime);
           }

           
           #endregion
       } 