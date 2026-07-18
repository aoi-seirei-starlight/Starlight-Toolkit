/***********************************
*    Description：从文件路径读取图片并转换为Texture2D的工具类，支持从StreamingAssets异步加载Sprite
*    Mountpoint：挂载在任意GameObject上，调用GetTextureByIO等方法
*    Date：2022.01
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("GameTool/Get Sprite")]
public class GetSprite : MonoBehaviour
{
    /// <summary>
    /// 从文件获取Texture2D
    /// </summary>
    /// <param name="UIPath">文件地址</param>
    /// <returns>图片Texture2D</returns>
    public static Texture2D GetTextureByIO(string UIPath)
    {
        byte[] ImgByte = ReturnImgByte(UIPath);
        if (ImgByte == null)
        {
            return null;
        }
        Texture2D texture2D = new Texture2D(1080, 1920);

        texture2D.LoadImage(ImgByte);
        return texture2D;
    }

    /// <summary>
    /// 从文件获取比特值
    /// </summary>
    /// <param name="UIPath">文件地址</param>
    /// <returns>图片比特</returns>
    private static byte[] ReturnImgByte(string UIPath)
    {
        FileStream fs;
        try
        {
            fs = new FileStream(UIPath, FileMode.Open);
        }
        catch (System.Exception)
        {
            return null;
            throw;
        }

        byte[] imgByte = new byte[fs.Length];
        fs.Read(imgByte, 0, imgByte.Length);
        fs.Close();
        return imgByte;
    }

    /// <summary>
    /// Texture2D转Sprite
    /// </summary>
    /// <param name="t">Texture2D</param>
    /// <returns>Sprite</returns>
    public static Sprite TextureToSprite(Texture2D t)
    {
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
    }

    /// <summary>
    /// 获取文件夹内文件夹数量
    /// </summary>
    /// <param name="path">文件夹地址</param>
    /// <returns>文件夹数量</returns>
    public static int GetFolderCount(string path)
    {
        if (!Directory.Exists(path))
        {
            Debug.LogError($"Directory {path} does not exist.");
            return 0;
        }
        DirectoryInfo directoryInfo = new DirectoryInfo(path);
        return directoryInfo.GetDirectories().Length;
    }

    /// <summary>
    /// 获取文件夹内指定类型文件数量
    /// </summary>
    /// <param name="path">文件夹地址</param>
    /// <param name="type">文件类型</param>
    /// <returns>文件数量</returns>
    public static int GetFileCount(string path, string type)
    {
        if (!Directory.Exists(path))
        {
            Debug.LogError($"Directory {path} does not exist.");
            return 0;
        }
        string[] detailsFile = Directory.GetFiles(path);
        int detailsImgLength = 0;
        for (int j = 0; j < detailsFile.Length; j++)
        {
            if (detailsFile[j].EndsWith(type))
            {
                detailsImgLength++;
            }
        }
        return detailsImgLength;
    }
    
    /// <summary>
    /// 获取指定类型图片 从文件夹
    /// </summary>
    /// <param name="folderName">文件夹地址</param>
    /// <param name="imgType">图片格式</param>
    /// <param name="imgTypes">图片格式（单格式优先）</param>
    /// <returns>图片组</returns>
    public static Sprite[] GetSpriteInFolder(string folderName, string imgType = ".jpg", string[] imgTypes = null, int nameSplitIndex = 1)
    {
        //详细图片
        string[] detailsFile = Directory.GetFiles(folderName);
        string[] detailsFileImg = new string[detailsFile.Length];
        int detailsImgLength = 0;
        if (imgTypes == null || imgTypes.Length <= 0)
        {
            imgTypes = new string[1];
            imgTypes[0] = imgType;
        }
        for (int i = 0; i < detailsFile.Length; i++)
        {
            for (int j = 0; j < imgTypes.Length; j++)
            {
                if (detailsFile[i].EndsWith(imgTypes[j]))
                {
                    detailsFileImg[detailsImgLength] = detailsFile[i];
                    detailsImgLength++;
                }
            }
        }
        Sprite[] sprites = new Sprite[detailsImgLength];
        for (int i = 0; i < detailsImgLength; i++)
        {
            sprites[i] = TextureToSprite(GetTextureByIO(detailsFileImg[i]));
            string[] splitList = new string[0];
            try
            {
                splitList = Path.GetFileName(detailsFileImg[i]).Split(new char[] { '-', '.' });
            }
            catch
            {
                sprites[i].name = Path.GetFileName(detailsFileImg[i]);
                Debug.LogError("图片文件名称不符合规定" + detailsFileImg[i]);
            }
            sprites[i].name = splitList.Length > 2 ? splitList[nameSplitIndex] : splitList[0];
        }
        return sprites;
    }
    
    /// <summary>
    /// 保持 Image 长宽比，调整到“宽度等于 maxSize.x 或高度等于 maxSize.y”（撑满一边，另一边适配）
    /// </summary>
    /// <param name="targetImg">目标 Image</param>
    /// <param name="maxSize">指定的最大尺寸（最终宽度=maxSize.x 或 高度=maxSize.y）</param>
    public static void ResizeImageWithAspectRatio_Crop(Image targetImg, Vector2 maxSize)
    {
        // 获取 Sprite 原始宽高（基于真实像素尺寸，确保比例准确）
        float originalWidth = targetImg.sprite.rect.width;
        float originalHeight = targetImg.sprite.rect.height;
        float originalRatio = originalWidth / originalHeight; // 原始宽高比（宽/高）

        float finalWidth, finalHeight;
        if (originalWidth >= originalHeight)
        {
            finalHeight = maxSize.y;
            finalWidth = finalHeight * originalRatio;
        }
        else
        {
            finalWidth = maxSize.x;
            finalHeight = finalWidth / originalRatio;
        }

        // 应用最终尺寸到 Image（UI 组件通过 sizeDelta 设置尺寸）
        targetImg.rectTransform.sizeDelta = new Vector2(finalWidth, finalHeight);
    }
    
    /// <summary>
    /// 保持 Image 长宽比，调整到最大允许尺寸内
    /// </summary>
    /// <param name="targetImg">目标 Image</param>
    /// <param name="maxSize">最大允许尺寸</param>
    public static void ResizeImageWithAspectRatio_Stretch(Image targetImg, Vector2 maxSize)
    {
        // 获取 Image 原始 Sprite 的宽高比（关键：基于 Sprite 真实尺寸，而非当前 Image 尺寸）
        float originalRatio = targetImg.sprite.rect.width / targetImg.sprite.rect.height;

        // 计算“宽度缩放比”和“高度缩放比”（当前最大尺寸 / 原始尺寸）
        float scaleX = maxSize.x / targetImg.sprite.rect.width;
        float scaleY = maxSize.y / targetImg.sprite.rect.height;

        // 取最小缩放比（确保不超出最大尺寸，同时保持宽高比）
        float finalScale = Mathf.Min(scaleX, scaleY);

        // 计算最终尺寸（原始尺寸 × 最终缩放比）
        float finalWidth = targetImg.sprite.rect.width * finalScale;
        float finalHeight = targetImg.sprite.rect.height * finalScale;

        // 应用尺寸到 Image（注意：Image 的 rectTransform 尺寸需通过 sizeDelta 设置）
        targetImg.rectTransform.sizeDelta = new Vector2(finalWidth, finalHeight);
    }
}
