/***********************************
*    Description：TextMeshPro文本自适应大小脚本，根据文本内容自动调整宽高，支持实时检测
*    Mountpoint：挂载在包含TextMeshProUGUI组件的物体上，配置最小/最大宽高
*    Date：2022.02
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[AddComponentMenu("GameTool/Tmp Self_adaption")]
public class TmpSelf_adaption : MonoBehaviour
{
    public bool Test;
    public bool realTimeFlag;
    //Text最小/最大宽度
    public int textSizeMinWidth = 0;
    public int textSizeMaxWidth = 500;

    public int textSizeMinHight = 0;
    public int textSizeMaxHight = 500;
    public RectTransform parentChangeObj;
    public Vector2 Margins;

    //private void Update()
    //{
    //    SetSize(gameObject.GetComponent<TextMeshProUGUI>());
    //}
    private void Awake()
    {
        if (Test)
        {
            SetSize();
        }
    }
    private void Update()
    {
        if (realTimeFlag)
        {
            SetSize();
        }
    }
    public void SetSize()
    {
        SetSize(gameObject.GetComponent<TextMeshProUGUI>());
    }
    public void SetSize(float delayTime)
    {
        Invoke("SetSize", delayTime);
    }
    public void SetSize(TextMeshProUGUI targetText)
    {
        if (targetText == null)
            return;

        //宽度缩放，高度不变
        if (targetText.preferredWidth <= textSizeMaxWidth)
        {
            Vector2 v2 = targetText.rectTransform.sizeDelta;
            v2 = new Vector2(targetText.preferredWidth, targetText.preferredHeight);
            if (v2.x < textSizeMinWidth)
            {
                v2.x = textSizeMinWidth;
            }
            if (v2.y < textSizeMinHight)
            {
                v2.y = textSizeMinHight;
            }
            targetText.rectTransform.sizeDelta = v2;
            if (parentChangeObj != null)
            {
                v2.x += Margins.x;
                v2.y += Margins.y;
                parentChangeObj.sizeDelta = v2;
            }
            return;
        }

        if (targetText.preferredHeight <= textSizeMaxHight)
        {
            Vector2 v2 = targetText.rectTransform.sizeDelta;
            v2 = new Vector2(targetText.rectTransform.sizeDelta.x, targetText.preferredHeight);
            if (v2.x < textSizeMinWidth)
            {
                v2.x = textSizeMinWidth;
            }
            if (v2.y < textSizeMinHight)
            {
                v2.y = textSizeMinHight;
            }
            targetText.rectTransform.sizeDelta = v2;
            if (parentChangeObj != null)
            {
                v2.x += Margins.x;
                v2.y += Margins.y;
                parentChangeObj.sizeDelta = v2;
            }
            return;
        }

        targetText.rectTransform.sizeDelta = new Vector2(textSizeMaxWidth+50, textSizeMaxHight);
        if (parentChangeObj != null)
        {
            parentChangeObj.sizeDelta = new Vector2(textSizeMaxWidth+50, textSizeMaxHight);
        }
    }
}

