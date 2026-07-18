/***********************************
*    Description：多设备串口通信示例脚本，展示如何通过SerialPortManager初始化和控制多个串口设备
*    Mountpoint：挂载在任意GameObject上，配置各设备的SerialPortConfig
*    Date：2023.01
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using UnityEngine;
using Dissonance.Integrations;
using System.Threading.Tasks;

public class MultiDeviceSerialDemo : MonoBehaviour
{
    public SerialPortConfig config1;
    public SerialPortConfig config2;
    private async void Start()
    {
        // 1. 初始化设备1
        bool device1Success = await SerialPortManager.Instance.AddDeviceAsync("Device_1", config1);
        if (device1Success)
        {
            Debug.Log("设备1连接成功");
            // 注册设备1的接收回调
            SerialPortManager.Instance.RegisterDeviceReceiveCallback("Device_1", OnDevice1Received);
        }

        // 2. 初始化设备2
        bool device2Success = await SerialPortManager.Instance.AddDeviceAsync("Device_2", config2);
        if (device2Success)
        {
            Debug.Log("设备2连接成功");
            // 注册设备2的接收回调
            SerialPortManager.Instance.RegisterDeviceReceiveCallback("Device_2", OnDevice2Received);
        }

        // 3. 向指定设备发送指令
        if (device1Success)
        {
            await SerialPortManager.Instance.SendTextToDeviceAsync("Device_1", "展厅设备1启动");
        }
        if (device2Success)
        {
            await SerialPortManager.Instance.SendTextToDeviceAsync("Device_2", "展厅设备2启动");
        }

        // 4. 向所有设备广播指令
        await SerialPortManager.Instance.BroadcastTextToAllDevicesAsync("所有设备同步播放");
    }

    // 设备1接收文本回调
    private void OnDevice1Received(string text)
    {
        Debug.Log($"设备1收到：{text}");
        // 处理设备1的返回数据
    }

    // 设备2接收文本回调
    private void OnDevice2Received(string text)
    {
        Debug.Log($"设备2收到：{text}");
        // 处理设备2的返回数据
    }

    // 手动发送指令的示例方法（可绑定到UI按钮）
    public async void SendCommandToDevice1()
    {
        await SerialPortManager.Instance.SendTextToDeviceAsync("Device_1", "设备1执行指令A");
    }
}