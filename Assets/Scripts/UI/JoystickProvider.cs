using System;
using System.Reflection;
using UnityEngine;

public class JoystickProvider : MonoBehaviour
{
    [Tooltip("指向第三方摇杆组件（如 VariableJoystick/FixedJoystick/FloatingJoystick/DynamicJoystick）")]
    public VariableJoystick joystickComponent;

    private PropertyInfo directionProp;
    private PropertyInfo horizontalProp;
    private PropertyInfo verticalProp;

    private void Awake()
    {
        CacheMembers();
    }

    private void OnValidate()
    {
        CacheMembers();
    }

    private void CacheMembers()
    {
        directionProp = null;
        horizontalProp = null;
        verticalProp = null;

        if (joystickComponent == null) return;
        var t = joystickComponent.GetType();
        directionProp = t.GetProperty("Direction", BindingFlags.Instance | BindingFlags.Public);
        horizontalProp = t.GetProperty("Horizontal", BindingFlags.Instance | BindingFlags.Public);
        verticalProp = t.GetProperty("Vertical", BindingFlags.Instance | BindingFlags.Public);
    }

    public Vector2 Direction
    {
        get
        {
            if (joystickComponent == null) return Vector2.zero;

            // 优先使用 Direction 属性
            if (directionProp != null && directionProp.PropertyType == typeof(Vector2))
            {
                try
                {
                    return (Vector2)directionProp.GetValue(joystickComponent);
                }
                catch { }
            }

            // 退化为 Horizontal/Vertical 组合
            float h = 0f, v = 0f;
            if (horizontalProp != null && horizontalProp.PropertyType == typeof(float))
            {
                try { h = (float)horizontalProp.GetValue(joystickComponent); } catch { }
            }
            if (verticalProp != null && verticalProp.PropertyType == typeof(float))
            {
                try { v = (float)verticalProp.GetValue(joystickComponent); } catch { }
            }
            return new Vector2(h, v);
        }
    }
} 