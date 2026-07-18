/***********************************
*    Description：通过方法名设置Animator组件的Bool参数值，提供SetBoolTrue和SetBoolFalse两个公开方法
*    Mountpoint：挂载在包含Animator组件的物体上，或手动赋值animator
*    Date：2021.11
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AnimatorSetParameters : MonoBehaviour
{
    public Animator animator;
    private void Awake()
    {
        if (animator == null)
        {
            animator = gameObject.GetComponent<Animator>();
        }
    }

    public void SetBoolTrue(string name)
    {
        animator.SetBool(name, true);
    }
    public void SetBoolFalse(string name)
    {
        animator.SetBool(name, false);
    }
}
