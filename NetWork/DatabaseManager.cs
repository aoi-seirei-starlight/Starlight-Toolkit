/***********************************
*    Description：数据库同步管理器，定时查询MySQL数据库并同步用户、设备、服务器数据
*    Mountpoint：挂载在任意GameObject上，自动关联MySQLLink组件
*    Date：2022.08
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System;
using System.Collections;
using System.Data;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[RequireComponent(typeof(MySQLLink))]

public class DatabaseManager : MonoBehaviour
{
    [Header("数据库同步间隔（秒）")]
    public float updataIntervalTime;
    [Header("数据更新回调")]
    public UnityEvent onSelectUE;

    private MySQLLink link;
    private float updataNextTime = 2;

    private void Awake()
    {
        link = GetComponent<MySQLLink>();
    }

    // Update is called once per frame
    void Update()
    {
        //同步设备、分组数据
        if (Time.time >= updataNextTime)
        {
            updataNextTime = Time.time + updataIntervalTime;

            //组装、执行 获取所以玩家状态 sql语句
            SqlSelectAll();
        }
    }
    public void SqlSelectAll()
    {
        StartCoroutine(SqlSelectUserInfo());
        StartCoroutine(SqlSelectPackageInfo());
        StartCoroutine(SqlSelectServerInfo());
    }
    private void OnSelectUE()
    {
        onSelectUE?.Invoke();
    }
    /// <summary>
    /// 获取用户数据
    /// </summary>
    /// <returns></returns>
    public IEnumerator SqlSelectUserInfo(Action callback = null)
    {
        string sqlMsg = "SELECT id,equipment_sn,electric_quantity,android_pname,play_type,team_id,last_playtime FROM user_info";
        yield return StartCoroutine(link.ExecuteQuery(sqlMsg, ((reader) =>
        {
            using (reader)
            {
                //存储状态到datarelay
                int i = 0;
                while (reader.Read())
                {
                    DataRelay.DeviceData dmm = DataRelay.Ins.deviceData[i];
                    dmm.id = reader.GetInt16("id");
                    dmm.pSN = reader.GetString("equipment_sn");
                    dmm.pQuantity = reader.GetInt16("electric_quantity");
                    dmm.pGameId = reader.GetInt16("android_pname");
                    dmm.pPlayType = reader.GetInt16("play_type");
                    dmm.playType = (DataRelay.PlayType)dmm.pPlayType;
                    dmm.pTeamNub = reader.GetInt16("team_id");
                    dmm.pLestPlayTime = reader.GetString("last_playtime");
                    DataRelay.Ins.deviceData[i] = dmm;
                    i++;
                }
                DataRelay.Ins.deviceDataLength = i;
            }
            callback?.Invoke();
            Invoke(nameof(OnSelectUE), 0.2f);
        })));
    }
    /// <summary>
    /// 获取游戏数据
    /// </summary>
    /// <returns></returns>
    public IEnumerator SqlSelectPackageInfo(Action callback = null)
    {
        string sqlMsg = $"SELECT id,android_pname,fillname,activity_name,duration FROM package_info";
        yield return StartCoroutine(link.ExecuteQuery(sqlMsg, (reader) =>
        {
            using (reader)
            {
                //存储状态到datarelay
                int i = 0;
                while (reader.Read())
                {
                    DataRelay.PackageData dmm = DataRelay.Ins.packageData[i];
                    dmm.id = reader.GetInt16("id");
                    dmm.PackageName = reader.GetString("android_pname");
                    dmm.FillName = reader.GetString("fillname");
                    dmm.activityName = reader.GetString("activity_name");
                    dmm.duration = reader.GetInt16("duration");
                    DataRelay.Ins.packageData[i] = dmm;
                    i++;
                }
                DataRelay.Ins.packageDataLength = i;
            }
            callback?.Invoke();
            Invoke(nameof(OnSelectUE), 0.2f);
        }));
    }
    public IEnumerator SqlSelectServerInfo(Action callback = null)
    {
        string sqlMsg = $"SELECT id,kb,name,total,used,offline_grace FROM server_info";
        yield return StartCoroutine(link.ExecuteQuery(sqlMsg, (reader) =>
        {
            using (reader)
            {
                //存储状态到datarelay
                bool write = false;
                while (reader.Read())
                {
                    if (write)
                    {
                        Debug.LogError("ServerInfoError!");
                        return;
                    }
                    write = true;

                    DataRelay.ServerData dmm = new()
                    {
                        id = reader.GetInt16("id"),
                        kb = reader.GetString("kb"),
                        name = reader.GetString("name"),
                        total = reader.GetString("total"),
                        user = reader.GetString("used"),
                        offlineGrace = reader.GetInt32("offline_grace")
                    };
                    DataRelay.Ins.serverData = dmm;
                }
            }
            callback?.Invoke();
            Invoke(nameof(OnSelectUE), 0.2f);
        }));
    }

    /// <summary>
    /// 切换分队
    /// </summary>
    /// <param name="showDevicesID">设备们</param>
    /// <param name="teamId">分队号</param>
    /// <returns></returns>
    public IEnumerator SqlUpdateUserTeam(int[] showDevicesID, int teamId)
    {
        if (showDevicesID == null || showDevicesID.Length == 0)
        {
            yield break;
        }

        //创建临时数据
        for (int i = 0; i < showDevicesID.Length; i++)
        {
            for (int j = 0; j < DataRelay.Ins.deviceDataLength; j++)
            {
                if (showDevicesID[i] == DataRelay.Ins.deviceData[j].id)
                {
                    DataRelay.Ins.deviceData[j].pTeamNub = teamId;
                    break;
                }
            }
        }

        // 构建ID列表字符串，格式为：1,2,3,4
        string idList = string.Join(",", showDevicesID);

        // 生成SQL更新语句
        string sqlMsg = $@"UPDATE user_info SET team_id = {teamId} WHERE id IN ({idList})";

        yield return StartCoroutine(link.ExecuteUpdata(sqlMsg));
        //yield break;
    }
    /// <summary>
    /// 切换游戏内容
    /// </summary>
    /// <param name="showDevicesID">设备们</param>
    /// <param name="gameID">内容号</param>
    /// <returns></returns>
    public IEnumerator SqlUpdateUserGameID(int[] showDevicesID, int gameID)
    {
        if (showDevicesID == null || showDevicesID.Length == 0)
        {
            Debug.LogError("showDevicesID有误");
            yield break;
        }

        //创建临时数据
        for (int i = 0; i < showDevicesID.Length; i++)
        {
            for (int j = 0; j < DataRelay.Ins.deviceDataLength; j++)
            {
                if (showDevicesID[i] == DataRelay.Ins.deviceData[j].id)
                {
                    DataRelay.Ins.deviceData[j].pGameId = gameID;
                    DataRelay.Ins.deviceData[j].playType = DataRelay.PlayType.InSwitching;
                    DataRelay.Ins.deviceData[j].pPlayType = 2;
                    break;
                }
            }
        }

        // 构建ID列表字符串，格式为：1,2,3,4
        string idList = string.Join(",", showDevicesID);

        // 生成SQL更新语句
        string sqlMsg = $@"UPDATE user_info SET android_pname = {gameID}, play_type = 2 WHERE id IN ({idList})";

        yield return StartCoroutine(link.ExecuteUpdata(sqlMsg));
        //yield break;
    }
    public IEnumerator SqlUpdateUserStartGame(int[] showDevicesID)
    {
        if (showDevicesID == null || showDevicesID.Length == 0)
        {
            Debug.LogError("showDevicesID有误");
            yield break;
        }

        //创建临时数据
        for (int i = 0; i < showDevicesID.Length; i++)
        {
            for (int j = 0; j < DataRelay.Ins.deviceDataLength; j++)
            {
                if (showDevicesID[i] == DataRelay.Ins.deviceData[j].id)
                {
                    DataRelay.Ins.deviceData[j].playType = DataRelay.PlayType.Used;
                    DataRelay.Ins.deviceData[j].pPlayType = 1;
                    break;
                }
            }
        }

        // 构建ID列表字符串，格式为：1,2,3,4
        string idList = string.Join(",", showDevicesID);

        // 生成SQL更新语句
        string sqlMsg = $@"UPDATE user_info SET play_type = 1 WHERE id IN ({idList})";

        yield return StartCoroutine(link.ExecuteUpdata(sqlMsg));
    }

}
