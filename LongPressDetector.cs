/***********************************
*    Description：长按与短按检测脚本，通过EventTrigger实现，支持自定义长按阈值和事件回调
*    Mountpoint：挂载在需要长按检测的UI按钮上，自动添加EventTrigger组件
*    Date：2022.04
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

[RequireComponent(typeof(EventTrigger))]
public class LongPressDetector : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [Header("长按参数")]
    public float longPressDuration = 5f; // 长按触发阈值（秒）

    [Header("事件回调")]
    public UnityEvent OnClick;   // 短按（不足5秒）回调
    public UnityEvent OnLongPress; // 长按（超过5秒）回调（对应你的PopUp）

    private bool _isPressing;     // 是否正在按压
    private float _pressStartTime; // 按压开始时间
    private bool _isLongPressTriggered; // 是否已触发长按

    #region 核心逻辑
    public void OnPointerDown(PointerEventData eventData)
    {
        // 按下时初始化状态
        _isPressing = true;
        _pressStartTime = Time.time;
        _isLongPressTriggered = false;

        // 启动协程检测长按
        StartCoroutine(CheckLongPress());
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        HandlePressEnd();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        // 手指离开按钮区域，视为抬起
        HandlePressEnd();
    }

    /// <summary>
    /// 处理按压结束逻辑
    /// </summary>
    private void HandlePressEnd()
    {
        if (!_isPressing) return;

        // 停止按压状态
        _isPressing = false;

        // 未触发长按 → 执行短按（OnClick）
        if (!_isLongPressTriggered)
        {
            OnClick?.Invoke();
        }
    }

    /// <summary>
    /// 协程检测长按是否达标
    /// </summary>
    private System.Collections.IEnumerator CheckLongPress()
    {
        // 等待长按阈值时间
        yield return new WaitForSeconds(longPressDuration);

        // 仍在按压且未触发过长按 → 执行长按（PopUp）
        if (_isPressing && !_isLongPressTriggered)
        {
            _isLongPressTriggered = true;
            _isPressing = false;
            OnLongPress?.Invoke();
        }
    }
    #endregion
}