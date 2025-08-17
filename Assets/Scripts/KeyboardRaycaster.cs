using Microsoft.MixedReality.Toolkit.Experimental.UI;
using UnityEngine;

public class KeyboardRaycaster : MonoBehaviour
{
    [Header("射线设置")]
    [Tooltip("射线检测的层")]
    public LayerMask targetLayer;

    [Tooltip("射线最大长度")]
    public float rayMaxDistance = 10f;

    [Header("目标物体")]
    [Tooltip("要移动到碰撞点的物体")]
    public Transform targetObject;

    public NonNativeKeyboard keyboard;
    private bool isLongPressActive = false;

    private void Awake()
    {

        // 确保有目标物体
        if (targetObject == null)
        {
            Debug.LogWarning("未指定目标物体，请在Inspector中分配要移动的物体");
        }
    }

    private void OnEnable()
    {
        // 注册长按状态变化的事件监听
        keyboard.OnKeyboardValueKeyPressed += HandleKeyPressed;
    }

    private void OnDisable()
    {
        // 取消事件监听
        if (keyboard != null)
        {
            keyboard.OnKeyboardValueKeyPressed -= HandleKeyPressed;
        }
    }

    private void Update()
    {
        // 当长按激活时发射射线
        if (isLongPressActive && keyboard != null && keyboard.isPressing)
        {
            CastRay();
        }
    }

    private void HandleKeyPressed(KeyboardValueKey key)
    {
        // 更新长按状态
        isLongPressActive = keyboard.isLongPressActive;
    }

    private void CastRay()
    {
        // 从当前物体正前方发射射线
        Ray ray = new Ray(transform.position-transform.forward*0.3f, transform.forward);
        RaycastHit hit;


        // 射线检测
        if (Physics.Raycast(ray, out hit, rayMaxDistance, targetLayer))
        {
            // 如果检测到碰撞且有目标物体，则移动目标物体到碰撞点
            if (targetObject != null)
            {
                targetObject.position = hit.point;
            }
        }
    }

}
