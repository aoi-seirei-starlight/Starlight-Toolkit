/***********************************
*    Description：TCP通信管理器，支持多客户端连接、数据收发、心跳检测和断线重连
*    Mountpoint：挂载在任意GameObject上，配置监听端口等参数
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
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 连接信息实体类 - 存储设备名、IP、端口、Socket等关键信息
/// </summary>
public class ClientConnectionInfo
{
    /// <summary>
    /// 客户端设备名
    /// </summary>
    public string DeviceName { get; set; }

    /// <summary>
    /// 客户端IP地址
    /// </summary>
    public string IpAddress { get; set; }

    /// <summary>
    /// 客户端端口号
    /// </summary>
    public int Port { get; set; }

    /// <summary>
    /// 客户端Socket连接对象
    /// </summary>
    public Socket ClientSocket { get; set; }

    /// <summary>
    /// 连接建立时间
    /// </summary>
    public DateTime ConnectTime { get; set; }

    /// <summary>
    /// 最后一次发送内容
    /// </summary>
    public string LastSendMsg { get; set; }

    /// <summary>
    /// 最后一次发送内容时间
    /// </summary>
    public DateTime LastSendTime { get; set; }

    /// <summary>
    /// 最后一次已反馈收到
    /// </summary>
    public bool LastCommunicationReceived { get; set; }
}

/// <summary>
/// 带字符串参数的Unity事件
/// </summary>
[Serializable]
public class StrEvent : UnityEvent<string>
{
}

/// <summary>
/// TCP通信管理器
/// 核心功能：
/// 1. 服务端/客户端模式切换
/// 2. 设备名管理与重复设备名自动替换
/// 3. 简化的问好消息交互（冒号分割格式）
/// 4. 客户端连接状态检测（定时+即时）
/// 5. 线程安全的TCP数据收发
/// 6. 修复Socket已释放访问报错问题
/// </summary>
public class TcpCommunication : MonoBehaviour
{
    [Header("TCP网络配置")]
    [Tooltip("是否从配置文件读取网络参数（IP/端口/最大客户端数/角色）")]
    public bool getSettingsInFile = true;
    [Tooltip("角色标识：平板设为true（服务端），PICO设为false（客户端）")]
    public bool isServer = false;
    [Tooltip("服务端IP地址（平板IP）")]
    public string serverIp = "192.168.31.100";
    [Tooltip("TCP通信端口号")]
    public int serverPort = 8999;
    [Tooltip("服务端允许的最大客户端连接数（适配20台PICO）")]
    public int maxClientCount = 20;

    [Header("服务端客户端检测配置")]
    [Tooltip("服务端定时检测客户端连接状态的间隔（单位：秒）")]
    public float serverClientCheckInterval = 3f;
    [Tooltip("是否启用即时检测：发送/接收数据时立即校验客户端连接状态")]
    public bool enableImmediateCheck = true;
    [Tooltip("服务端发送数据的超时时间（单位：毫秒）")]
    public int serverSendTimeout = 1000;

    [Header("设备名配置")]
    [Tooltip("客户端设备名（开放给外部脚本通过SetDeviceName方法设置）")]
    [SerializeField]
    private string _deviceName = "";
    [Tooltip("问好消息前缀（固定为HelloServer,From:，无需修改）")]
    public string helloPrefix = "HelloServer,From:";
    [Tooltip("重复设备名处理策略：true=断开旧连接保留新连接（默认），false=断开新连接保留旧连接")]
    public bool replaceOldConnection = true;

    [Header("收到消息反馈配置")]
    public string receivedPrefix = "HelloServer,Received:";

    [Header("消息匹配配置")]
    [Tooltip("精确匹配的消息列表（接收到完全一致的消息时触发对应事件）")]
    public string[] listenStr;
    [Tooltip("精确匹配消息对应的触发事件")]
    public UnityEvent[] onHearEvent;
    [Tooltip("包含匹配的消息列表（接收到包含该字符串的消息时触发对应事件）")]
    public string[] listenRegularStr;
    [Tooltip("包含匹配消息对应的触发事件（带消息参数）")]
    public StrEvent[] onHearRegularEvent;

    [Header("UI状态显示配置")]
    [Tooltip("连接状态提示面板根对象（控制显示/隐藏）")]
    public GameObject connectionStatusPromptObj;
    [Tooltip("连接状态提示文本（显示当前连接信息、设备名等）")]
    public TMP_Text connectionStatusPromptText;

    // 核心网络对象
    /// <summary>
    /// 服务端监听Socket
    /// </summary>
    private Socket _tcpServerSocket;

    /// <summary>
    /// 客户端连接Socket
    /// </summary>
    private Socket _tcpClientSocket;

    /// <summary>
    /// 服务端维护的已连接客户端Socket列表
    /// </summary>
    private List<Socket> _connectedClients = new List<Socket>();

    /// <summary>
    /// 设备名-连接信息映射字典（快速通过设备名查找连接）
    /// </summary>
    private Dictionary<string, ClientConnectionInfo> _clientConnDict = new Dictionary<string, ClientConnectionInfo>();

    /// <summary>
    /// Socket-连接信息映射字典（快速通过Socket查找连接）
    /// </summary>
    private Dictionary<Socket, ClientConnectionInfo> _socketConnDict = new Dictionary<Socket, ClientConnectionInfo>();

    /// <summary>
    /// 服务端接收客户端连接的线程
    /// </summary>
    private Thread _acceptThread;

    /// <summary>
    /// 客户端连接服务端并接收数据的线程
    /// </summary>
    private Thread _receiveThread;

    /// <summary>
    /// 线程安全标记：是否正在监听/连接
    /// </summary>
    private volatile bool _isListening = false;

    /// <summary>
    /// 通用锁对象（用于保护共享数据读写）
    /// </summary>
    private readonly object _lockObj = new object();

    /// <summary>
    /// 客户端列表锁对象（用于保护_connectedClients等集合操作）
    /// </summary>
    private readonly object _clientListLock = new object();

    /// <summary>
    /// 最新接收到的消息字符串
    /// </summary>
    private string _latestRecvStr = "";

    // 连接状态标记
    /// <summary>
    /// 连接状态标记：true=已连接，false=未连接
    /// </summary>
    [SerializeField] private bool _isConnected = false;

    /// <summary>
    /// 本机IP地址（IPv4）
    /// </summary>
    private string _localIp;

    /// <summary>
    /// 安卓主线程调度队列（用于在主线程执行UI操作）
    /// </summary>
    private readonly Queue<Action> _mainThreadActions = new Queue<Action>();

    public bool IsConnected { get => _isConnected; }
    public Dictionary<string, ClientConnectionInfo> ClientConnDict { get => _clientConnDict; }

    #region 外部接口 - 设备名设置
    /// <summary>
    /// 设置客户端设备名（供外部脚本调用）
    /// </summary>
    /// <param name="deviceName">设备名（不能为空）</param>
    public void SetDeviceName(string deviceName)
    {
        if (!string.IsNullOrEmpty(deviceName))
        {
            _deviceName = deviceName;
            Debug.Log($"设备名已设置为：{_deviceName}");

            // 如果已连接，立即发送问好信息（增加Socket有效性校验）
            if (_isConnected && !isServer && _tcpClientSocket != null && !IsSocketDisposed(_tcpClientSocket))
            {
                SendHelloMessage();
            }
        }
        else
        {
            Debug.LogWarning("设备名不能为空！");
        }
    }

    /// <summary>
    /// 获取当前客户端设备名
    /// </summary>
    /// <returns>当前设置的设备名（未设置则返回空字符串）</returns>
    public string GetDeviceName()
    {
        return _deviceName;
    }
    #endregion

    /// <summary>
    /// Unity生命周期：Start（初始化）
    /// </summary>
    void Start()
    {
        // 初始化UI状态
        InitStatusUI();
        // 获取本机IP
        _localIp = GetLocalIpAddress();

        // Android 14 权限申请
        if (Application.platform == RuntimePlatform.Android)
        {
            RequestAndroid14Permissions();
        }

        // 读取配置文件（异步）
        StartCoroutine(TryReadConfigFile((state) =>
        {
            UpdateStatusUI();
            // 初始化TCP通信
            InitTcpCommunication();
        }));

        // 服务端启动定时检测协程
        if (isServer)
        {
            StartCoroutine(ServerCheckClientsCoroutine());
        }
    }

    /// <summary>
    /// Unity生命周期：Update（每帧更新）
    /// </summary>
    void Update()
    {
        // 处理主线程任务队列（UI操作必须在主线程执行）
        lock (_mainThreadActions)
        {
            while (_mainThreadActions.Count > 0)
            {
                _mainThreadActions.Dequeue().Invoke();
            }
        }

        // 处理接收到的消息
        ProcessReceivedMessage();
        // 更新UI状态
        UpdateStatusUI();

        // 客户端主动检测连接状态
        if (!isServer && _tcpClientSocket != null)
        {
            CheckClientSocketAlive();
        }
    }

    #region 问好信息处理
    /// <summary>
    /// 发送问好信息（客户端专用，增加Socket有效性校验）
    /// 格式：helloPrefix + 设备名（如 HelloServer,From:PICO_001）
    /// </summary>
    private void SendHelloMessage()
    {
        // 设备名未设置则不发送
        if (string.IsNullOrEmpty(_deviceName))
        {
            Debug.LogWarning("设备名未设置，不发送问好信息！");
            return;
        }

        // 未连接则不发送
        if (!_isConnected)
        {
            Debug.LogWarning("未连接到服务端，不发送问好信息！");
            return;
        }

        // 关键修复：校验Socket是否已释放/为空
        if (_tcpClientSocket == null || IsSocketDisposed(_tcpClientSocket))
        {
            Debug.LogWarning("Socket已释放/为空，不发送问好信息！");
            return;
        }

        // 构建问好消息
        string helloMsg = $"{helloPrefix}{_deviceName}";
        try
        {
            byte[] sendData = Encoding.UTF8.GetBytes(helloMsg);
            _tcpClientSocket.Send(sendData);
            Debug.Log($"已发送问好信息：{helloMsg}");
        }
        catch (ObjectDisposedException ode)
        {
            Debug.LogError($"发送问好信息失败：Socket已释放 | {ode.Message}");
            UpdateConnectionStatus(false, "Socket已释放，断开连接");
            CloseClientSocket();
        }
        catch (Exception e)
        {
            Debug.LogError($"发送问好信息失败：{e.Message}");
        }
    }

    /// <summary>
    /// 服务端处理客户端问好信息
    /// 解析规则：按冒号分割，冒号后为设备名（仅分割1次，兼容设备名含冒号）
    /// </summary>
    /// <param name="recvMsg">客户端发送的消息</param>
    /// <param name="clientSocket">发送消息的客户端Socket</param>
    private void HandleClientHelloMessage(string recvMsg, Socket clientSocket)
    {
        // 关键修复：校验Socket是否已释放/为空
        if (clientSocket == null || IsSocketDisposed(clientSocket))
        {
            Debug.LogWarning("客户端Socket已释放，跳过问好消息处理！");
            return;
        }

        // 不是问好消息则直接返回
        if (!recvMsg.StartsWith(helloPrefix))
        {
            return;
        }

        // 按冒号分割（仅分割1次）
        string[] parts = recvMsg.Split(new[] { ':' }, 2);
        if (parts.Length < 2 || string.IsNullOrEmpty(parts[1]))
        {
            Debug.LogWarning($"无效的问好格式：{recvMsg}，格式要求：{helloPrefix}设备名");
            return;
        }
        // 提取设备名（去除首尾空格）
        string deviceName = parts[1].Trim();

        // 关键修复：安全获取RemoteEndPoint（避免已释放Socket访问）
        string clientIp = "未知IP";
        int clientPort = 0;
        try
        {
            IPEndPoint clientIpEnd = clientSocket.RemoteEndPoint as IPEndPoint;
            if (clientIpEnd != null)
            {
                clientIp = clientIpEnd.Address.ToString();
                clientPort = clientIpEnd.Port;
            }
        }
        catch (ObjectDisposedException)
        {
            Debug.LogWarning("客户端Socket已释放，无法获取IP和端口！");
            return;
        }
        catch (Exception e)
        {
            Debug.LogError($"获取客户端IP端口失败：{e.Message}");
            return;
        }

        // 线程安全处理重复设备名
        lock (_clientListLock)
        {
            if (_clientConnDict.ContainsKey(deviceName))
            {
                Debug.LogWarning($"检测到重复设备名：{deviceName}（IP：{clientIp}:{clientPort}）");
                ClientConnectionInfo oldConnInfo = _clientConnDict[deviceName];

                // 校验旧连接Socket有效性
                bool isOldConnAlive = oldConnInfo?.ClientSocket != null && !IsSocketDisposed(oldConnInfo.ClientSocket) && IsSocketAliveEnhanced(oldConnInfo.ClientSocket);

                if (isOldConnAlive)
                {
                    if (replaceOldConnection)
                    {
                        // 策略1：断开旧连接，保留新连接（默认）
                        Debug.Log($"断开旧连接：{deviceName}（{oldConnInfo.IpAddress}:{oldConnInfo.Port}）");
                        CloseClientSocket(oldConnInfo.ClientSocket);
                        RemoveClientConnectionInfo(oldConnInfo.ClientSocket);
                        AddClientConnectionInfo(deviceName, clientIp, clientPort, clientSocket);
                    }
                    else
                    {
                        // 策略2：断开新连接，保留旧连接
                        Debug.Log($"断开新连接：{deviceName}（{clientIp}:{clientPort}）");
                        CloseClientSocket(clientSocket);
                    }
                }
                else
                {
                    // 旧连接已失效，替换为新连接
                    Debug.Log($"旧连接已失效，替换为新连接：{deviceName}");
                    if (oldConnInfo?.ClientSocket != null)
                    {
                        RemoveClientConnectionInfo(oldConnInfo.ClientSocket);
                    }
                    AddClientConnectionInfo(deviceName, clientIp, clientPort, clientSocket);
                }
            }
            else
            {
                // 设备名未重复，添加新连接
                AddClientConnectionInfo(deviceName, clientIp, clientPort, clientSocket);
                Debug.Log($"新设备连接：{deviceName}（{clientIp}:{clientPort}）");
            }
        }
    }
    #endregion

    #region 收到消息反馈
    /// <summary>
    /// 客户端发送反馈信息（客户端专用）
    /// </summary>
    /// <param name="msg">原信息</param>
    private void SendReceivedMessage(string msg)
    {
        // 未连接则不发送
        if (!_isConnected)
        {
            Debug.LogWarning("未连接到服务端，不发送反馈信息！");
            return;
        }

        // 关键修复：校验Socket是否已释放/为空
        if (_tcpClientSocket == null || IsSocketDisposed(_tcpClientSocket))
        {
            Debug.LogWarning("Socket已释放/为空，不发送反馈信息！");
            return;
        }

        // 构建问好消息
        string receivedMsg = $"{receivedPrefix}{msg}";
        try
        {
            byte[] sendData = Encoding.UTF8.GetBytes(receivedMsg);
            _tcpClientSocket.Send(sendData);
            Debug.Log($"已发送反馈信息：{receivedMsg}");
        }
        catch (ObjectDisposedException ode)
        {
            Debug.LogError($"发送反馈信息失败：Socket已释放 | {ode.Message}");
            UpdateConnectionStatus(false, "Socket已释放，断开连接");
            CloseClientSocket();
        }
        catch (Exception e)
        {
            Debug.LogError($"发送反馈信息失败：{e.Message}");
        }
    }
    /// <summary>
    /// 服务端处理客户端反馈信息
    /// 解析规则：按冒号分割，冒号后为反馈信息（仅分割1次，兼容反馈信息含冒号）
    /// </summary>
    /// <param name="recvMsg">客户端发送的消息</param>
    /// <param name="clientSocket">发送消息的客户端Socket</param>
    private void HandleClientReceivedMessage(string recvMsg, Socket clientSocket)
    {
        // 校验Socket是否已释放/为空
        if (clientSocket == null || IsSocketDisposed(clientSocket))
        {
            Debug.LogWarning("客户端Socket已释放，跳过问好消息处理！");
            return;
        }

        // 不是反馈信息则直接返回
        if (!recvMsg.StartsWith(receivedPrefix))
        {
            return;
        }

        // 按冒号分割（仅分割1次）
        string[] parts = recvMsg.Split(new[] { ':' }, 2);
        if (parts.Length < 2 || string.IsNullOrEmpty(parts[1]))
        {
            Debug.LogWarning($"无效的反馈格式：{recvMsg}，格式要求：{receivedPrefix}设备名");
            return;
        }
        // 提取反馈信息（去除首尾空格）
        string receivedMsg = parts[1].Trim();

        if (_socketConnDict.TryGetValue(clientSocket, out ClientConnectionInfo connInfo))
        {
            if (receivedMsg == connInfo.LastSendMsg)
            {
                connInfo.LastCommunicationReceived = true;

                _clientConnDict[connInfo.DeviceName] = connInfo;
                _socketConnDict[clientSocket] = connInfo;
                Debug.Log($"收到设备：{connInfo.DeviceName}，的反馈消息并匹配成功{receivedMsg}");
            }
            else
            {
                Debug.LogWarning($"处理反馈信息不匹配：\n{receivedMsg}\n{connInfo.LastSendMsg}");
            }
        }
        else
        {
            Debug.LogWarning("处理反馈信息不成功");
        }

    }
    #endregion

    #region 连接信息管理
    /// <summary>
    /// 添加客户端连接信息到映射字典
    /// </summary>
    /// <param name="deviceName">设备名</param>
    /// <param name="ip">IP地址</param>
    /// <param name="port">端口号</param>
    /// <param name="socket">Socket对象</param>
    private void AddClientConnectionInfo(string deviceName, string ip, int port, Socket socket)
    {
        // 关键修复：校验Socket有效性
        if (socket == null || IsSocketDisposed(socket))
        {
            Debug.LogWarning("Socket已释放/为空，无法添加连接信息！");
            return;
        }

        ClientConnectionInfo connInfo = new ClientConnectionInfo
        {
            DeviceName = deviceName,
            IpAddress = ip,
            Port = port,
            ClientSocket = socket,
            ConnectTime = DateTime.Now,
            LastSendMsg = "",
            LastCommunicationReceived = true
        };

        // 更新映射字典
        _clientConnDict[deviceName] = connInfo;
        _socketConnDict[socket] = connInfo;

        // 添加到客户端列表
        if (!_connectedClients.Contains(socket))
        {
            _connectedClients.Add(socket);
        }
    }

    /// <summary>
    /// 从映射字典移除客户端连接信息
    /// </summary>
    /// <param name="socket">要移除的客户端Socket</param>
    private void RemoveClientConnectionInfo(Socket socket)
    {
        lock (_clientListLock)
        {
            if (socket == null)
            {
                Debug.LogWarning("Socket为空，无法移除连接信息！");
                return;
            }
            if(_socketConnDict.TryGetValue(socket, out ClientConnectionInfo connInfo))
            {
                // 从设备名字典移除
                if (_clientConnDict.ContainsKey(connInfo.DeviceName))
                {
                    _clientConnDict.Remove(connInfo.DeviceName);
                }
                // 从Socket字典移除
                if (_socketConnDict.ContainsKey(socket))
                {
                    _socketConnDict.Remove(socket);
                }
                Debug.Log($"已移除连接信息：{connInfo.DeviceName}（{connInfo.IpAddress}:{connInfo.Port}）");
            }
            // 从客户端列表移除
            if (_connectedClients.Contains(socket))
            {
                _connectedClients.Remove(socket);
            }
        }
    }
    #endregion

    #region Socket存活检测
    /// <summary>
    /// 检测Socket是否已被释放（核心修复：解决ObjectDisposedException）
    /// </summary>
    /// <param name="socket">要检测的Socket</param>
    /// <returns>true=已释放，false=未释放</returns>
    private bool IsSocketDisposed(Socket socket)
    {
        if (socket == null) return true;

        try
        {
            // 尝试访问Socket的属性，若抛出ObjectDisposedException则表示已释放
            var temp = socket.Handle;
            return false;
        }
        catch (ObjectDisposedException)
        {
            return true;
        }
        catch
        {
            return true;
        }
    }

    /// <summary>
    /// 增强版Socket存活检测（包含发送空包验证，增加已释放校验）
    /// </summary>
    /// <param name="socket">要检测的Socket</param>
    /// <returns>true=存活，false=已断开/已释放</returns>
    private bool IsSocketAliveEnhanced(Socket socket)
    {
        // 先检测是否已释放
        if (socket == null || IsSocketDisposed(socket) || !_isListening) return false;

        try
        {
            // 基础存活检测
            bool isBasicAlive = !(socket.Poll(1000, SelectMode.SelectRead) && socket.Available == 0) && socket.Connected;
            if (!isBasicAlive) return false;

            // 发送空包验证（部分系统需要此步骤才能检测到断开）
            socket.Send(new byte[0], 0, SocketFlags.None);
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
        catch (SocketException)
        {
            return false;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 基础版Socket存活检测（仅通过状态判断，增加已释放校验）
    /// </summary>
    /// <param name="socket">要检测的Socket</param>
    /// <returns>true=存活，false=已断开/已释放</returns>
    private bool IsSocketAlive(Socket socket)
    {
        // 先检测是否已释放
        if (socket == null || IsSocketDisposed(socket)) return false;

        try
        {
            return !(socket.Poll(1000, SelectMode.SelectRead) && socket.Available == 0) && socket.Connected;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 客户端主动检测自身连接状态（断线重连，增加已释放校验）
    /// </summary>
    private void CheckClientSocketAlive()
    {
        // 关键修复：先检测Socket是否已释放
        if (_tcpClientSocket != null && IsSocketDisposed(_tcpClientSocket))
        {
            UpdateConnectionStatus(false, "客户端检测到Socket已释放，尝试重连...");
            CloseClientSocket();

            // 重新初始化TCP连接
            if (_isListening)
            {
                InitTcpCommunication();
            }
            return;
        }

        if (_isConnected && !IsSocketAlive(_tcpClientSocket))
        {
            UpdateConnectionStatus(false, "客户端检测到Socket已断开，尝试重连...");
            CloseClientSocket();

            // 重新初始化TCP连接
            if (_isListening)
            {
                InitTcpCommunication();
            }
        }
    }

    /// <summary>
    /// 服务端即时检测单个客户端连接状态（增加已释放校验）
    /// </summary>
    /// <param name="clientSocket">要检测的客户端Socket</param>
    /// <returns>true=存活，false=已断开/已释放（并清理连接）</returns>
    private bool ImmediateCheckClient(Socket clientSocket)
    {
        if (!enableImmediateCheck || clientSocket == null || IsSocketDisposed(clientSocket) || !_isListening) return false;

        string clientAddress = "未知客户端";
        // 安全获取客户端地址
        try
        {
            clientAddress = clientSocket.RemoteEndPoint?.ToString() ?? "未知客户端";
        }
        catch (ObjectDisposedException)
        {
            Debug.LogWarning($"[即时检测] 客户端Socket已释放，立即清理");
            RemoveClientConnectionInfo(clientSocket);
            CloseClientSocket(clientSocket);
            return false;
        }

        if (!IsSocketAliveEnhanced(clientSocket))
        {
            // 主线程打印日志
            lock (_mainThreadActions)
            {
                _mainThreadActions.Enqueue(() =>
                {
                    Debug.Log($"[即时检测] 服务端检测到客户端 {clientAddress} 已断开连接，立即清理");
                });
            }

            // 清理连接信息
            RemoveClientConnectionInfo(clientSocket);
            CloseClientSocket(clientSocket);
            return false;
        }
        return true;
    }
    #endregion

    #region 服务端定时检测
    /// <summary>
    /// 服务端定时检测客户端连接状态的协程（核心修复：避免访问已释放Socket）
    /// </summary>
    /// <returns>IEnumerator（协程返回值）</returns>
    private IEnumerator ServerCheckClientsCoroutine()
    {
        // 等待服务端启动完成
        yield return new WaitUntil(() => _isListening && isServer);

        // 循环检测（间隔serverClientCheckInterval秒）
        while (_isListening && isServer)
        {
            yield return new WaitForSeconds(serverClientCheckInterval);
            CheckAndCleanInvalidClients();
        }
    }

    /// <summary>
    /// 检测并清理无效客户端连接（服务端专用，核心修复：安全访问RemoteEndPoint）
    /// </summary>
    private void CheckAndCleanInvalidClients()
    {
        // 复制客户端列表（避免遍历中修改）
        Socket[] clientsCopy;
        lock (_clientListLock)
        {
            clientsCopy = _connectedClients.ToArray();
        }

        // 遍历检测每个客户端
        foreach (Socket clientSocket in clientsCopy)
        {
            if (!_isListening) break;

            // 关键修复：先检测Socket是否为空/已释放
            if (clientSocket == null || IsSocketDisposed(clientSocket))
            {
                Debug.LogWarning("检测到空/已释放的客户端Socket，立即清理");
                RemoveClientConnectionInfo(clientSocket);
                CloseClientSocket(clientSocket);
                continue;
            }

            // 安全获取客户端地址（核心修复：捕获ObjectDisposedException）
            string clientAddress = "未知客户端";
            try
            {
                clientAddress = clientSocket.RemoteEndPoint?.ToString() ?? "未知客户端";
            }
            catch (ObjectDisposedException)
            {
                Debug.LogWarning($"[定时检测] 客户端Socket已释放，立即清理：{clientAddress}");
                RemoveClientConnectionInfo(clientSocket);
                CloseClientSocket(clientSocket);
                continue;
            }
            catch (Exception e)
            {
                Debug.LogError($"[定时检测] 获取客户端地址失败：{e.Message}");
                RemoveClientConnectionInfo(clientSocket);
                CloseClientSocket(clientSocket);
                continue;
            }

            if (!IsSocketAliveEnhanced(clientSocket))
            {
                // 主线程打印日志
                lock (_mainThreadActions)
                {
                    _mainThreadActions.Enqueue(() =>
                    {
                        Debug.Log($"[定时检测] 服务端检测到客户端 {clientAddress} 已断开连接，清理无效连接");
                    });
                }

                // 清理连接信息
                RemoveClientConnectionInfo(clientSocket);
                CloseClientSocket(clientSocket);
            }
        }

        // 主线程打印当前在线数
        lock (_mainThreadActions)
        {
            _mainThreadActions.Enqueue(() =>
            {
                int clientCount = 0;
                lock (_clientListLock)
                {
                    clientCount = _connectedClients.Count;
                }
                Debug.Log($"服务端当前在线客户端数: {clientCount}");
            });
        }
    }
    #endregion

    #region UI相关
    /// <summary>
    /// 初始化连接状态提示UI
    /// </summary>
    private void InitStatusUI()
    {
        if (connectionStatusPromptObj == null && connectionStatusPromptText == null)
        {
            Debug.LogWarning("未绑定连接状态提示UI组件，跳过状态显示功能");
            return;
        }

        if (connectionStatusPromptObj != null)
        {
            connectionStatusPromptObj.SetActive(true);
        }
        if (connectionStatusPromptText != null)
        {
            UpdateStatusText("初始化中...");
        }

    }

    /// <summary>
    /// 更新连接状态提示UI
    /// </summary>
    private void UpdateStatusUI()
    {
        if (connectionStatusPromptObj == null && connectionStatusPromptText == null)
            return;


        if (connectionStatusPromptObj != null)
        {
            // 未连接时显示详细状态，已连接时隐藏面板
            connectionStatusPromptObj.SetActive(!_isConnected);
        }
        if (connectionStatusPromptText != null)
        {
            if (isServer)
            {
                // 服务端已连接：显示在线数等信息
                int clientCount = 0;
                lock (_clientListLock)
                {
                    clientCount = _connectedClients.Count;
                }
                UpdateStatusText(BuildStatusInfoText() + $"\n服务端已启动 | 在线客户端数: {clientCount} | 检测间隔: {serverClientCheckInterval}s | 即时检测: {enableImmediateCheck}");
            }
            else
            {
                // 客户端已连接：显示连接信息和设备名
                UpdateStatusText(BuildStatusInfoText());
            }
        }
    }

    /// <summary>
    /// 构建详细的状态信息文本（未连接时显示）
    /// </summary>
    /// <returns>格式化的状态文本</returns>
    private string BuildStatusInfoText()
    {
        StringBuilder sb = new StringBuilder();

        sb.AppendLine("=== 程序版本 ===");
        sb.AppendLine(Application.version);
        sb.AppendLine("=== 连接状态 ===");
        sb.AppendLine(_isListening ? "初始化中，尝试连接..." : "未初始化");
        sb.AppendLine();
        sb.AppendLine("=== 本机信息 ===");
        sb.AppendLine($"本机IP: {_localIp}");
        sb.AppendLine($"角色: {(isServer ? "服务端" : "客户端")}");
        if (!string.IsNullOrEmpty(_deviceName))
        {
            sb.AppendLine($"设备名: {_deviceName}");
        }
        sb.AppendLine();
        sb.AppendLine($"从配置文件读取: {getSettingsInFile}");
        sb.AppendLine("=== 配置信息 ===");
        sb.AppendLine($"服务端IP: {serverIp}");
        sb.AppendLine($"服务端端口: {serverPort}");
        sb.AppendLine($"最大客户端数: {maxClientCount}");

        if (isServer)
        {
            sb.AppendLine($"定时检测间隔: {serverClientCheckInterval}s");
            sb.AppendLine($"启用即时检测: {enableImmediateCheck}");
            sb.AppendLine($"发送超时时间: {serverSendTimeout}ms");
        }

        return sb.ToString();
    }

    /// <summary>
    /// 更新状态提示文本内容
    /// </summary>
    /// <param name="text">要显示的文本</param>
    private void UpdateStatusText(string text)
    {
        if (connectionStatusPromptText != null)
        {
            connectionStatusPromptText.text = text;
        }
    }

    /// <summary>
    /// 更新连接状态（线程安全）
    /// </summary>
    /// <param name="connected">新的连接状态</param>
    /// <param name="message">状态变更提示消息（可选）</param>
    private void UpdateConnectionStatus(bool connected, string message = "")
    {
        _isConnected = connected;

        // 主线程执行UI更新和日志打印
        lock (_mainThreadActions)
        {
            _mainThreadActions.Enqueue(() =>
            {
                if (!string.IsNullOrEmpty(message))
                {
                    Debug.Log(message);
                }
                UpdateStatusUI();

                // 客户端连接成功后，若设备名已设置则发送问好信息（增加Socket校验）
                if (connected && !isServer && !string.IsNullOrEmpty(_deviceName) && _tcpClientSocket != null && !IsSocketDisposed(_tcpClientSocket))
                {
                    SendHelloMessage();
                }
            });
        }
    }
    #endregion

    #region TCP核心初始化
    /// <summary>
    /// 初始化TCP通信（根据isServer切换服务端/客户端模式）
    /// </summary>
    private void InitTcpCommunication()
    {
        // 先关闭已有连接
        SafeQuitSocket();

        try
        {
            if (isServer)
            {
                // 初始化服务端
                InitTcpServer();
            }
            else
            {
                // 初始化客户端
                InitTcpClient();
            }
        }
        catch (SocketException se)
        {
            Debug.LogError($"TCP初始化失败（Socket错误）: {se.Message} | 错误码: {se.ErrorCode}");
            UpdateConnectionStatus(false, $"初始化失败: {se.Message}");
        }
        catch (Exception e)
        {
            Debug.LogError($"TCP初始化失败: {e.Message}");
            UpdateConnectionStatus(false, $"初始化失败: {e.Message}");
        }
    }

    /// <summary>
    /// 初始化TCP服务端
    /// </summary>
    private void InitTcpServer()
    {
        // 创建服务端Socket
        _tcpServerSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        // 设置Socket缓冲区和超时
        _tcpServerSocket.ReceiveBufferSize = 8192;
        _tcpServerSocket.SendBufferSize = 8192;
        _tcpServerSocket.ReceiveTimeout = 1000;
        _tcpServerSocket.SendTimeout = serverSendTimeout;

        // 绑定IP和端口
        IPEndPoint localIpEnd = new IPEndPoint(IPAddress.Any, serverPort);
        _tcpServerSocket.Bind(localIpEnd);
        // 开始监听（最大连接数maxClientCount）
        _tcpServerSocket.Listen(maxClientCount);

        // 更新连接状态
        UpdateConnectionStatus(true, $"TCP服务端启动成功，监听端口: {serverPort}，最大客户端数: {maxClientCount}");

        // 标记为监听状态
        _isListening = true;
        // 启动接收客户端连接的线程
        _acceptThread = new Thread(AcceptClientLoop);
        _acceptThread.IsBackground = true;
        _acceptThread.Priority = System.Threading.ThreadPriority.BelowNormal;
        _acceptThread.Start();
    }

    /// <summary>
    /// 初始化TCP客户端
    /// </summary>
    private void InitTcpClient()
    {
        // 更新连接状态
        UpdateConnectionStatus(false, "开始尝试连接服务端...");

        // 创建客户端Socket
        _tcpClientSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        // 设置Socket缓冲区和超时
        _tcpClientSocket.ReceiveBufferSize = 8192;
        _tcpClientSocket.SendBufferSize = 8192;
        _tcpClientSocket.ReceiveTimeout = 1000;
        _tcpClientSocket.SendTimeout = 1000;

        // 标记为监听状态
        _isListening = true;
        // 启动连接服务端并接收数据的线程
        _receiveThread = new Thread(ConnectAndReceiveLoop);
        _receiveThread.IsBackground = true;
        _receiveThread.Priority = System.Threading.ThreadPriority.BelowNormal;
        _receiveThread.Start();
    }
    #endregion

    #region TCP连接管理
    /// <summary>
    /// 服务端接收客户端连接的循环（后台线程）
    /// </summary>
    private void AcceptClientLoop()
    {
        // 设置为非阻塞模式
        if (_tcpServerSocket == null || IsSocketDisposed(_tcpServerSocket))
        {
            Debug.LogWarning("服务端Socket已释放，退出接收循环！");
            return;
        }

        _tcpServerSocket.Blocking = false;

        // 循环接收连接
        while (_isListening && _tcpServerSocket != null && !IsSocketDisposed(_tcpServerSocket))
        {
            try
            {
                Socket clientSocket = null;
                try
                {
                    // 尝试接收客户端连接
                    clientSocket = _tcpServerSocket.Accept();
                }
                catch (SocketException se)
                {
                    // 10035 = 无连接待处理（正常）
                    if (se.ErrorCode == 10035)
                    {
                        Thread.SpinWait(100000);
                        continue;
                    }
                    // 非预期错误则抛出
                    else if (se.ErrorCode != 10004)
                    {
                        throw;
                    }
                }

                // 验证客户端Socket是否存活
                if (clientSocket != null && !IsSocketDisposed(clientSocket) && IsSocketAliveEnhanced(clientSocket))
                {
                    // 恢复为阻塞模式（便于数据收发）
                    clientSocket.Blocking = true;

                    // 添加到客户端列表（线程安全）
                    lock (_clientListLock)
                    {
                        _connectedClients.Add(clientSocket);
                    }

                    // 启动该客户端的接收线程
                    Thread clientReceiveThread = new Thread(() => ClientReceiveLoop(clientSocket));
                    clientReceiveThread.IsBackground = true;
                    clientReceiveThread.Start();

                    // 主线程打印日志
                    lock (_mainThreadActions)
                    {
                        _mainThreadActions.Enqueue(() =>
                        {
                            int clientCount = 0;
                            lock (_clientListLock)
                            {
                                clientCount = _connectedClients.Count;
                            }
                            Debug.Log($"客户端连接成功: {clientSocket.RemoteEndPoint}，当前连接数: {clientCount}");
                        });
                    }
                }
                else if (clientSocket != null)
                {
                    // 关闭无效的客户端Socket
                    CloseClientSocket(clientSocket);
                }
            }
            catch (ObjectDisposedException ode)
            {
                Debug.LogError($"接收客户端连接失败：Socket已释放 | {ode.Message}");
                break;
            }
            catch (SocketException se)
            {
                if (se.ErrorCode != 10004 && _isListening)
                {
                    // 主线程打印错误日志
                    lock (_mainThreadActions)
                    {
                        _mainThreadActions.Enqueue(() =>
                        {
                            Debug.LogError($"接收客户端连接失败: {se.Message} | 错误码: {se.ErrorCode}");
                        });
                    }
                    UpdateConnectionStatus(false, $"接收连接失败: {se.Message}");
                }
            }
            catch (ThreadInterruptedException)
            {
                Debug.Log("接收线程被中断，正在退出...");
                break;
            }
            catch (Exception e)
            {
                if (_isListening)
                {
                    // 主线程打印错误日志
                    lock (_mainThreadActions)
                    {
                        _mainThreadActions.Enqueue(() =>
                        {
                            Debug.LogError($"客户端连接循环异常: {e.Message}");
                        });
                    }
                    UpdateConnectionStatus(false, $"连接循环异常: {e.Message}");
                }
            }
        }

        // 恢复为阻塞模式
        if (_tcpServerSocket != null && !IsSocketDisposed(_tcpServerSocket))
        {
            try
            {
                _tcpServerSocket.Blocking = true;
            }
            catch { }
        }
    }

    /// <summary>
    /// 客户端连接服务端并接收数据的循环（后台线程，增加Socket释放校验）
    /// </summary>
    private void ConnectAndReceiveLoop()
    {
        // 循环尝试连接（断线重连）
        while (_isListening)
        {
            try
            {
                // 检测当前Socket是否有效
                if (_tcpClientSocket == null || IsSocketDisposed(_tcpClientSocket) || !IsSocketAliveEnhanced(_tcpClientSocket))
                {
                    UpdateConnectionStatus(false, $"尝试连接TCP服务端: {serverIp}:{serverPort}");

                    // 创建新的客户端Socket
                    _tcpClientSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    _tcpClientSocket.ReceiveBufferSize = 8192;
                    _tcpClientSocket.SendBufferSize = 8192;
                    _tcpClientSocket.SendTimeout = serverSendTimeout;

                    // 异步连接（超时3秒）
                    IAsyncResult result = _tcpClientSocket.BeginConnect(serverIp, serverPort, null, null);
                    bool success = result.AsyncWaitHandle.WaitOne(3000, true);

                    // 连接成功
                    if (success && !IsSocketDisposed(_tcpClientSocket) && IsSocketAliveEnhanced(_tcpClientSocket))
                    {
                        _tcpClientSocket.EndConnect(result);
                        UpdateConnectionStatus(true, $"成功连接到TCP服务端: {serverIp}:{serverPort}");
                        // 启动接收数据循环
                        ReceiveDataLoop(_tcpClientSocket);
                    }
                    else
                    {
                        // 连接失败，关闭Socket
                        if (_tcpClientSocket != null && !IsSocketDisposed(_tcpClientSocket))
                        {
                            _tcpClientSocket.Close();
                        }
                        UpdateConnectionStatus(false, $"连接TCP服务端失败，3秒后重试...");
                        // 3秒后重试
                        for (int i = 0; i < 30 && _isListening; i++)
                        {
                            Thread.Sleep(100);
                        }
                    }
                }
            }
            catch (ObjectDisposedException ode)
            {
                Debug.LogError($"客户端连接异常：Socket已释放 | {ode.Message}");
                UpdateConnectionStatus(false, "Socket已释放，尝试重连...");
                CloseClientSocket();
                // 3秒后重试
                for (int i = 0; i < 30 && _isListening; i++)
                {
                    Thread.Sleep(100);
                }
            }
            catch (ThreadInterruptedException)
            {
                Debug.Log("客户端连接线程被中断，正在退出...");
                break;
            }
            catch (SocketException se)
            {
                if (_isListening)
                {
                    // 主线程打印错误日志
                    lock (_mainThreadActions)
                    {
                        _mainThreadActions.Enqueue(() =>
                        {
                            Debug.LogError($"客户端连接异常: {se.Message} | 错误码: {se.ErrorCode}");
                        });
                    }
                    UpdateConnectionStatus(false, $"连接异常: {se.Message}");
                    CloseClientSocket();
                    // 3秒后重试
                    for (int i = 0; i < 30 && _isListening; i++)
                    {
                        Thread.Sleep(100);
                    }
                }
            }
            catch (Exception e)
            {
                if (_isListening)
                {
                    // 主线程打印错误日志
                    lock (_mainThreadActions)
                    {
                        _mainThreadActions.Enqueue(() =>
                        {
                            Debug.LogError($"客户端循环异常: {e.Message}");
                        });
                    }
                    UpdateConnectionStatus(false, $"循环异常: {e.Message}");
                    CloseClientSocket();
                    // 3秒后重试
                    for (int i = 0; i < 30 && _isListening; i++)
                    {
                        Thread.Sleep(100);
                    }
                }
            }
        }
    }

    /// <summary>
    /// 通用数据接收循环（服务端/客户端均可用，增加Socket释放校验）
    /// </summary>
    /// <param name="socket">要接收数据的Socket</param>
    private void ReceiveDataLoop(Socket socket)
    {
        byte[] recvBuffer = new byte[2048];
        // 循环接收数据
        while (_isListening && socket != null && !IsSocketDisposed(socket) && IsSocketAliveEnhanced(socket))
        {
            try
            {
                // 检测是否有数据待接收
                if (socket.Available > 0)
                {
                    // 接收数据
                    int recvLen = socket.Receive(recvBuffer);
                    if (recvLen > 0)
                    {
                        // 转换为字符串
                        string recvStr = Encoding.UTF8.GetString(recvBuffer, 0, recvLen);
                        // 问好消息、反馈消息不存储
                        if (!isServer || !recvStr.Contains(helloPrefix) && !recvStr.Contains(receivedPrefix))
                        {
                            // 存储到最新消息（线程安全）
                            lock (_lockObj) { _latestRecvStr = recvStr; }
                        }
                        else
                        {
                            Debug.Log($"特殊消息不存储，hello:{recvStr.Contains(helloPrefix)}，received{recvStr.Contains(receivedPrefix)}");
                        }

                        // 主线程打印日志
                        lock (_mainThreadActions)
                        {
                            _mainThreadActions.Enqueue(() =>
                            {
                                string remoteAddr = "未知地址";
                                string name = "未知名称";
                                try
                                {
                                    remoteAddr = socket.RemoteEndPoint?.ToString() ?? "未知地址";
                                    if (_socketConnDict.TryGetValue(socket, out ClientConnectionInfo connInfo))
                                    {
                                        name = connInfo.DeviceName;
                                    }
                                }
                                catch (ObjectDisposedException)
                                {
                                    remoteAddr = "Socket已释放";
                                }
                                Debug.Log($"从{name} {remoteAddr} 接收：{recvStr}");
                            });
                        }

                        // 客户端发生消息收到反馈
                        if (!isServer)
                        {
                            SendReceivedMessage(recvStr);
                        }
                        // 服务端处理问好消息
                        if (isServer && recvStr.Contains(helloPrefix))
                        {
                            HandleClientHelloMessage(recvStr, socket);
                        }
                        // 服务端处理反馈消息
                        if (isServer && recvStr.Contains(receivedPrefix))
                        {
                            HandleClientReceivedMessage(recvStr, socket);
                        }

                        // 服务端即时检测客户端状态
                        if (isServer && enableImmediateCheck)
                        {
                            ImmediateCheckClient(socket);
                        }
                    }
                    // 接收长度为0表示连接断开
                    else if (recvLen == 0)
                    {
                        HandleSocketDisconnect(socket);
                        break;
                    }
                }
                else
                {
                    // 无数据时短暂休眠（减少CPU占用）
                    for (int i = 0; i < 10 && _isListening; i++) { Thread.Sleep(10); }
                }
            }
            catch (ObjectDisposedException ode)
            {
                Debug.LogError($"TCP接收错误：Socket已释放 | {ode.Message}");
                HandleSocketDisconnect(socket);
                break;
            }
            catch (ThreadInterruptedException)
            {
                Debug.Log("接收数据线程被中断，正在退出...");
                break;
            }
            catch (SocketException se)
            {
                // 主线程打印错误日志
                lock (_mainThreadActions)
                {
                    _mainThreadActions.Enqueue(() =>
                    {
                        Debug.LogError($"TCP接收错误: {se.Message} | 错误码: {se.ErrorCode}");
                    });
                }
                HandleSocketDisconnect(socket);
                break;
            }
            catch (Exception e)
            {
                // 主线程打印错误日志
                lock (_mainThreadActions)
                {
                    _mainThreadActions.Enqueue(() =>
                    {
                        Debug.LogError($"TCP接收异常: {e.Message}");
                    });
                }
                HandleSocketDisconnect(socket);
                break;
            }
        }
    }

    /// <summary>
    /// 统一处理Socket断开连接（清理资源+更新状态，增加Socket释放校验）
    /// </summary>
    /// <param name="socket">断开的Socket</param>
    private void HandleSocketDisconnect(Socket socket)
    {
        if (!_isListening) return;

        // 移除连接信息
        RemoveClientConnectionInfo(socket);

        // 客户端断开
        if (!isServer && socket != null && socket == _tcpClientSocket)
        {
            UpdateConnectionStatus(false, "与服务端断开连接，尝试重连...");
            CloseClientSocket(socket);
        }
        // 服务端断开客户端
        else if (isServer)
        {
            CloseClientSocket(socket);

            // 主线程打印当前在线数
            lock (_mainThreadActions)
            {
                int clientCount = 0;
                lock (_clientListLock)
                {
                    clientCount = _connectedClients.Count;
                }
                _mainThreadActions.Enqueue(() =>
                {
                    Debug.Log($"客户端断开连接，当前连接数: {clientCount}");
                });
            }
        }
    }

    /// <summary>
    /// 服务端单个客户端的接收循环（封装ReceiveDataLoop）
    /// </summary>
    /// <param name="clientSocket">客户端Socket</param>
    private void ClientReceiveLoop(Socket clientSocket)
    {
        ReceiveDataLoop(clientSocket);
    }
    #endregion

    #region 数据发送逻辑
    /// <summary>
    /// 服务端发送数据到所有已连接的客户端（增加Socket释放校验）
    /// </summary>
    /// <param name="sendStr">要发送的字符串</param>
    public void SendToAllClients(string sendStr)
    {
        // 校验参数和状态
        if (!_isListening || string.IsNullOrEmpty(sendStr))
        {
            Debug.LogWarning("发送数据为空或服务端已停止");
            return;
        }

        if (!isServer)
        {
            Debug.LogWarning("当前不是服务端模式，无法发送到所有客户端");
            return;
        }

        if (!_isConnected)
        {
            Debug.LogError("服务端未启动成功，无法发送数据");
            return;
        }

        // 转换为字节数组
        byte[] sendData = Encoding.UTF8.GetBytes(sendStr);

        // 复制客户端列表（避免遍历中修改）
        Socket[] clientsCopy;
        lock (_clientListLock)
        {
            clientsCopy = _connectedClients.ToArray();
        }

        // 遍历发送到每个客户端
        foreach (Socket client in clientsCopy)
        {
            if (!_isListening) break;

            // 检测客户端是否存活（包含已释放校验）
            if (client == null || IsSocketDisposed(client))
            {
                RemoveClientConnectionInfo(client);
                continue;
            }

            if (!ImmediateCheckClient(client))
            {
                continue;
            }

            try
            {
                int sendLen = client.Send(sendData);
                string clientAddr = "未知地址";
                try
                {
                    clientAddr = client.RemoteEndPoint?.ToString() ?? "未知地址";
                }
                catch (ObjectDisposedException)
                {
                    clientAddr = "Socket已释放";
                }

                //发送后记录时间，并标记为等待反馈
                if (_socketConnDict.TryGetValue(client, out ClientConnectionInfo connInfo))
                {
                    connInfo.LastSendTime = DateTime.Now;
                    connInfo.LastCommunicationReceived = false;
                    connInfo.LastSendMsg = sendStr;

                    _clientConnDict[connInfo.DeviceName] = connInfo;
                    _socketConnDict[client] = connInfo;
                }
                else
                {
                    Debug.LogWarning("发送后获取客户端socket不成功");
                }

                Debug.Log($"发送到客户端 {clientAddr} 成功，长度: {sendLen} 字节");
            }
            catch (ObjectDisposedException ode)
            {
                Debug.LogError($"发送到客户端失败：Socket已释放 | {ode.Message}");
                RemoveClientConnectionInfo(client);
                CloseClientSocket(client);
            }
            catch (SocketException se)
            {
                string clientAddr = "未知地址";
                try
                {
                    clientAddr = client.RemoteEndPoint?.ToString() ?? "未知地址";
                }
                catch (ObjectDisposedException)
                {
                    clientAddr = "Socket已释放";
                }
                Debug.LogError($"发送到客户端 {clientAddr} 失败: {se.Message} | 错误码: {se.ErrorCode}");
                RemoveClientConnectionInfo(client);
                CloseClientSocket(client);
            }
            catch (Exception e)
            {
                Debug.LogError($"发送到客户端异常: {e.Message}");
                RemoveClientConnectionInfo(client);
                CloseClientSocket(client);
            }
        }
    }

    /// <summary>
    /// 客户端发送数据到服务端（增加Socket释放校验）
    /// </summary>
    /// <param name="sendStr">要发送的字符串</param>
    public void SendToServer(string sendStr)
    {
        // 校验参数和状态
        if (!_isListening || string.IsNullOrEmpty(sendStr))
        {
            Debug.LogWarning("发送数据为空或客户端已停止");
            return;
        }

        if (isServer)
        {
            Debug.LogWarning("当前是服务端模式，无法发送到服务端");
            return;
        }

        // 关键修复：校验Socket是否已释放
        if (_tcpClientSocket == null || IsSocketDisposed(_tcpClientSocket))
        {
            Debug.LogError("Socket已释放，无法发送数据");
            UpdateConnectionStatus(false, "Socket已释放，断开连接");
            CloseClientSocket();
            if (_isListening)
            {
                InitTcpCommunication();
            }
            return;
        }

        if (!_isConnected || !IsSocketAliveEnhanced(_tcpClientSocket))
        {
            Debug.LogError("未连接到服务端，无法发送数据");
            if (_isListening)
            {
                InitTcpCommunication();
            }
            return;
        }

        // 转换为字节数组并发送
        byte[] sendData = Encoding.UTF8.GetBytes(sendStr);
        try
        {
            int sendLen = _tcpClientSocket.Send(sendData);
            Debug.Log($"发送到服务端成功，长度: {sendLen} 字节 | 目标: {serverIp}:{serverPort}");
        }
        catch (ObjectDisposedException ode)
        {
            Debug.LogError($"发送到服务端失败：Socket已释放 | {ode.Message}");
            UpdateConnectionStatus(false, "Socket已释放，断开连接");
            CloseClientSocket();
            if (_isListening)
            {
                InitTcpCommunication();
            }
        }
        catch (SocketException se)
        {
            Debug.LogError($"发送到服务端失败: {se.Message} | 错误码: {se.ErrorCode}");
            UpdateConnectionStatus(false, "发送数据失败，断开连接");
            CloseClientSocket();
            if (_isListening)
            {
                InitTcpCommunication();
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"发送到服务端异常: {e.Message}");
        }
    }

    /// <summary>
    /// 通用发送方法（自动判断服务端/客户端模式）
    /// </summary>
    /// <param name="sendStr">要发送的字符串</param>
    public void SendData(string sendStr)
    {
        if (isServer)
        {
            SendToAllClients(sendStr);
        }
        else
        {
            SendToServer(sendStr);
        }
    }
    #endregion

    #region 消息处理
    /// <summary>
    /// 处理接收到的消息（触发匹配的事件）
    /// </summary>
    private void ProcessReceivedMessage()
    {
        string currentRecvStr = "";

        // 线程安全读取最新消息
        lock (_lockObj)
        {
            if (!string.IsNullOrEmpty(_latestRecvStr))
            {
                currentRecvStr = _latestRecvStr;
                _latestRecvStr = "";
            }
        }

        // 无消息则返回
        if (string.IsNullOrEmpty(currentRecvStr)) return;

        //try
        //{
            // 1. 精确匹配
            for (int i = 0; i < listenStr.Length; i++)
            {
                if (currentRecvStr == listenStr[i] && onHearEvent != null && i < onHearEvent.Length)
                {
                    onHearEvent[i]?.Invoke();
                    Debug.Log($"触发精确事件: {listenStr[i]}");
                    return;
                }
            }

            // 2. 包含匹配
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
        //}
        //catch (Exception e)
        //{
        //    Debug.LogError($"事件触发失败: {e.Message}");
        //}

        // 无匹配事件则打印原始消息
        Debug.Log($"接收到TCP消息: {currentRecvStr}");
    }
    #endregion

    #region 辅助方法
    /// <summary>
    /// 从配置文件读取网络参数（适配移动端，纯FileStream读取，无UnityWebRequest）
    /// </summary>
    /// <param name="readOver">读取完成后的回调（参数：true=读取成功，false=读取失败/未启用）</param>
    /// <returns>IEnumerator（协程返回值）</returns>
    private IEnumerator TryReadConfigFile(System.Action<bool> readOver)
    {
        // 未启用从配置文件读取则直接返回
        if (Application.isEditor && !getSettingsInFile)
        {
            readOver?.Invoke(false);
            yield break;
        }

        // 构建跨平台的配置文件路径（优先使用PersistentDataPath，所有平台可读写）
        string fileUrl = Path.Combine(Application.persistentDataPath, "NetworkConfig.txt");

        // 编辑器下兼容旧路径（方便测试）
#if UNITY_EDITOR
        string editorConfigPath = Path.Combine(Application.dataPath, "Config", isServer ? "ServerConfig.txt" : "ClientConfig.txt");
        if (File.Exists(editorConfigPath))
        {
            fileUrl = editorConfigPath;
        }
#endif

        // 标记读取状态
        bool readSuccess = false;
        string errorMsg = "";

        try
        {
            if (File.Exists(fileUrl))
            {
                // 参考图片加载工具的FileStream读取方式
                string content = "";
                using (FileStream fs = new FileStream(fileUrl, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                {
                    // 读取全部内容（配置文件建议单行格式：IP:端口:最大客户端数:是否服务端）
                    content = sr.ReadToEnd().Trim();
                }

                if (!string.IsNullOrEmpty(content))
                {
                    Debug.Log($"从配置文件读取到内容：{content} | 路径：{fileUrl}");
                    // 分割配置（格式：IP:端口:最大客户端数:是否服务端）
                    string[] configs = content.Split(':');
                    if (configs.Length >= 4)
                    {
                        // 解析配置参数（带容错）
                        serverIp = !string.IsNullOrEmpty(configs[0]) ? configs[0] : serverIp;
                        serverPort = int.TryParse(configs[1], out int port) ? port : serverPort;
                        maxClientCount = int.TryParse(configs[2], out int count) ? count : maxClientCount;
                        isServer = bool.TryParse(configs[3], out bool server) ? server : isServer;

                        readSuccess = true;
                    }
                    else
                    {
                        errorMsg = "配置文件格式错误，需满足：IP:端口:最大客户端数:是否服务端";
                    }
                }
                else
                {
                    errorMsg = "配置文件内容为空";
                }
            }
            else
            {
                errorMsg = $"配置文件不存在 | 路径：{fileUrl}\n提示：请确保配置文件已放到PersistentDataPath目录";
            }
        }
        catch (System.Exception e)
        {
            errorMsg = $"读取配置文件异常：{e.Message} | 路径：{fileUrl}";
        }

        yield return null;

        // 输出日志并回调结果
        if (!readSuccess && !string.IsNullOrEmpty(errorMsg))
        {
            Debug.LogWarning(errorMsg);
        }
        readOver?.Invoke(readSuccess);

        // 移动端额外提示：打印PersistentDataPath路径（方便调试）
#if !UNITY_EDITOR
        Debug.Log($"移动端PersistentDataPath路径：{Application.persistentDataPath}");
#endif
    }

    /// <summary>
    /// 关闭单个客户端Socket（安全关闭，避免异常，增加已释放校验）
    /// </summary>
    /// <param name="clientSocket">要关闭的Socket（默认关闭客户端自身Socket）</param>
    private void CloseClientSocket(Socket clientSocket = null)
    {
        if (!_isListening && clientSocket == null) return;

        // 关闭指定Socket
        if (clientSocket != null)
        {
            try
            {
                // 先检测是否已释放
                if (!IsSocketDisposed(clientSocket))
                {
                    clientSocket.Shutdown(SocketShutdown.Both);
                }
            }
            catch (ObjectDisposedException)
            {
                // 已释放则忽略
            }
            catch { }
            try
            {
                clientSocket.Close();
            }
            catch (ObjectDisposedException)
            {
                // 已释放则忽略
            }
            catch { }
        }
        // 关闭客户端自身Socket
        else if (_tcpClientSocket != null)
        {
            try
            {
                if (!IsSocketDisposed(_tcpClientSocket))
                {
                    _tcpClientSocket.Shutdown(SocketShutdown.Both);
                }
            }
            catch (ObjectDisposedException)
            {
                // 已释放则忽略
            }
            catch { }
            try
            {
                _tcpClientSocket.Close();
            }
            catch (ObjectDisposedException)
            {
                // 已释放则忽略
            }
            catch { }
            _tcpClientSocket = null;

            UpdateConnectionStatus(false, "客户端Socket已关闭");
        }
    }

    /// <summary>
    /// 安全退出所有TCP连接（清理所有资源，增加Socket释放校验）
    /// </summary>
    private void SafeQuitSocket()
    {
        // 标记为停止监听
        _isListening = false;
        _isConnected = false;

        // 关闭服务端Socket
        if (_tcpServerSocket != null)
        {
            try
            {
                if (!IsSocketDisposed(_tcpServerSocket))
                {
                    _tcpServerSocket.Shutdown(SocketShutdown.Both);
                }
            }
            catch (ObjectDisposedException)
            {
                // 已释放则忽略
            }
            catch { }
            try
            {
                _tcpServerSocket.Close();
            }
            catch (ObjectDisposedException)
            {
                // 已释放则忽略
            }
            catch { }
            _tcpServerSocket = null;
        }

        // 关闭客户端Socket
        if (_tcpClientSocket != null)
        {
            try
            {
                if (!IsSocketDisposed(_tcpClientSocket))
                {
                    _tcpClientSocket.Shutdown(SocketShutdown.Both);
                }
            }
            catch (ObjectDisposedException)
            {
                // 已释放则忽略
            }
            catch { }
            try
            {
                _tcpClientSocket.Close();
            }
            catch (ObjectDisposedException)
            {
                // 已释放则忽略
            }
            catch { }
            _tcpClientSocket = null;
        }

        // 等待接收线程退出
        if (_acceptThread != null && _acceptThread.IsAlive)
        {
            _acceptThread.Join(2000);
            _acceptThread = null;
        }

        // 等待连接线程退出
        if (_receiveThread != null && _receiveThread.IsAlive)
        {
            _receiveThread.Join(2000);
            _receiveThread = null;
        }

        // 清理客户端列表和映射字典
        lock (_clientListLock)
        {
            _clientConnDict.Clear();
            _socketConnDict.Clear();

            // 关闭所有客户端Socket
            Socket[] clientsCopy = _connectedClients.ToArray();
            foreach (Socket client in clientsCopy)
            {
                if (client != null)
                {
                    try
                    {
                        if (!IsSocketDisposed(client))
                        {
                            client.Shutdown(SocketShutdown.Both);
                        }
                    }
                    catch (ObjectDisposedException)
                    {
                        // 已释放则忽略
                    }
                    catch { }
                    try
                    {
                        client.Close();
                    }
                    catch (ObjectDisposedException)
                    {
                        // 已释放则忽略
                    }
                    catch { }
                }
            }
            _connectedClients.Clear();
        }

        Debug.Log("TCP连接已安全关闭");
    }

    /// <summary>
    /// 获取本机IPv4地址（优先获取非回环地址）
    /// </summary>
    /// <returns>本机IPv4地址（获取失败则返回127.0.0.1）</returns>
    public string GetLocalIpAddress()
    {
        try
        {
            // 遍历所有网络接口
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                // 筛选：启用、非接收仅、非回环
                if (ni.OperationalStatus == OperationalStatus.Up &&
                    !ni.IsReceiveOnly &&
                    ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                {
                    // 遍历单播地址
                    foreach (UnicastIPAddressInformation ipInfo in ni.GetIPProperties().UnicastAddresses)
                    {
                        // 筛选IPv4地址
                        if (ipInfo.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            return ipInfo.Address.ToString();
                        }
                    }
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"获取本机IP失败: {e.Message}");
        }
        // 默认返回回环地址
        return "127.0.0.1";
    }

    /// <summary>
    /// 申请Android 14 所需的网络权限（NEARBY_WIFI_DEVICES）
    /// </summary>
    private void RequestAndroid14Permissions()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        const string permissionWifi = "android.permission.NEARBY_WIFI_DEVICES";
        
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(permissionWifi))
        {
            UnityEngine.Android.Permission.RequestUserPermission(permissionWifi);
        }
#endif
    }
    #endregion

    #region 生命周期管理
    /// <summary>
    /// Unity生命周期：OnApplicationQuit（应用退出）
    /// </summary>
    void OnApplicationQuit()
    {
        Debug.Log("应用退出，开始清理TCP连接...");
        SafeQuitSocket();
    }

    /// <summary>
    /// Unity生命周期：OnDestroy（组件销毁）
    /// </summary>
    void OnDestroy()
    {
        Debug.Log("组件销毁，开始清理TCP连接...");
        SafeQuitSocket();
    }

    /// <summary>
    /// 外部调用的退出方法（手动关闭所有TCP连接）
    /// </summary>
    public void CloseTcp()
    {
        SafeQuitSocket();
    }

    /// <summary>
    /// 测试方法（Inspector面板按钮）：发送测试消息
    /// </summary>
    [ContextMenu("发送测试消息")]
    public void SendTestMessage()
    {
        string testStr = $"测试消息 {DateTime.Now:HH:mm:ss} | 设备: {SystemInfo.deviceName} | IP: {_localIp}";

        if (isServer)
        {
            SendToAllClients(testStr);
        }
        else
        {
            SendToServer(testStr);
        }
    }

    /// <summary>
    /// 手动刷新状态UI（Inspector面板按钮）
    /// </summary>
    [ContextMenu("刷新状态UI")]
    public void RefreshStatusUI()
    {
        _localIp = GetLocalIpAddress();
        UpdateStatusUI();
    }

    /// <summary>
    /// 手动检测客户端状态（Inspector面板按钮，仅服务端可用）
    /// </summary>
    [ContextMenu("手动检测客户端状态")]
    public void ManualCheckClients()
    {
        if (isServer && _isListening)
        {
            CheckAndCleanInvalidClients();
            Debug.Log("手动触发客户端状态检测完成");
        }
        else
        {
            Debug.LogWarning("当前不是服务端或服务端已停止，无法检测客户端状态");
        }
    }
    #endregion
}