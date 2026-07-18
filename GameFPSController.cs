/***********************************
*    Description：帧率控制器，设置目标帧率并支持运行时动态修改
*    Mountpoint：挂载在场景中任意GameObject上，设置targetFPS即可
*    Date：2021.12
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameFPSController : MonoBehaviour
{
    public int targetFPS;
    private void Awake()
    {
        Application.targetFrameRate = targetFPS;
    }
    public void ChangeFPS(int targetFPS)
    {
        Application.targetFrameRate = targetFPS;
        Debug.Log("设置FPS：" + targetFPS);
    }
}
