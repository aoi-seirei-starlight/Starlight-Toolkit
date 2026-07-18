/***********************************
*    Description：将当前系统时间以HH:MM格式显示在TextMeshProUGUI组件上，实时更新
*    Mountpoint：挂载在包含TextMeshProUGUI组件的物体上（自动添加）
*    Date：2022.05
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using UnityEngine;
using TMPro;

[RequireComponent(typeof(TextMeshProUGUI))]
public class TimeDisplayToTMP : MonoBehaviour
{
    private TextMeshProUGUI tmpText; // TMP文本组件引用

    private void Awake()
    {
        // 获取当前游戏对象上的TMP_Text组件
        tmpText = GetComponent<TextMeshProUGUI>();

        // 初始更新一次时间显示
        UpdateTimeDisplay();
    }

    private void Update()
    {
        // 每帧更新时间显示（确保分钟变化时能及时更新）
        UpdateTimeDisplay();
    }

    /// <summary>
    /// 更新时间显示为"00:00"格式
    /// </summary>
    private void UpdateTimeDisplay()
    {
        if (tmpText == null) return;

        // 获取当前系统时间的时和分
        int hour = System.DateTime.Now.Hour;
        int minute = System.DateTime.Now.Minute;

        // 格式化时间字符串（不足两位补0）
        string timeString = $"{hour:D2}:{minute:D2}";

        // 显示到TMP文本中
        tmpText.text = timeString;
    }
}