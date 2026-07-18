/***********************************
*    Description：计时等待脚本，到达指定时间后触发UnityEvent回调，支持点击启动和函数启动
*    Mountpoint：挂载在任意GameObject上，设置目标等待时间和启动方式
*    Date：2022.01
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[AddComponentMenu("GameTool/Standby Ctl")]
public class StandbyCtl : MonoBehaviour
{
    public enum StartType
    {
        Click,
        Function
    }

    [Header("运行状态")]
    public bool run;
    [Header("目标等待")]
    public float targetTime;
    public StartType startType;
    public UnityEvent standbyUE;

    public float thisTime = -1;

    public bool Run { get => run; set => run = value; }

    private void Update()
    {
        if (!run)
        {
            return;
        }
        if (Input.GetMouseButtonDown(0) && (thisTime >= 0 || startType == StartType.Click))
        {
            thisTime = 0;
        }
        if (thisTime >= 0)
        {
            thisTime += Time.deltaTime;
            if (thisTime >= targetTime)
            {
                thisTime = -1;
                if (standbyUE != null)
                {
                    standbyUE.Invoke();
                }
            }
        }
    }
    public void StandbyEnd()
    {
        thisTime = 0;
    }
    public void StandbyStart()
    {
        thisTime = -1;
        standbyUE.Invoke();
    }
}
