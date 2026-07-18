/***********************************
*    Description：VideoPlayer播放完成事件监听脚本，视频播放完毕后触发UnityEvent回调
*    Mountpoint：挂载在包含VideoPlayer组件的物体上（自动添加），设置完成事件
*    Date：2021.12
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.Events;

[RequireComponent(typeof(VideoPlayer))]
public class VideoPlayerCompleteEvent : MonoBehaviour
{
    [Header("---播完执行事件---")]
    [Tooltip("自动获取VideoPlayer组件")]
    public VideoPlayer videoPlayer;

    [Header("事件设置")]
    public UnityEvent onVideoComplete;
    [Header("事件触发测试")]
    public GameObject onVideoCompletePrompt;

    private void Awake()
    {
        // 如果未指定VideoPlayer，自动获取当前物体上的组件
        if (videoPlayer == null)
        {
            videoPlayer = GetComponent<VideoPlayer>();
        }

        // 确保VideoPlayer不为空
        if (videoPlayer == null)
        {
            Debug.LogError("未找到VideoPlayer组件！");
            return;
        }

        // 添加播放完成事件监听
        videoPlayer.loopPointReached += OnVideoComplete;
    }

    private void OnVideoComplete(VideoPlayer source)
    {
        // 触发UnityEvent
        onVideoComplete.Invoke();

        // 调试日志
        Debug.Log("视频播放完成，事件已触发");

        if (onVideoCompletePrompt != null)
        {
            onVideoCompletePrompt.SetActive(false);
            onVideoCompletePrompt.SetActive(true);
        }
    }

    private void OnDestroy()
    {
        // 移除事件监听以防止内存泄漏
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoComplete;
        }
    }
}