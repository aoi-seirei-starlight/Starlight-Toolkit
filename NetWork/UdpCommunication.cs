/***********************************
*    Description：UDP通信管理器，支持数据收发、关键字监听和正则匹配触发事件
*    Mountpoint：挂载在任意GameObject上，配置监听端口和广播地址
*    Date：2022.07
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Events;

public class UdpCommunication : MonoBehaviour
{
    [Header("UDP基础配置")]
    public string[] listenStr;
    public UnityEvent[] onHearEvent;
    public string[] listenRegularStr;
    public StrEvent[] onHearRegularEvent;

    [Header("网络配置")]
    public int listenPort = 8999; // 监听端口
    public int targetSendPort = 8999; // 发送目标端口
    public string fallbackBroadcastIp = "192.168.31.255"; // 备用广播地址

    // 核心网络对象
    private Socket _udpSocket;
    private EndPoint _remoteEndPoint;
    private Thread _receiveThread;
    private volatile bool _isListening = false; // 线程安全的监听标记
    private readonly object _lockObj = new object(); // 线程锁
    private string _latestRecvStr = ""; // 最新接收的字符串（线程安全）

    // 安卓主线程调度队列
    private readonly Queue<Action> _mainThreadActions = new Queue<Action>();

    void Start()
    {
        // Android 14 权限申请
        if (Application.platform == RuntimePlatform.Android)
        {
            RequestAndroid14Permissions();
        }

        // 初始化UDP（自动获取广播地址）
        InitUdpWithDynamicBroadcast();

        // 读取配置文件（如果需要从文件加载配置）
        StartCoroutine(ReadConfigFile());
    }

    void Update()
    {
        // 处理主线程任务（安卓子线程不能直接操作Unity API）
        lock (_mainThreadActions)
        {
            while (_mainThreadActions.Count > 0)
            {
                _mainThreadActions.Dequeue().Invoke();
            }
        }

        // 处理接收到的消息
        ProcessReceivedMessage();
    }

    #region Android 14 权限申请
    /// <summary>
    /// Android 14 权限申请
    /// </summary>
    private void RequestAndroid14Permissions()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        const string permissionWifi = "android.permission.NEARBY_WIFI_DEVICES";
        
        // 检查并申请NEARBY_WIFI_DEVICES权限
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(permissionWifi))
        {
            UnityEngine.Android.Permission.RequestUserPermission(permissionWifi);
        }
#endif
    }
    #endregion

    #region 核心初始化逻辑
    /// <summary>
    /// 初始化UDP并自动获取当前子网广播地址
    /// </summary>
    private void InitUdpWithDynamicBroadcast()
    {
        // 自动获取广播地址
        string broadcastIp = GetCurrentBroadcastAddress();
        Debug.Log($"使用广播地址: {broadcastIp}");

        // 初始化Socket
        InitSocket(broadcastIp, targetSendPort);
    }

    /// <summary>
    /// 初始化UDP Socket（安全版本，带广播模式）
    /// </summary>
    /// <param name="targetIp">目标IP（广播地址）</param>
    /// <param name="targetPort">目标端口</param>
    public void InitSocket(string targetIp, int targetPort)
    {
        // 先清理旧的连接
        SafeQuitSocket();

        try
        {
            // 创建UDP Socket
            _udpSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);

            // 关键：开启广播模式（UDP专属）
            _udpSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast, true);
            // UDP缓冲区优化
            _udpSocket.ReceiveBufferSize = 8192;
            _udpSocket.SendBufferSize = 8192;

            // 设置超时，避免卡死
            _udpSocket.ReceiveTimeout = 1000;
            _udpSocket.SendTimeout = 1000;

            // 绑定监听端口
            IPEndPoint localIpEnd = new IPEndPoint(IPAddress.Any, listenPort);
            _udpSocket.Bind(localIpEnd);
            Debug.Log($"UDP监听端口绑定成功: {listenPort}");

            // 设置远程广播端点
            if (!string.IsNullOrEmpty(targetIp) && targetPort > 0)
            {
                IPAddress targetIpAddr = IPAddress.Parse(targetIp);
                _remoteEndPoint = new IPEndPoint(targetIpAddr, targetPort);
            }

            // 启动接收线程
            _isListening = true;
            _receiveThread = new Thread(SocketReceiveLoop);
            _receiveThread.IsBackground = true; // 后台线程，退出时自动销毁
            _receiveThread.Priority = System.Threading.ThreadPriority.BelowNormal; // 降低线程优先级
            _receiveThread.Start();

            Debug.Log("UDP初始化成功（已开启广播模式）");
        }
        catch (SocketException se)
        {
            Debug.LogError($"UDP初始化失败（Socket错误）: {se.Message} | 错误码: {se.ErrorCode}");
        }
        catch (ArgumentException ae)
        {
            Debug.LogError($"UDP选项设置错误: {ae.Message}（已跳过无效选项）");
        }
        catch (Exception e)
        {
            Debug.LogError($"UDP初始化失败: {e.Message}");
        }
    }
    #endregion

    #region 动态获取广播地址
    /// <summary>
    /// 自动获取当前设备所在子网的广播地址（适配任意网段）
    /// </summary>
    /// <returns>当前子网的广播地址，失败则返回备用地址</returns>
    public string GetCurrentBroadcastAddress()
    {
        try
        {
            // 获取本机所有网络接口
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                // 只处理WiFi/以太网接口，跳过虚拟/禁用接口
                if (ni.OperationalStatus != OperationalStatus.Up ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Ppp)
                {
                    continue;
                }

                // 遍历IP地址信息
                foreach (UnicastIPAddressInformation ipInfo in ni.GetIPProperties().UnicastAddresses)
                {
                    // 只处理IPv4地址
                    if (ipInfo.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }

                    // 跳过回环地址
                    if (IPAddress.IsLoopback(ipInfo.Address))
                    {
                        continue;
                    }

                    // 计算广播地址：(IP | ~子网掩码)
                    IPAddress ip = ipInfo.Address;
                    IPAddress subnetMask = ipInfo.IPv4Mask;

                    if (subnetMask == null) continue;

                    byte[] ipBytes = ip.GetAddressBytes();
                    byte[] maskBytes = subnetMask.GetAddressBytes();
                    byte[] broadcastBytes = new byte[4];

                    for (int i = 0; i < 4; i++)
                    {
                        broadcastBytes[i] = (byte)(ipBytes[i] | ~maskBytes[i]);
                    }

                    string broadcastIp = new IPAddress(broadcastBytes).ToString();
                    Debug.Log($"自动检测到广播地址: {broadcastIp} (网卡: {ni.Name})");
                    return broadcastIp;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"获取广播地址失败: {e.Message}");
        }

        // 失败时返回备用地址
        Debug.LogWarning($"使用备用广播地址: {fallbackBroadcastIp}");
        return fallbackBroadcastIp;
    }
    #endregion

    #region 数据收发逻辑
    /// <summary>
    /// 接收数据循环（子线程）
    /// </summary>
    private void SocketReceiveLoop()
    {
        byte[] recvBuffer = new byte[2048];

        while (_isListening && _udpSocket != null)
        {
            try
            {
                if (_udpSocket.Available > 0)
                {
                    // 接收数据
                    int recvLen = _udpSocket.ReceiveFrom(recvBuffer, ref _remoteEndPoint);
                    if (recvLen > 0)
                    {
                        string recvStr = Encoding.UTF8.GetString(recvBuffer, 0, recvLen);

                        // 线程安全地更新接收字符串
                        lock (_lockObj)
                        {
                            _latestRecvStr = recvStr;
                        }

                        // 在主线程打印日志
                        lock (_mainThreadActions)
                        {
                            _mainThreadActions.Enqueue(() =>
                            {
                                Debug.Log($"从 {_remoteEndPoint} 接收数据: {recvStr}");
                            });
                        }
                    }
                }
                else
                {
                    Thread.Sleep(10); // 短暂休眠，降低CPU占用
                }
            }
            catch (SocketException se)
            {
                // 超时异常忽略（正常现象）
                if (se.ErrorCode != 10060)
                {
                    lock (_mainThreadActions)
                    {
                        _mainThreadActions.Enqueue(() =>
                        {
                            Debug.LogError($"UDP接收错误: {se.Message} | 错误码: {se.ErrorCode}");
                        });
                    }
                }
            }
            catch (ThreadAbortException)
            {
                break; // 线程终止，正常退出
            }
            catch (Exception e)
            {
                lock (_mainThreadActions)
                {
                    _mainThreadActions.Enqueue(() =>
                    {
                        Debug.LogError($"UDP接收异常: {e.Message}");
                    });
                }
                Thread.Sleep(100);
            }
        }
    }

    /// <summary>
    /// 发送广播字符串数据
    /// </summary>
    /// <param name="sendStr">要发送的字符串</param>
    public void SendBroadcast(string sendStr)
    {
        if (string.IsNullOrEmpty(sendStr))
        {
            Debug.LogWarning("发送数据为空");
            return;
        }

        byte[] sendData = Encoding.UTF8.GetBytes(sendStr);
        SendBroadcast(sendData);
    }

    /// <summary>
    /// 发送广播字节数据
    /// </summary>
    /// <param name="sendData">要发送的字节数组</param>
    public void SendBroadcast(byte[] sendData)
    {
        if (_udpSocket == null || _remoteEndPoint == null)
        {
            Debug.LogError("UDP未初始化，无法发送广播数据");
            // 尝试重新初始化
            InitUdpWithDynamicBroadcast();
            return;
        }

        try
        {
            int sendLen = _udpSocket.SendTo(sendData, sendData.Length, SocketFlags.None, _remoteEndPoint);
            Debug.Log($"广播发送成功，长度: {sendLen} 字节 | 目标: {_remoteEndPoint}");
        }
        catch (SocketException se)
        {
            Debug.LogError($"广播发送失败: {se.Message} | 错误码: {se.ErrorCode}");
            // 重新初始化Socket
            InitUdpWithDynamicBroadcast();
        }
        catch (Exception e)
        {
            Debug.LogError($"广播发送异常: {e.Message}");
        }
    }

    /// <summary>
    /// 处理接收到的消息并触发对应事件
    /// </summary>
    private void ProcessReceivedMessage()
    {
        string currentRecvStr = "";

        // 线程安全地读取接收到的字符串
        lock (_lockObj)
        {
            if (!string.IsNullOrEmpty(_latestRecvStr))
            {
                currentRecvStr = _latestRecvStr;
                _latestRecvStr = "";
            }
        }

        if (string.IsNullOrEmpty(currentRecvStr)) return;

        try
        {
            // 精确匹配
            for (int i = 0; i < listenStr.Length; i++)
            {
                if (currentRecvStr == listenStr[i] && onHearEvent != null && i < onHearEvent.Length)
                {
                    onHearEvent[i]?.Invoke();
                    Debug.Log($"触发精确事件: {listenStr[i]}");
                    return;
                }
            }

            // 包含匹配
            for (int j = 0; j < listenRegularStr.Length; j++)
            {
                if (!string.IsNullOrEmpty(listenRegularStr[j]) &&
                    currentRecvStr.Contains(listenRegularStr[j]) &&
                    onHearRegularEvent != null && j < onHearRegularEvent.Length)
                {
                    onHearRegularEvent[j]?.Invoke(currentRecvStr);
                    Debug.Log($"触发包含事件: {listenRegularStr[j]}");
                    return;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"事件触发失败: {e.Message}");
        }

        Debug.Log($"接收到UDP消息: {currentRecvStr}");
    }
    #endregion

    #region 辅助方法
    /// <summary>
    /// 从配置文件读取IP/端口（可选）
    /// </summary>
    private IEnumerator ReadConfigFile()
    {
        string fileUrl = Path.Combine(Application.streamingAssetsPath, "MySQLSer.txt");

        if (Application.platform == RuntimePlatform.Android)
        {
            // 安卓端读取streamingAssets
            using (UnityEngine.Networking.UnityWebRequest www = UnityEngine.Networking.UnityWebRequest.Get(fileUrl))
            {
                yield return www.SendWebRequest();

                if (www.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    string content = www.downloadHandler.text.Trim();
                    if (!string.IsNullOrEmpty(content))
                    {
                        // 可在此解析配置文件内容（如端口/IP）
                        Debug.Log($"从配置文件读取到: {content}");
                    }
                }
                else
                {
                    Debug.LogWarning($"读取配置文件失败: {www.error}（使用默认配置）");
                }
            }
        }
        else
        {
            // 编辑器/PC平台
            if (File.Exists(fileUrl))
            {
                using (StreamReader sr = File.OpenText(fileUrl))
                {
                    string content = sr.ReadToEnd().Trim();
                    if (!string.IsNullOrEmpty(content))
                    {
                        Debug.Log($"从配置文件读取到: {content}");
                    }
                    sr.Close();
                }
            }
            else
            {
                Debug.LogWarning($"配置文件不存在: {fileUrl}（使用默认配置）");
            }
        }
    }

    /// <summary>
    /// 安全的Socket退出方法
    /// </summary>
    private void SafeQuitSocket()
    {
        _isListening = false;

        // 关闭接收线程
        if (_receiveThread != null && _receiveThread.IsAlive)
        {
            try
            {
                if (!_receiveThread.Join(2000))
                {
                    _receiveThread.Interrupt();
                }
            }
            catch { }
            _receiveThread = null;
        }

        // 关闭Socket
        if (_udpSocket != null)
        {
            try
            {
                _udpSocket.Shutdown(SocketShutdown.Both);
            }
            catch { }
            try
            {
                _udpSocket.Close();
            }
            catch { }
            _udpSocket = null;
        }

        Debug.Log("UDP连接已安全关闭");
    }
    #endregion

    #region 生命周期管理
    void OnApplicationQuit()
    {
        SafeQuitSocket();
    }

    void OnDestroy()
    {
        SafeQuitSocket();
    }

    /// <summary>
    /// 外部调用的退出方法
    /// </summary>
    public void CloseUdp()
    {
        SafeQuitSocket();
    }

    /// <summary>
    /// 测试方法（可在Inspector绑定按钮）
    /// </summary>
    [ContextMenu("发送测试广播")]
    public void SendTestBroadcast()
    {
        SendBroadcast($"测试广播 {DateTime.Now:HH:mm:ss} | 设备: {SystemInfo.deviceName}");
    }
    #endregion
}