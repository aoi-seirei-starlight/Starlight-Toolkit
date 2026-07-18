/***********************************
*    Description：Unity主线程调度器，用于将子线程的回调操作分发到主线程执行
*    Mountpoint：自动创建单例实例，通过UnityMainThreadDispatcher.Instance.Enqueue调用
*    Date：2022.09
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using UnityEngine;
using System;
using System.Collections;

/// <summary>
/// Unity主线程调度器（用于异步回调切主线程）
/// 可复用至任意需要线程切换的项目
/// </summary>
public class UnityMainThreadDispatcher : MonoBehaviour
{
    private static UnityMainThreadDispatcher _instance;
    public static UnityMainThreadDispatcher Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<UnityMainThreadDispatcher>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("UnityMainThreadDispatcher");
                    _instance = go.AddComponent<UnityMainThreadDispatcher>();
                    DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
    }

    private readonly Queue _actionQueue = new Queue();
    private readonly object _lockObj = new object();

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        lock (_lockObj)
        {
            while (_actionQueue.Count > 0)
            {
                Action action = _actionQueue.Dequeue() as Action;
                action?.Invoke();
            }
        }
    }

    /// <summary>
    /// 将操作入队，在主线程执行
    /// </summary>
    /// <param name="action">要执行的方法</param>
    public void Enqueue(Action action)
    {
        lock (_lockObj)
        {
            _actionQueue.Enqueue(action);
        }
    }
}