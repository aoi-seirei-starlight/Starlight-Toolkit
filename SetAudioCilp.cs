/***********************************
*    Description：从StreamingAssets路径异步加载音频文件到AudioSource，支持跨平台路径处理
*    Mountpoint：挂载在包含AudioSource组件的物体上，设置音频文件名
*    Date：2022.04
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;

public class SetAudioCilp : MonoBehaviour
public class SetAudioCilp : MonoBehaviour
{
    [Header("自动获取音频cilp，Resources方式，地址不需扩展名")]
    public AudioSource audioSource;
    public string name;
    void Start()
    {
        // 加载音频文件
        StartCoroutine(LoadAudioClipFromStreamingAssets(Application.streamingAssetsPath + name));
    }

    /// <summary>
    /// 从StreamingAssets异步加载音频文件
    /// </summary>
    /// <param name="fileName">音频文件名（带扩展名，如"sound.mp3"）</param>
    /// <param name="audioType">音频类型（可选，自动根据扩展名判断）</param>
    /// <param name="streamAudio">是否流式加载（适合大文件）</param>
    /// <returns>AudioClip对象</returns>
    public IEnumerator LoadAudioClipFromStreamingAssets(
        string fileName,
        AudioType audioType = AudioType.UNKNOWN,
        bool streamAudio = false)
    {
        // 构建完整路径
        string filePath = System.IO.Path.Combine(Application.streamingAssetsPath, fileName);

        // 处理不同平台的路径格式
        if (Application.platform == RuntimePlatform.Android ||
            Application.platform == RuntimePlatform.IPhonePlayer)
        {
            filePath = "file://" + filePath;
        }

        // 如果未指定音频类型，根据文件扩展名自动判断
        if (audioType == AudioType.UNKNOWN)
        {
            audioType = GetAudioTypeFromFileName(fileName);
        }

        // 使用UnityWebRequest加载音频
        using (UnityWebRequest www = UnityWebRequestMultimedia.GetAudioClip(filePath, audioType))
        {
            // 设置是否流式加载
            ((DownloadHandlerAudioClip)www.downloadHandler).streamAudio = streamAudio;

            // 发送请求
            yield return www.SendWebRequest();

            // 检查错误
            if (www.result == UnityWebRequest.Result.ConnectionError ||
                www.result == UnityWebRequest.Result.ProtocolError)
            {
                Debug.LogError($"加载音频失败: {www.error}\n路径: {filePath}");
                yield return null;
            }
            else
            {
                // 获取AudioClip
                AudioClip clip = DownloadHandlerAudioClip.GetContent(www);

                if (!audioSource)
                {
                    audioSource = GetComponent<AudioSource>();
                }
                if (clip != null)
                {
                    audioSource.clip = clip;
                    audioSource.Play();
                }
            }
        }
    }

    /// <summary>
    /// 根据文件名获取AudioType
    /// </summary>
    private static AudioType GetAudioTypeFromFileName(string fileName)
    {
        string extension = System.IO.Path.GetExtension(fileName).ToLower();

        switch (extension)
        {
            case ".mp3": return AudioType.MPEG;
            case ".ogg": return AudioType.OGGVORBIS;
            case ".wav": return AudioType.WAV;
            case ".aif":
            case ".aiff": return AudioType.AIFF;
            default:
                Debug.LogWarning($"未知的音频格式: {extension}, 将尝试自动检测");
                return AudioType.UNKNOWN;
        }
    }
}
