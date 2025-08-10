using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class JoystickOld : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("摇杆设置")]
    public float handleRange = 1f;
    public float deadZone = 0f;
    
    [Header("UI组件")]
    public RectTransform background;
    public RectTransform handle;
    
    [Header("摇杆类型")]
    public bool isMoveJoystick = true;
    
    // 公共属性
    public float Horizontal { get { return (snapX) ? SnapFloat(input.x, AxisOptions.Horizontal) : input.x; } }
    public float Vertical { get { return (snapY) ? SnapFloat(input.y, AxisOptions.Vertical) : input.y; } }
    public Vector2 Direction { get { return new Vector2(Horizontal, Vertical); } }
    
    // 输入值
    public float HandleRange
    {
        get { return handleRange; }
        set { handleRange = Mathf.Abs(value); }
    }
    
    public float DeadZone
    {
        get { return deadZone; }
        set { deadZone = Mathf.Abs(value); }
    }
    
    public bool SnapX { get { return snapX; } set { snapX = value; } }
    public bool SnapY { get { return snapY; } set { snapY = value; } }
    
    [SerializeField] private AxisOptions axisOptions = AxisOptions.Both;
    [SerializeField] private bool snapX = false;
    [SerializeField] private bool snapY = false;
    
    // 私有变量
    private RectTransform baseRect;
    private Canvas canvas;
    private Camera uiCamera;
    private Vector2 input = Vector2.zero;
    
    public enum AxisOptions { Both, Horizontal, Vertical }
    
    [Header("摇杆标识")]
    public JoystickType joystickType = JoystickType.Move;
    
    public enum JoystickType
    {
        Move,  // 移动摇杆
        Aim    // 瞄准摇杆
    }
    
    // 获取摇杆是否被激活（超过死区）
    public bool IsActive
    {
        get { return input.magnitude > deadZone; }
    }
    
    // 获取摇杆强度（0-1）
    public float Magnitude
    {
        get { return Mathf.Clamp01(input.magnitude); }
    }
    
    // 为不同类型的摇杆设置不同的标签
    private void Start()
    {
        HandleRange = handleRange;
        DeadZone = deadZone;
        baseRect = GetComponent<RectTransform>();
        canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
            Debug.LogError("The Joystick is not placed inside a canvas");
        
        Vector2 center = new Vector2(0.5f, 0.5f);
        background.pivot = center;
        handle.anchorMin = center;
        handle.anchorMax = center;
        handle.pivot = center;
        handle.anchoredPosition = Vector2.zero;
        
        // 根据摇杆类型设置标签
        switch (joystickType)
        {
            case JoystickType.Move:
                gameObject.tag = "MoveJoystick";
                break;
            case JoystickType.Aim:
                gameObject.tag = "AimJoystick";
                break;
        }
    }
    
    public virtual void OnPointerDown(PointerEventData eventData)
    {
        OnDrag(eventData);
    }
    
    public void OnDrag(PointerEventData eventData)
    {
        uiCamera = null;
        if (canvas.renderMode == RenderMode.ScreenSpaceCamera)
            uiCamera = canvas.worldCamera;
        
        Vector2 radius = Vector2.zero;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(baseRect, eventData.position, uiCamera, out radius);
        radius = Vector2.ClampMagnitude(radius, baseRect.sizeDelta.x / 2);
        input = (radius.magnitude > deadZone) ? radius : Vector2.zero;
        
        // 计算摇杆位置
        Vector2 handlePosition = Vector2.zero;
        if (radius.magnitude > deadZone)
        {
            if (radius.magnitude > baseRect.sizeDelta.x / 2)
                radius = radius.normalized * (baseRect.sizeDelta.x / 2);
            handlePosition = radius;
        }
        
        handle.anchoredPosition = handlePosition;
    }
    
    public virtual void OnPointerUp(PointerEventData eventData)
    {
        input = Vector2.zero;
        handle.anchoredPosition = Vector2.zero;
    }
    
    private float SnapFloat(float value, AxisOptions snapAxis)
    {
        if (value == 0)
            return value;
        
        if (axisOptions == AxisOptions.Both)
        {
            float angle = Vector2.Angle(input, Vector2.up);
            if (snapAxis == AxisOptions.Horizontal)
            {
                if (angle < 22.5f || angle > 157.5f)
                    return 0;
                else
                    return (value > 0) ? 1 : -1;
            }
            else if (snapAxis == AxisOptions.Vertical)
            {
                if (angle > 67.5f && angle < 112.5f)
                    return 0;
                else
                    return (value > 0) ? 1 : -1;
            }
            return value;
        }
        else
        {
            if (value > 0)
                return 1;
            if (value < 0)
                return -1;
        }
        return 0;
    }
    
    protected Vector2 ScreenPointToAnchoredPosition(Vector2 screenPosition)
    {
        Vector2 localPoint = Vector2.zero;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(baseRect, screenPosition, uiCamera, out localPoint))
        {
            Vector2 pivotOffset = baseRect.pivot * baseRect.sizeDelta;
            return localPoint - (background.anchorMax * baseRect.sizeDelta) + pivotOffset;
        }
        return Vector2.zero;
    }
} 