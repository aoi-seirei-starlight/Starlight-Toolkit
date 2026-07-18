/***********************************
*    Description：物体持续旋转脚本，支持指定轴向和旋转速度（每秒圈数）
*    Mountpoint：挂载在需要持续旋转的物体上，启用rotateFlag并配置参数
*    Date：2021.12
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class rotate : MonoBehaviour
{
    public enum XYZ
    {
        x,
        y,
        z
    }
    public bool rotateFlag;
    [Header("每秒旋转圈数")]
    public float rotateNumber;
    [Header("初始方向")]
    public Vector3 rotation;
    [Header("轴向")]
    public XYZ xyz;

    // Start is called before the first frame update
    void Start()
    {

    }

    private float z;
    void Update()
    {
        if (rotateFlag)
        {
            z += Time.deltaTime * rotateNumber * 360;
            if (xyz == XYZ.x)
                rotation.x = z;
            else if (xyz == XYZ.y)
                rotation.y = z;
            else
                rotation.z = z;
            transform.localRotation = Quaternion.Euler(rotation);
        }
    }
    public void Play()
    {
        rotateFlag = true;
    }
    public void Pause()
    {
        rotateFlag = false;
    }
    public void Stop()
    {
        transform.localRotation = new Quaternion();
    }
}
