/***********************************
*    Description：在Scene视图中绘制圆形辅助线，支持XYZ轴向选择和编辑器模式下实时显示
*    Mountpoint：挂载在需要绘制圆形辅助线的物体上，启用show开关
*    Date：2022.03
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[AddComponentMenu("GameTool/SceneDraw/"+nameof(SceneDrawCircle))]
[ExecuteInEditMode]
public class SceneDrawCircle : MonoBehaviour
{
    public bool show;
    public float size = 1; // 半径大小
    [Range(3,100)]
    public int lineLength = 10;
    public bool localRotation;
    public bool x;
    public bool y;
    public bool z;

    private void Update()
    {
        if (!show)
        {
            return;
        }
        Quaternion initialRotation = localRotation ? transform.rotation : Quaternion.identity;
        if (x)
        {
            DrawCircle(transform.position, initialRotation * Vector3.forward * size, initialRotation * Vector3.right, Color.red);
        }

        if (y)
        {
            DrawCircle(transform.position, initialRotation * Vector3.right * size, initialRotation * Vector3.up, Color.green);
        }

        if (z)
        {
            DrawCircle(transform.position, initialRotation * Vector3.right * size, initialRotation * Vector3.forward, Color.blue);
        }
    }
    /// <summary>
    /// 在scene窗口画一个圆
    /// </summary>
    /// <param name="position">圆心</param>
    /// <param name="vector">第一个点的位置</param>
    /// <param name="axis">轴</param>
    /// <param name="color">颜色</param>
    public void DrawCircle(Vector3 position, Vector3 vector, Vector3 axis, Color color)
    {
        Debug.DrawLine(position, position + axis, color);
        float angle = 0;
        Vector3 lestRotatedVector = vector + position;
        for (int i = 0; i < lineLength; i++)
        {
            Quaternion q = Quaternion.AngleAxis(angle += 360f / lineLength, axis);
            Matrix4x4 matrix = Matrix4x4.TRS(Vector3.zero, q, Vector3.one);
            Vector3 newRotatedVector = position + matrix.MultiplyPoint(vector);

            Debug.DrawLine(lestRotatedVector, lestRotatedVector = newRotatedVector, color,0,true);
        }
    }
}

