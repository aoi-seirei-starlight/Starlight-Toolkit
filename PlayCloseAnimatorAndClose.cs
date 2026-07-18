/***********************************
*    Description：播放关闭动画后执行关闭操作的脚本，支持延时自动播放和完成回调
*    Mountpoint：挂载在需要播放关闭动画的物体上，配置Animator和关闭方式
*    Date：2021.11
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class PlayCloseAnimatorAndClose : MonoBehaviour
{
    public enum CloseType
    {
        Close,
        SetActive,
        DoNothing
    }
    public enum CtlType
    {
        play,
        parameters
    }
    public float autoPlayTime = 0;
    public Vector2 autoPlayTimeRandom;
    public bool playCloseAnimat = true;
    public CloseType closeType;
    public GameObject closeObj;
    public Animator closeAnimator;
    public CtlType closeAnimatorCtlType;
    public UnityEvent onCompleteEvent;
    [SerializeField]
    private float currentTime = -1;
    private float targetTime;

    public float PlayTIme { get => currentTime; }

    void Start()
    {
        if (closeObj == null)
        {
            closeObj = gameObject;
        }
        if (closeAnimator == null)
        {
            closeAnimator = GetComponent<Animator>();
        }
        if (autoPlayTime > 0)
        {
            if (autoPlayTimeRandom.x > 0 && autoPlayTimeRandom.y > 0 && autoPlayTimeRandom.x < autoPlayTimeRandom.y)
            {
                float renge = Random.Range(autoPlayTimeRandom.x, autoPlayTimeRandom.y);
                autoPlayTime = renge;
            }
            Play(autoPlayTime);
        }
    }
    void Update()
    {
        if (currentTime >= 0)
        {
            currentTime += Time.deltaTime;
            if (currentTime >= targetTime)
            {
                currentTime = -1;
                if (onCompleteEvent != null)
                {
                    onCompleteEvent.Invoke();
                }
                switch (closeType)
                {
                    case CloseType.Close:
                        Destroy(closeObj);
                        Resources.UnloadUnusedAssets();
                        break;
                    case CloseType.SetActive:
                        closeObj.SetActive(false);
                        break;
                    case CloseType.DoNothing:
                    default:
                        break;
                }
            }
        }
    }
    public void Play(float targetTime)
    {
        this.targetTime = targetTime;
        if (playCloseAnimat)
        {
            switch (closeAnimatorCtlType)
            {
                case CtlType.play:
                    closeAnimator.Play("Close");
                    break;
                case CtlType.parameters:
                    closeAnimator.SetBool("Open",false);
                    break;
                default:
                    break;
            }
        }
        currentTime = 0;
    }
    public void Intercept()
    {
        currentTime = -1;
    }
    public void SetCloseObjActiveFalse()
    {
        closeObj.SetActive(false);
    }
}
