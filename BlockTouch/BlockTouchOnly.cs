/***********************************
*    Description：触摸拦截提示单体，显示拦截提示文本并自动调整文本大小
*    Mountpoint：由BlockTouchCtl动态实例化，挂载在提示预制体上
*    Date：2022.04
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class BlockTouchOnly : MonoBehaviour
{
    public TMP_Text text;
    public void Init(string msg)
    {
        text.text = msg;
        text.GetComponent<TmpSelf_adaption>().SetSize();
    }
    public void Close()
    {
        Destroy(gameObject);
    }
}
