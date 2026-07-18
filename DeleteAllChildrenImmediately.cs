/***********************************
*    Description：通用工具方法，立即删除目标Transform下的所有子物体，采用反向遍历避免索引错乱
*    Mountpoint：直接调用DeleteAllChildrenImmediately.Work(transform)静态方法
*    Date：2022.03
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DeleteAllChildrenImmediately : MonoBehaviour
{
    /// <summary>
    /// 通用工具方法：立即删除目标物体的所有子物体
    /// </summary>
    /// <param name="targetObj">需要清空子物体的目标物体（可为null，内部做容错）</param>
    public static void Work(Transform targetObj)
    {
        if (targetObj == null)
        {
            return;
        }

        // 反向遍历子物体（正向遍历删除会导致索引错乱，反向遍历更安全）
        for (int i = targetObj.childCount - 1; i >= 0; i--)
        {
            Transform childTrans = targetObj.GetChild(i);
            // 立即销毁子物体（场景内/预制体实例均适用）
            Object.Destroy(childTrans.gameObject);
        }
    }
}
