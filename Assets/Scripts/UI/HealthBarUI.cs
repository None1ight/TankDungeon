using UnityEngine;

public class HealthBarUI : MonoBehaviour
{
    [Header("血条设置")]
    public Transform enemyTransform; // 敌人的Transform
    public Vector3 offset = new Vector3(0, 0, 0); // 血条相对敌人的偏移
    public bool followRotation = false; // 是否跟随敌人旋转
    
    private Canvas canvas;
    private Camera mainCamera;
    
    void Start()
    {
        canvas = GetComponent<Canvas>();
        mainCamera = Camera.main;
        
        
        // 如果没有指定敌人Transform，尝试从父对象获取
        if (enemyTransform == null && transform.parent != null)
        {
            enemyTransform = transform.parent;
        }
    }
    
    void LateUpdate()
    {
        if (enemyTransform == null) return;
        
        // 更新位置 - 跟随敌人但保持偏移
        transform.position = enemyTransform.position + offset;
        
        if (!followRotation)
        {
            // 血条始终保持正确朝向，不跟随敌人旋转
            if (mainCamera != null)
            {
                // 让血条面向摄像机
                transform.LookAt(transform.position + mainCamera.transform.rotation * Vector3.forward,
                                mainCamera.transform.rotation * Vector3.up);
            }
            else
            {
                // 如果没有摄像机，保持世界坐标的正常朝向
                transform.rotation = Quaternion.identity;
            }
        }
    }
    
    /// <summary>
    /// 设置血条的可见性
    /// </summary>
    public void SetVisible(bool visible)
    {
        if (canvas != null)
        {
            canvas.enabled = visible;
        }
    }
} 