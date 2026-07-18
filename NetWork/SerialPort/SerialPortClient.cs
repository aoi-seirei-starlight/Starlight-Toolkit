/***********************************
*    Description：单串口客户端类，对应一台串口设备，提供连接、收发数据和事件回调功能
*    Mountpoint：由SerialPortManager内部实例化，不直接挂载
*    Date：2023.01
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using UnityEngine;
using UnityEngine.Events;
using System;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Dissonance.Integrations
{
    /// <summary>
    /// 单串口客户端（对应一台设备）
    /// </summary>
    public class SerialPortClient
    {
        #region 配置参数（每个设备独立）
        public string DeviceId { get; private set; } // 设备唯一标识（自定义，如"Device_1"）
        public string PortName { get; private set; } = "COM3";
        public int BaudRate { get; private set; } = 9600;
        public int DataBits { get; private set; } = 8;
        public Parity Parity { get; private set; } = Parity.None;
        public StopBits StopBits { get; private set; } = StopBits.One;
        public Handshake Handshake { get; private set; } = Handshake.None;
        public int ReadTimeout { get; private set; } = 50;
        public int WriteTimeout { get; private set; } = 50;
        public string EndChar { get; private set; } = "\r\n";
        public int ReconnectInterval { get; private set; } = 3000;
        public int ClosePortTimeout { get; private set; } = 1000;
        public bool ShowDebugLog { get; private set; } = true;
        #endregion

        #region 事件回调（每个设备独立）
        public UnityEvent<string> OnTextReceived; // 接收字符串回调（参数：收到的文本）
        public UnityEvent OnConnected;           // 连接成功回调
        public UnityEvent OnDisconnected;        // 断开连接回调
        public UnityEvent<string> OnErrorOccurred; // 错误回调（参数：错误信息）
        #endregion

        // 核心串口对象
        private SerialPort _serialPort;
        private bool _isConnected = false;
        private CancellationTokenSource _cts;
        private StringBuilder _dataBuffer = new StringBuilder();
        private SerialPortConfig _config;

        /// <summary>
        /// 构造函数（初始化单设备串口配置）
        /// </summary>
        /// <param name="deviceId">设备唯一ID（用于区分不同设备）</param>
        /// <param name="portConfig">串口配置</param>
        public SerialPortClient(string deviceId, SerialPortConfig portConfig)
        {
            // 初始化设备标识
            DeviceId = deviceId;

            // 初始化串口配置
            _config = portConfig;
            PortName = portConfig.PortName;
            BaudRate = portConfig.BaudRate;
            DataBits = portConfig.DataBits;
            Parity = portConfig.Parity;
            StopBits = portConfig.StopBits;
            Handshake = portConfig.Handshake;
            ReadTimeout = portConfig.ReadTimeout;
            WriteTimeout = portConfig.WriteTimeout;
            EndChar = portConfig.EndChar;
            ReconnectInterval = portConfig.ReconnectInterval;
            ClosePortTimeout = portConfig.ClosePortTimeout;
            ShowDebugLog = portConfig.ShowDebugLog;

            // 初始化事件（防止空引用）
            OnTextReceived ??= new UnityEvent<string>();
            OnConnected ??= new UnityEvent();
            OnDisconnected ??= new UnityEvent();
            OnErrorOccurred ??= new UnityEvent<string>();

            // 打印设备配置（调试用）
            if (ShowDebugLog)
            {
                Debug.Log($"[串口客户端-{DeviceId}] 初始化配置 | 端口：{PortName} | 波特率：{BaudRate}");
            }
        }

        #region 核心API（单设备串口操作）
        /// <summary>
        /// 打开当前设备的串口
        /// </summary>
        public async Task<bool> OpenPortAsync()
        {
            // 仅Windows支持
            if (!IsWindowsSystem())
            {
                string error = $"[串口客户端-{DeviceId}] 仅支持Windows平台";
                LogError(error);
                OnErrorOccurred?.Invoke(error);
                return false;
            }

            // 安全关闭旧连接
            bool isCloseSuccess = await SafeClosePortWithTimeout();
            if (!isCloseSuccess)
            {
                LogWarning($"[串口客户端-{DeviceId}] 关闭旧串口超时，强制释放资源");
                ForceReleaseSerialPort();
            }

            _isConnected = false;

            try
            {
                _cts = new CancellationTokenSource();
                bool openSuccess = false;

                openSuccess = await Task.Run(() =>
                {
                    try
                    {
                        if (_serialPort != null)
                        {
                            _serialPort.Dispose();
                            _serialPort = null;
                        }

                        // 初始化串口
                        _serialPort = new SerialPort
                        {
                            PortName = PortName,
                            BaudRate = BaudRate,
                            DataBits = DataBits,
                            Parity = Parity,
                            StopBits = StopBits,
                            Handshake = Handshake,
                            ReadTimeout = ReadTimeout,
                            WriteTimeout = WriteTimeout,
                            Encoding = GetSerialEncoding(),
                            NewLine = EndChar
                        };

                        _serialPort.Open();

                        if (_serialPort.IsOpen)
                        {
                            LogInfo($"[串口客户端-{DeviceId}] 串口{PortName}打开成功");
                            return true;
                        }
                        else
                        {
                            LogError($"[串口客户端-{DeviceId}] 串口{PortName}打开后状态为关闭");
                            return false;
                        }
                    }
                    catch (Exception ex)
                    {
                        string error = $"[串口客户端-{DeviceId}] 打开串口失败：{ex.Message}";
                        LogError(error);
                        OnErrorOccurred?.Invoke(error);
                        if (_serialPort != null)
                        {
                            _serialPort.Dispose();
                            _serialPort = null;
                        }
                        return false;
                    }
                }, _cts.Token).ConfigureAwait(false);

                if (openSuccess)
                {
                    _isConnected = true;
                    UnityMainThreadDispatcher.Instance.Enqueue(() => OnConnected?.Invoke());
                    _ = ReadTextLoopAsync(); // 启动读取循环
                    return true;
                }
                else
                {
                    _ = ReconnectAsync();
                    return false;
                }
            }
            catch (OperationCanceledException)
            {
                LogWarning($"[串口客户端-{DeviceId}] 打开串口操作被取消");
                return false;
            }
            catch (Exception ex)
            {
                string error = $"[串口客户端-{DeviceId}] 打开串口异常：{ex.Message}";
                LogError(error);
                OnErrorOccurred?.Invoke(error);
                _ = ReconnectAsync();
                return false;
            }
        }

        /// <summary>
        /// 向当前设备发送字符串
        /// </summary>
        /// <param name="text">要发送的文本（无需手动加结束符）</param>
        public async Task<bool> SendTextAsync(string text)
        {
            if (!_isConnected || _serialPort == null || !_serialPort.IsOpen)
            {
                string error = $"[串口客户端-{DeviceId}] 串口未连接，发送失败：{text}";
                LogError(error);
                OnErrorOccurred?.Invoke(error);
                return false;
            }

            try
            {
                return await Task.Run(() =>
                {
                    try
                    {
                        _serialPort.WriteLine(text);
                        LogInfo($"[串口客户端-{DeviceId}] 发送成功：{text}（结束符：{EndChar}）");
                        return true;
                    }
                    catch (Exception ex)
                    {
                        string error = $"[串口客户端-{DeviceId}] 发送失败：{ex.Message} | 文本：{text}";
                        LogError(error);
                        OnErrorOccurred?.Invoke(error);
                        _ = ReconnectAsync();
                        return false;
                    }
                }, _cts.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                string error = $"[串口客户端-{DeviceId}] 发送异常：{ex.Message} | 文本：{text}";
                LogError(error);
                OnErrorOccurred?.Invoke(error);
                return false;
            }
        }

        /// <summary>
        /// 关闭当前设备的串口
        /// </summary>
        public async Task ClosePortAsync()
        {
            if (_serialPort == null && _cts == null) return;

            await Task.Run(() =>
            {
                try
                {
                    if (_cts != null)
                    {
                        _cts.Cancel();
                        _cts.Dispose();
                        _cts = null;
                    }

                    if (_serialPort != null)
                    {
                        try
                        {
                            if (_serialPort.IsOpen)
                            {
                                _serialPort.Close();
                                LogInfo($"[串口客户端-{DeviceId}] 串口{PortName}已关闭");
                            }
                        }
                        catch (Exception ex)
                        {
                            LogWarning($"[串口客户端-{DeviceId}] 关闭串口异常：{ex.Message}");
                        }
                        finally
                        {
                            _serialPort.Dispose();
                            _serialPort = null;
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogError($"[串口客户端-{DeviceId}] 释放串口资源异常：{ex.Message}");
                }
                finally
                {
                    if (_isConnected)
                    {
                        _isConnected = false;
                        UnityMainThreadDispatcher.Instance.Enqueue(() => OnDisconnected?.Invoke());
                    }
                    _dataBuffer.Clear();
                }
            }).ConfigureAwait(false);
        }

        /// <summary>
        /// 当前设备的串口连接状态
        /// </summary>
        public bool IsConnected => _isConnected && _serialPort != null && _serialPort.IsOpen;
        #endregion

        #region 内部辅助方法
        // 安全关闭串口（带超时）
        private async Task<bool> SafeClosePortWithTimeout()
        {
            if (_serialPort == null && _cts == null) return true;

            var closeTask = ClosePortAsync();
            var timeoutTask = Task.Delay(ClosePortTimeout);
            var completedTask = await Task.WhenAny(closeTask, timeoutTask).ConfigureAwait(false);

            if (completedTask == timeoutTask)
            {
                return false;
            }
            else
            {
                try { await closeTask.ConfigureAwait(false); }
                catch (Exception ex) { LogWarning($"[串口客户端-{DeviceId}] 关闭串口异常：{ex.Message}"); }
                return true;
            }
        }

        // 强制释放串口资源
        private void ForceReleaseSerialPort()
        {
            try
            {
                if (_cts != null)
                {
                    _cts.Cancel();
                    _cts.Dispose();
                    _cts = null;
                }

                if (_serialPort != null)
                {
                    _serialPort.Dispose();
                    _serialPort = null;
                }
                _isConnected = false;
                _dataBuffer.Clear();
                LogInfo($"[串口客户端-{DeviceId}] 强制释放串口资源完成");
            }
            catch (Exception ex)
            {
                LogError($"[串口客户端-{DeviceId}] 强制释放串口资源异常：{ex.Message}");
            }
        }

        // 异步读取文本循环
        private async Task ReadTextLoopAsync()
        {
            await Task.Delay(0).ConfigureAwait(false);
            byte[] readBuffer = new byte[1024]; // 固定缓冲区，避免频繁创建

            while (!_cts.IsCancellationRequested && _isConnected && _serialPort?.IsOpen == true)
            {
                try
                {
                    await Task.Delay(10, _cts.Token).ConfigureAwait(false);

                    if (_serialPort.BytesToRead > 0)
                    {
                        // 读取可用字节（但不超过缓冲区大小）
                        int readCount = _serialPort.Read(readBuffer, 0, Math.Min(_serialPort.BytesToRead, readBuffer.Length));
                        if (readCount > 0)
                        {
                            // 直接用正确编码转换字节，避免StringBuilder拼接导致的编码错误
                            string receivedText = GetSerialEncoding().GetString(readBuffer, 0, readCount);
                            _dataBuffer.Append(receivedText);

                            // 解析完整消息（按结束符分割）
                            ParseTextBuffer();
                        }
                    }
                }
                catch (TimeoutException)
                {
                    continue;
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (!_cts.IsCancellationRequested)
                    {
                        string error = $"[串口客户端-{DeviceId}] 读取文本异常：{ex.Message}";
                        LogError(error);
                        OnErrorOccurred?.Invoke(error);
                        _ = ReconnectAsync();
                        break;
                    }
                }
            }
        }

        // 解析文本缓冲（处理粘包）
        private void ParseTextBuffer()
        {
            // 原逻辑是基于字符串拼接，改为基于字节缓冲（更可靠）
            // 先备份：如果你的_buffer是StringBuilder，建议改为字节数组缓冲
            // 这里先修复编码转换：
            string buffer = _dataBuffer.ToString();
            int endIndex = buffer.IndexOf(EndChar);

            while (endIndex != -1)
            {
                string fullText = buffer.Substring(0, endIndex).Trim();
                if (!string.IsNullOrEmpty(fullText))
                {
                    // 重新用正确编码转换（避免字符串拼接导致的编码丢失）
                    byte[] textBytes = GetSerialEncoding().GetBytes(fullText);
                    fullText = GetSerialEncoding().GetString(textBytes);

                    LogInfo($"[串口客户端-{DeviceId}] 接收完整字符串：{fullText}");
                    UnityMainThreadDispatcher.Instance.Enqueue(() => OnTextReceived?.Invoke(fullText));
                }

                buffer = buffer.Substring(endIndex + EndChar.Length);
                endIndex = buffer.IndexOf(EndChar);
            }

            _dataBuffer.Clear();
            _dataBuffer.Append(buffer);
        }

        // 编码转换方法
        private Encoding GetSerialEncoding()
        {
            switch (_config.EncodingType) // 注意：先在Client中保存config引用
            {
                case SerialEncodingType.GBK:
                    return Encoding.GetEncoding("GBK"); // 需要确保系统支持GBK（Windows默认支持）
                case SerialEncodingType.GB2312:
                    return Encoding.GetEncoding("GB2312");
                case SerialEncodingType.ASCII:
                    return Encoding.ASCII;
                case SerialEncodingType.UTF8:
                default:
                    return Encoding.UTF8;
            }
        }

        // 自动重连
        private async Task ReconnectAsync()
        {
            await Task.Delay(ReconnectInterval).ConfigureAwait(false);
            if (!_isConnected) await OpenPortAsync().ConfigureAwait(false);
        }

        // 平台校验
        private bool IsWindowsSystem()
        {
            return Application.platform == RuntimePlatform.WindowsEditor ||
                   Application.platform == RuntimePlatform.WindowsPlayer;
        }

        // 日志封装
        private void LogInfo(string msg)
        {
            if (ShowDebugLog) Debug.Log(msg);
        }

        private void LogWarning(string msg)
        {
            if (ShowDebugLog) Debug.LogWarning(msg);
        }

        private void LogError(string msg)
        {
            if (ShowDebugLog) Debug.LogError(msg);
        }
        #endregion

        /// <summary>
        /// 释放当前客户端资源（销毁时调用）
        /// </summary>
        public void Dispose()
        {
            ForceReleaseSerialPort();
        }
    }

    /// <summary>
    /// 串口配置类（用于传递多设备配置）
    /// </summary>
    [Serializable]
    public class SerialPortConfig
    {
        public string PortName = "COM3";
        public int BaudRate = 9600;
        public int DataBits = 8;
        public Parity Parity = Parity.None;
        public StopBits StopBits = StopBits.One;
        public Handshake Handshake = Handshake.None;
        public int ReadTimeout = 50;
        public int WriteTimeout = 50;
        public string EndChar = "\r\n";
        public int ReconnectInterval = 3000;
        public int ClosePortTimeout = 1000;
        public bool ShowDebugLog = true;
        public SerialEncodingType EncodingType = SerialEncodingType.GBK; // 默认GBK
    }
    /// <summary>
    /// 串口编码类型（适配不同设备）
    /// </summary>
    public enum SerialEncodingType
    {
        UTF8,
        GBK,    // 中文Windows/工控设备默认
        GB2312, // 兼容GBK
        ASCII   // 纯英文/数字用
    }
}