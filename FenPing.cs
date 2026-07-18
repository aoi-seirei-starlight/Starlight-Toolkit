/***********************************
*    Description：多屏幕分屏显示脚本，自动激活并设置所有可用显示器的分辨率
*    Mountpoint：挂载在场景中任意GameObject上，Awake时自动执行
*    Date：2022.06
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FenPing : MonoBehaviour
{
    //第一种
    private void Awake()
    {
        Screen.fullScreen = true;
        if (Display.displays.Length > 1)
        {
            Display.displays[1].Activate();
            Display.displays[1].SetRenderingResolution(Display.displays[1].systemWidth, Display.displays[1].systemHeight);
        }

        if (Display.displays.Length > 2)
        {
            Display.displays[2].Activate();
            Display.displays[2].SetRenderingResolution(Display.displays[2].systemWidth, Display.displays[2].systemHeight);
        }

        if (Display.displays.Length > 3)
        {
            Display.displays[3].Activate();
            Display.displays[3].SetRenderingResolution(Display.displays[3].systemWidth, Display.displays[3].systemHeight);
        }

        if (Display.displays.Length > 4)
        {
            Display.displays[4].Activate();
            Display.displays[4].SetRenderingResolution(Display.displays[4].systemWidth, Display.displays[4].systemHeight);
        }
    }
    //第二种
    //void Awake()
    // {
    //     for (int i = 0; i < Display.displays.Length; i++)
    //     {
    //         Display.displays[i].Activate();
    //         Screen.SetResolution(Display.displays[i].renderingWidth, Display.displays[i].renderingHeight, true);
    //     }
    // }

}