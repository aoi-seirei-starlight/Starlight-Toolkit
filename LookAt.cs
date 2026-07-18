/***********************************
*    Description：面向目标脚本，支持锁定轴向和角度限制，可自动面向主摄像机
*    Mountpoint：挂载在需要面向目标的物体上，设置lookAtTo或启用autoLookAtMainCamera
*    Date：2022.02
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LookAt : MonoBehaviour
{
    public bool autoLookAtMainCamera;
    public Transform lookAtTo;
    public bool lockX;
    public Vector2 limiterX = new(-180, 180);
    public bool lockY;
    public Vector2 limiterY = new(-180, 180);
    public bool lockZ;
    public Vector2 limiterZ = new(-180, 180);
    private void Awake()
    {
        if (!lookAtTo && autoLookAtMainCamera)
        {
            lookAtTo = Camera.main.transform;
        }
    }
    void Update()
    {
        if (lookAtTo)
        {
            transform.LookAt(lookAtTo, Vector3.up);
            Vector3 v3 = transform.localRotation.eulerAngles;

            // 将角度转换为 -180 到 180 的范围
            v3.x = WrapAngle(v3.x);
            v3.y = WrapAngle(v3.y);
            v3.z = WrapAngle(v3.z);

            // 限制每个轴的旋转角度
            v3.x = Mathf.Clamp(v3.x, limiterX.x, limiterX.y);
            v3.y = Mathf.Clamp(v3.y, limiterY.x, limiterY.y);
            v3.z = Mathf.Clamp(v3.z, limiterZ.x, limiterZ.y);

            // 轴屏蔽
            if (lockX)
                v3.x = 0;
            if (lockY)
                v3.y = 0;
            if (lockZ)
                v3.z = 0;

            // 将限制后的欧拉角重新赋值给物体
            transform.rotation = Quaternion.Euler(v3);
        }
    }

    // 将角度转换为 -180 到 180 的范围
    private float WrapAngle(float angle)
    {
        angle %= 360;
        if (angle > 180)
        {
            angle -= 360;
        }
        return angle;
    }
}
