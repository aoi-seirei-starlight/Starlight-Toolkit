/***********************************
*    Description：触摸拦截控制器，在指定时间内阻止用户操作并显示提示信息，防止误触
*    Mountpoint：挂载在场景中任意GameObject上，通过BlockTouch方法调用
*    Date：2022.04
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BlockTouchCtl: MonoBehaviour
{
    [SerializeField] private bool work = true;
    [SerializeField] private float DefaultBlockingTime = 0.5f;
    [SerializeField] private string Defaultmsg = "程序正在逐步运行，请稍后再操作";
    [SerializeField] private GameObject promptPrefab;
    [SerializeField] private Transform promptParent;

    private float m_Time;
    private List<BlockTouchOnly> promptOnlyCtls = new List<BlockTouchOnly>();


    void Update()
    {
        if (m_Time > 0 && Time.time > m_Time)
        {
            m_Time = -1;
            for(int i = 0; i < promptOnlyCtls.Count; i++)
            {
                Destroy(promptOnlyCtls[i].gameObject);
            }
            promptOnlyCtls.Clear();
        }
    }
    public void BlockTouch()
    {
        BlockTouch(DefaultBlockingTime);
    }
    public void BlockTouch(float duration, string msg = "")
    {
        if (!work)
        {
            return;
        }
        float time = Time.time + duration;
        if (time > m_Time)
        {
            m_Time = time;
        }

        if(msg != null && msg != "")
        {
            ShowPrompt(msg);
        }
        else
        {
            ShowPrompt(Defaultmsg);
        }
    }
    private void ShowPrompt(string msg)
    {
        GameObject go = Instantiate(promptPrefab, promptParent);
        BlockTouchOnly bto = go.GetComponent<BlockTouchOnly>();
        promptOnlyCtls.Add(bto);
        bto.Init(msg);
    }
}
