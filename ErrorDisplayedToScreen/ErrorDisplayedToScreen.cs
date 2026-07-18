/***********************************
*    Description：错误信息屏幕显示脚本，支持致命错误（退出按钮）和非致命错误（关闭按钮）两种模式
*    Mountpoint：挂载在错误提示面板的根物体上，拖拽赋值各UI组件
*    Date：2022.06
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ErrorDisplayedToScreen : MonoBehaviour
{
    [Header("【错误提示显示】—— v1.0")]
    [SerializeField] private GameObject objErr; // 错误提示面板
    [SerializeField] private Text textTitle; // 错误信息文本
    [SerializeField] private Button butExit; // 致命错误-退出按钮
    [SerializeField] private Button butClose; // 非致命错误-关闭按钮

    private void Awake()
    {
        // 初始化：隐藏错误面板，绑定按钮基础事件
        if (objErr != null)
            objErr.SetActive(false);

        // 绑定退出按钮事件（退出应用）
        if (butExit != null)
        {
            butExit.onClick.RemoveAllListeners();
            butExit.onClick.AddListener(OnExitButtonClick);
        }

        // 绑定关闭按钮事件（隐藏面板）
        if (butClose != null)
        {
            butClose.onClick.RemoveAllListeners();
            butClose.onClick.AddListener(OnCloseButtonClick);
        }
    }

    /// <summary>
    /// 显示错误提示面板
    /// </summary>
    /// <param name="errorReason">错误原因描述</param>
    /// <param name="isFatalError">是否为致命错误（致命则显示退出按钮，否则显示关闭按钮）</param>
    public void ShowError(string errorReason, bool isFatalError = false)
    {
        // 安全检查：防止组件未赋值导致空指针
        if (objErr == null)
        {
            Debug.LogError("ErrorDisplayedToScreen: objErr未赋值，无法显示错误提示");
            return;
        }
        if (textTitle == null)
        {
            Debug.LogError("ErrorDisplayedToScreen: textTitle未赋值，无法显示错误信息");
            objErr.SetActive(true);
            return;
        }

        // 1. 设置错误信息文本
        textTitle.text = string.IsNullOrEmpty(errorReason) ? "未知错误" : errorReason;

        // 2. 控制按钮显隐：致命错误显示退出按钮，非致命显示关闭按钮
        if (butExit != null)
            butExit.gameObject.SetActive(isFatalError);
        if (butClose != null)
            butClose.gameObject.SetActive(!isFatalError);

        // 3. 显示错误面板
        objErr.SetActive(true);

        // 可选：打印错误日志到控制台，方便调试
        if (isFatalError)
            Debug.LogError($"【致命错误】{errorReason}");
        else
            Debug.LogWarning($"【非致命错误】{errorReason}");
    }

    /// <summary>
    /// 退出按钮点击事件（致命错误时触发，退出应用）
    /// </summary>
    private void OnExitButtonClick()
    {
        // 不同平台的退出逻辑适配
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; // 编辑器模式下停止播放
#elif UNITY_STANDALONE
        Application.Quit(); // 独立平台（PC/主机）退出程序
#elif UNITY_ANDROID || UNITY_IOS
        // 移动端可根据需求处理（如返回主界面/退出应用）
        Application.Quit();
#endif
    }

    /// <summary>
    /// 关闭按钮点击事件（非致命错误时触发，隐藏错误面板）
    /// </summary>
    private void OnCloseButtonClick()
    {
        if (objErr != null)
            objErr.SetActive(false);
    }

    // 可选：提供无参数重载，快速显示默认未知错误
    public void ShowDefaultError()
    {
        ShowError("发生未知错误，请重试", false);
    }

    // 可选：提供快速显示致命错误的重载
    public void ShowFatalError(string errorReason)
    {
        ShowError(errorReason, true);
    }
}