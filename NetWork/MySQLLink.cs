/***********************************
*    Description：MySQL数据库连接组件，支持自动重连、连接状态管理和查询执行
*    Mountpoint：挂载在任意GameObject上，配置数据库连接信息和重试参数
*    Date：2022.08
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System;
using System.Collections;
using MySql.Data.MySqlClient;
using UnityEngine;
using UnityEngine.UI;

public class MySQLLink : MonoBehaviour
{
    public enum ConnectType
    {
        disconnect,
        connecting,
        connected
    }
    [Header("UI 反馈")]
    public GameObject loadingIndicator;
    public Text[] connectionStatusText;
    [Header("数据库链接信息")]
    public bool autoLink = true;
    public string server = "localhost";
    public string serverPort = "3306";
    public string database = "database";
    public string userId = "root";
    public string password = "password";
    public int connectionTimeout = 5;
    [Header("数据库链接时间")]
    public int maxRetries = 3;
    public float retryDelay = 2f;

    private float nextLinkSQLTime;
    private ConnectType connected = ConnectType.disconnect;
    private MySqlConnection connection;
    public ConnectType Connected { get => connected; }
    private void Start()
    {
        if (autoLink)
        {
            StartCoroutine(ConnectToDatabase());
        }
    }
    private void Update()
    {
        if (nextLinkSQLTime <= Time.time)
        {
            nextLinkSQLTime = Time.time + (connectionTimeout + (maxRetries + 1) * retryDelay);
            if (connected == ConnectType.disconnect || connection == null || connection.State != System.Data.ConnectionState.Open)
            {
                connected = ConnectType.connecting;
                StartCoroutine(ConnectToDatabase());
            }
        }
    }
    private void OnDestroy()
    {
        //Debug.Log("`123");
        //conn.Close();
        //threadB.Abort();
    }
    private void OnApplicationQuit()
    {
        //threadB.Abort();
    }
    // 主连接方法
    public IEnumerator ConnectToDatabase()
    {
        int attempts = 0;

        while (attempts < maxRetries && connected != ConnectType.connected)
        {
            connected = ConnectType.connecting;
            attempts++;

            // 更新UI状态
            UpdateConnectionStatus($"正在连接数据库 (尝试 {attempts}/{maxRetries})...", Color.yellow);
            loadingIndicator?.SetActive(true);

            // 构建连接字符串
            string connString = $"Server={server};port={serverPort};Database={database};Uid={userId};Pwd={password};ConnectionTimeout={connectionTimeout};";

            // 开始连接协程
            yield return StartCoroutine(TryConnect(connString, (success, conn) =>
            {
                connected = success ? ConnectType.connected : ConnectType.connecting;
                connection = conn;
            }));

            // 如果失败且还有重试机会，等待延迟
            if (connected != ConnectType.connected && attempts < maxRetries)
            {
                UpdateConnectionStatus($"连接失败，{retryDelay}秒后重试...", Color.yellow);
                yield return new WaitForSeconds(retryDelay);
            }
        }

        // 最终结果处理
        switch (connected)
        {
            case ConnectType.disconnect:
            case ConnectType.connecting:
                UpdateConnectionStatus("无法连接到数据库", Color.red);
                connected = ConnectType.disconnect;
                break;
            case ConnectType.connected:
                UpdateConnectionStatus("数据库连接成功!", new Color(0.4f, 1, 0));
                break;
            default:
                break;
        }

        loadingIndicator?.SetActive(false);
        yield break;
    }
    // 尝试连接的协程
    private IEnumerator TryConnect(string connectionString, System.Action<bool, MySqlConnection> callback)
    {
        MySqlConnection conn = null;
        bool success = false;
        System.Exception exception = null;

        // 在后台线程中尝试连接
        System.Threading.Tasks.Task.Run(() =>
        {
            try
            {
                conn = new MySqlConnection(connectionString);
                conn.Open();
                success = true;
            }
            catch (System.Exception ex)
            {
                exception = ex;
                conn?.Dispose();
                conn = null;
            }
        });

        // 等待连接完成或超时
        float elapsedTime = 0f;
        while (!success && elapsedTime < connectionTimeout && exception == null)
        {
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        // 处理结果
        if (success)
        {
            callback?.Invoke(true, conn);
        }
        else
        {
            if (exception != null)
            {
                Debug.LogError($"数据库连接错误: {exception.Message}");
            }
            else
            {
                Debug.LogError("数据库连接超时");
            }
            callback?.Invoke(false, null);
        }
    }

    // 更新UI状态
    private void UpdateConnectionStatus(string message, Color color, bool showTime = true)
    {
        for (int i = 0; i < connectionStatusText.Length; i++)
        {
            connectionStatusText[i].text = (showTime ? $"[{DateTime.Now:HH:mm:ss}]" : "") + message;
            connectionStatusText[i].color = color;
        }
    }
    /// <summary>
    /// 执行写入
    /// </summary>
    /// <param name="sqlMsg"></param>
    /// <returns></returns>
    public IEnumerator ExecuteUpdata(string sqlMsg)
    {
        if (connection == null || connection.State != System.Data.ConnectionState.Open)
        {
            switch (connected)
            {
                case ConnectType.disconnect:
                case ConnectType.connected:
                    Debug.LogWarning("数据库未连接，正在尝试重新连接...");

                    connected = ConnectType.connecting;
                    yield return StartCoroutine(ConnectToDatabase());

                    if (connection == null)
                    {
                        Debug.LogError("无法执行查询: 数据库连接失败");
                        yield break;
                    }
                    break;
                case ConnectType.connecting:
                    Debug.LogWarning("数据库未连接，已存在重连携程...");
                    yield break;
                default:
                    break;
            }
        }

        MySqlCommand comd = new(sqlMsg, connection);

        try
        {
            var reader = comd.ExecuteReaderAsync();
            using var result = reader.Result;
        }
        catch (System.Exception e)
        {
            Debug.Log(e.Message);
            throw;
        }
        finally
        {
            comd.Dispose();
        }
        yield break;
    }
    /// <summary>
    /// 执行查询
    /// </summary>
    /// <param name="query">sql语句</param>
    /// <param name="callback">返回数据</param>
    /// <returns></returns>
    public IEnumerator ExecuteQuery(string query, System.Action<System.Data.Common.DbDataReader> callback)
    {
        if (connection == null || connection.State != System.Data.ConnectionState.Open)
        {
            switch (connected)
            {
                case ConnectType.disconnect:
                case ConnectType.connected:
                    Debug.LogWarning("数据库未连接，正在尝试重新连接...");

                    connected = ConnectType.connecting;
                    yield return StartCoroutine(ConnectToDatabase());

                    if (connection == null)
                    {
                        Debug.LogError("无法执行查询: 数据库连接失败");
                        yield break;
                    }
                    break;
                case ConnectType.connecting:
                    Debug.LogWarning("数据库未连接，已存在重连携程...");
                    yield break;
                default:
                    break;
            }
        }

        MySqlCommand cmd = new(query, connection);

        try
        {
            UpdateConnectionStatus("正在执行查询...", Color.yellow);
            loadingIndicator.SetActive(true);

            // 异步执行查询
            var reader = cmd.ExecuteReaderAsync();
            while (!reader.IsCompleted)
            {
                yield break;
            }

            // 处理结果
            callback?.Invoke(reader.Result);

            UpdateConnectionStatus("查询完成", new Color(0.4f, 1, 0));
        }
        catch (MySqlException ex)
        {
            Debug.LogError($"查询错误: {ex.Message}");
            UpdateConnectionStatus("查询失败", Color.red);
        }
        finally
        {
            loadingIndicator.SetActive(false);
            cmd.Dispose();
        }
    }
}
