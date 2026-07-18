/***********************************
*    Description：多串口管理器（全局单例），管理多个串口设备的连接、数据收发和广播
*    Mountpoint：自动创建单例实例，通过SerialPortManager.Instance调用
*    Date：2023.01
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.IO.Ports;

namespace Dissonance.Integrations
{
    /// <summary>
    /// 多串口管理器（全局单例，管理所有设备）- 修复lock内await问题
    /// </summary>
    public class SerialPortManager : MonoBehaviour
    {
        // 单例实例
        private static SerialPortManager _instance;
        public static SerialPortManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("SerialPortManager");
                    _instance = go.AddComponent<SerialPortManager>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        // 存储所有串口客户端（Key：设备ID，Value：串口客户端）
        private Dictionary<string, SerialPortClient> _clientDict = new Dictionary<string, SerialPortClient>();
        private readonly object _lockObj = new object(); // 线程安全锁

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (_instance != this)
            {
                DestroyImmediate(gameObject);
                return;
            }

            // 打印系统可用串口（调试用）
            try
            {
                string[] ports = SerialPort.GetPortNames();
                Debug.Log($"[串口管理器] 系统可用串口：{string.Join(", ", ports)}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[串口管理器] 获取串口列表失败：{ex.Message}");
            }
        }

        #region 核心API（多设备管理）- 修复lock内await问题
        /// <summary>
        /// 添加并初始化一个设备（串口客户端）
        /// </summary>
        /// <param name="deviceId">设备唯一ID（如"Device_1"）</param>
        /// <param name="config">串口配置</param>
        /// <param name="autoOpen">是否添加后自动打开串口</param>
        public async Task<bool> AddDeviceAsync(string deviceId, SerialPortConfig config, bool autoOpen = true)
        {
            SerialPortClient newClient = null;

            // 第一步：lock内仅做字典写入，不执行await
            lock (_lockObj)
            {
                // 检查设备ID是否已存在
                if (_clientDict.ContainsKey(deviceId))
                {
                    Debug.LogError($"[串口管理器] 设备ID {deviceId} 已存在，无法重复添加");
                    return false;
                }

                // 创建串口客户端并添加到字典
                newClient = new SerialPortClient(deviceId, config);
                _clientDict.Add(deviceId, newClient);
                Debug.Log($"[串口管理器] 设备 {deviceId} 添加成功 | 端口：{config.PortName}");
            }

            // 第二步：释放锁后，执行异步操作（打开串口）
            if (autoOpen && newClient != null)
            {
                return await newClient.OpenPortAsync();
            }
            return true;
        }

        /// <summary>
        /// 向指定设备发送文本
        /// </summary>
        /// <param name="deviceId">设备唯一ID</param>
        /// <param name="text">要发送的文本</param>
        public async Task<bool> SendTextToDeviceAsync(string deviceId, string text)
        {
            SerialPortClient targetClient = null;

            // 第一步：lock内仅做字典读取，不执行await
            lock (_lockObj)
            {
                // 检查设备是否存在
                if (!_clientDict.TryGetValue(deviceId, out targetClient))
                {
                    Debug.LogError($"[串口管理器] 设备ID {deviceId} 不存在，发送失败");
                    return false;
                }
            }

            // 第二步：释放锁后，执行异步发送操作
            if (targetClient != null)
            {
                return await targetClient.SendTextAsync(text);
            }
            return false;
        }

        /// <summary>
        /// 向所有已连接的设备广播文本
        /// </summary>
        /// <param name="text">要广播的文本</param>
        public async Task BroadcastTextToAllDevicesAsync(string text)
        {
            // 第一步：lock内仅复制客户端列表，避免遍历中字典被修改
            List<SerialPortClient> clientList = new List<SerialPortClient>();
            lock (_lockObj)
            {
                clientList.AddRange(_clientDict.Values);
            }

            // 第二步：释放锁后，遍历执行异步发送
            foreach (var client in clientList)
            {
                if (client.IsConnected)
                {
                    await client.SendTextAsync(text);
                }
                else
                {
                    Debug.LogWarning($"[串口管理器] 设备 {client.DeviceId} 未连接，跳过广播");
                }
            }
        }

        /// <summary>
        /// 获取指定设备的连接状态
        /// </summary>
        /// <param name="deviceId">设备唯一ID</param>
        public bool IsDeviceConnected(string deviceId)
        {
            lock (_lockObj)
            {
                if (_clientDict.TryGetValue(deviceId, out var client))
                {
                    return client.IsConnected;
                }
                return false;
            }
        }

        /// <summary>
        /// 移除指定设备（并关闭串口）
        /// </summary>
        /// <param name="deviceId">设备唯一ID</param>
        public async Task RemoveDeviceAsync(string deviceId)
        {
            SerialPortClient targetClient = null;

            // 第一步：lock内仅做字典读取+移除，不执行await
            lock (_lockObj)
            {
                if (_clientDict.TryGetValue(deviceId, out targetClient))
                {
                    _clientDict.Remove(deviceId); // 先从字典移除
                    Debug.Log($"[串口管理器] 设备 {deviceId} 已从字典移除");
                }
                else
                {
                    Debug.LogError($"[串口管理器] 设备ID {deviceId} 不存在，移除失败");
                    return;
                }
            }

            // 第二步：释放锁后，执行异步关闭+释放资源
            if (targetClient != null)
            {
                await targetClient.ClosePortAsync();
                targetClient.Dispose();
                Debug.Log($"[串口管理器] 设备 {deviceId} 串口已关闭并释放资源");
            }
        }

        /// <summary>
        /// 为指定设备注册接收文本回调
        /// </summary>
        /// <param name="deviceId">设备唯一ID</param>
        /// <param name="onReceived">回调方法</param>
        public void RegisterDeviceReceiveCallback(string deviceId, UnityEngine.Events.UnityAction<string> onReceived)
        {
            lock (_lockObj)
            {
                if (_clientDict.TryGetValue(deviceId, out var client))
                {
                    client.OnTextReceived.AddListener(onReceived);
                }
                else
                {
                    Debug.LogError($"[串口管理器] 设备ID {deviceId} 不存在，注册回调失败");
                }
            }
        }
        #endregion

        private void OnDestroy()
        {
            // 程序退出时释放所有设备资源
            lock (_lockObj)
            {
                foreach (var client in _clientDict.Values)
                {
                    client.Dispose();
                }
                _clientDict.Clear();
                _instance = null;
            }
        }
    }
}