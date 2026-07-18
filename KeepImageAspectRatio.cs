/***********************************
*    Description：保持Image组件图片原始宽高比，自适应目标宽高尺寸，常用于图片展示
*    Mountpoint：挂载在Image组件所在的GameObject上，自动获取Image和RectTransform
*    Date：2022.03
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image), typeof(RectTransform))]
public class KeepImageAspectRatio : MonoBehaviour
{
    // 目标宽度（如果优先适配宽度）
    public Vector2 imgObjMaxSize;

    public Image _image;
    public RectTransform _rectTransform;

    void Awake()
    {
        // 获取组件引用
        _image = GetComponent<Image>();
        _rectTransform = GetComponent<RectTransform>();
    }

    /// <summary>
    /// 核心逻辑：保持原始比例，适配目标宽/高
    /// </summary>
    public void AdjustImageSize()
    {
        // 确保图片的sprite已赋值
        if (_image.sprite == null)
        {
            Debug.LogError("Image组件没有绑定Sprite！", this);
            return;
        }
        Vector2 spriteSizeV2 = imgObjMaxSize;
        spriteSizeV2.x = imgObjMaxSize.y / _image.sprite.rect.height * _image.sprite.rect.width;
        if (spriteSizeV2.x > imgObjMaxSize.x)
        {
            spriteSizeV2.x = imgObjMaxSize.x;
            spriteSizeV2.y = imgObjMaxSize.x / _image.sprite.rect.width * _image.sprite.rect.height;
        }
        _rectTransform.sizeDelta = spriteSizeV2;
    }
}