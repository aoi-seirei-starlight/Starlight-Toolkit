/***********************************
*    Description：ScrollRect翻页吸附脚本，支持横向/纵向滚动、自动计算页数、翻页按钮和吸附动画
*    Mountpoint：挂载在包含ScrollRect组件的物体上（自动添加），配置每页尺寸
*    Date：2022.06
*    Version：1.0
*    Author：aoi-seirei-starlight|蓝灵星光
***********************************/
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.VisualScripting;
using UnityEngine.Events;
using System;
using System.Reflection;
using System.Collections;

[RequireComponent(typeof(ScrollRect))]
public class ScrollSnap : MonoBehaviour, IEndDragHandler, IDragHandler
{
    [Header("核心配置")]
    [Tooltip("滚动方向（Horizontal=横向，Vertical=纵向）")]
    public ScrollDirection scrollDirection = ScrollDirection.Horizontal;
    [Tooltip("每页的尺寸（横向=宽度，纵向=高度，包含间距，必填！）")]
    public float pageSize = 300f;
    [Tooltip("吸附动画的速度")]
    public float snapSpeed = 10f;
    [Tooltip("触发翻页的最小拖动距离（像素）")]
    public float dragThreshold = 100f;

    [Header("页数设置（二选一）")]
    [Tooltip("是否自动计算总页数（推荐开启）")]
    public bool autoCalculateTotalPages = true;
    [Tooltip("手动设置总页数（自动计算失效时填）")]
    public int manualTotalPages = 1;

    [Header("翻页按钮（可选）")]
    public Button btnToNext; // 横向=下一页（右），纵向=下一页（下）
    public Button btnToPrev; // 横向=上一页（左），纵向=上一页（上）

    [Header("负一、加一屏启动申请")]
    public bool minusOneEventIsSet;
    public UnityEvent minusOneEvent;
    public bool additionalOneEventIsSet;
    public UnityEvent additionalOneEvent;

    [Header("调试参数（只读）")]
    [SerializeField] private int currentPage = 0;
    [SerializeField] private int totalPages = 1;

    private ScrollRect scrollRect;
    private RectTransform contentRect;
    private RectTransform viewportRect;
    private Vector2 targetPosition;
    private bool isSnapping = false;
    private Vector2 dragStartScreenPos;

    /// <summary>
    /// 滚动方向枚举
    /// </summary>
    public enum ScrollDirection
    {
        Horizontal, // 横向滚动
        Vertical    // 纵向滚动
    }

    /// <summary>
    /// 总页数外部访问属性
    /// </summary>
    public int TotalPages { get => totalPages; set => totalPages = value; }

    private void Awake()
    {
        // 获取ScrollRect核心组件引用
        scrollRect = GetComponent<ScrollRect>();
        contentRect = scrollRect.content;
        viewportRect = scrollRect.viewport;

        // 初始化滚动方向相关配置
        InitScrollDirectionConfig();

        // 设置初始锚点位置
        targetPosition = scrollDirection == ScrollDirection.Horizontal
            ? new Vector2(0, contentRect.anchoredPosition.y)
            : new Vector2(contentRect.anchoredPosition.x, 0);
        contentRect.anchoredPosition = targetPosition;

        // 注册翻页按钮点击事件
        if (btnToNext != null)
        {
            btnToNext.onClick.AddListener(NextPage);
        }
        if (btnToPrev != null)
        {
            btnToPrev.onClick.AddListener(PrevPage);
        }
    }

    /// <summary>
    /// 根据滚动方向初始化ScrollRect基础配置
    /// </summary>
    private void InitScrollDirectionConfig()
    {
        scrollRect.inertia = false;
        scrollRect.movementType = ScrollRect.MovementType.Unrestricted;

        // 开启对应方向的滚动，关闭另一方向
        if (scrollDirection == ScrollDirection.Horizontal)
        {
            scrollRect.horizontal = true;
            scrollRect.vertical = false;
        }
        else
        {
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
        }
    }

    private void Start()
    {
        // 延迟计算总页数，确保UI布局完全加载
        Invoke(nameof(CalculateTotalPages), 0.2f);
    }

    private void Update()
    {
        // 吸附动画：插值移动到目标位置
        if (isSnapping)
        {
            contentRect.anchoredPosition = Vector2.Lerp(
                contentRect.anchoredPosition,
                targetPosition,
                Time.deltaTime * snapSpeed
            );

            // 吸附完成判定：距离小于阈值时停止插值
            if (Vector2.Distance(contentRect.anchoredPosition, targetPosition) < 0.1f)
            {
                contentRect.anchoredPosition = targetPosition;
                isSnapping = false;
                // 更新翻页按钮显隐状态
                CheckPageButtonActive();
            }
        }
    }

    /// <summary>
    /// 拖动过程中触发：停止吸附动画，记录拖动起始位置
    /// </summary>
    public void OnDrag(PointerEventData eventData)
    {
        isSnapping = false;
        if (eventData.dragging && dragStartScreenPos == Vector2.zero)
        {
            dragStartScreenPos = Input.mousePosition;
        }
    }

    /// <summary>
    /// 拖动结束时触发：判断翻页方向并计算目标位置
    /// </summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        Vector2 dragEndScreenPos = Input.mousePosition;
        float dragDelta = 0;

        // 根据滚动方向计算拖动偏移量
        if (scrollDirection == ScrollDirection.Horizontal)
        {
            dragDelta = dragEndScreenPos.x - dragStartScreenPos.x;
        }
        else
        {
            dragDelta = dragEndScreenPos.y - dragStartScreenPos.y;
        }

        // 拖动距离超过阈值时判定翻页方向
        if (Mathf.Abs(dragDelta) > dragThreshold)
        {
            int pageIndex;

            if (scrollDirection == ScrollDirection.Horizontal)
            {
                // 横向：左拖下一页，右拖上一页
                pageIndex = dragDelta < 0 ? currentPage + 1 : currentPage - 1;
            }
            else
            {
                // 纵向：下拖上一页，上拖下一页
                pageIndex = dragDelta < 0 ? currentPage - 1 : currentPage + 1;
            }

            if (pageIndex < 0)
            {
                // 检查并执行负一页面回调
                CheckAndExecuteEvent_MinusOne();
            }
            else if (pageIndex >= totalPages)
            {
                // 检查并执行加一页面回调
                CheckAndExecuteEvent_AdditionalOne();
            }
            else
            {
                currentPage = pageIndex;
                // 更新目标位置
                UpdateTargetPosition();
                // 更新翻页按钮显隐状态
                CheckPageButtonActive();
            }
        }
        // 启动吸附动画
        isSnapping = true;
        dragStartScreenPos = Vector2.zero;
    }

    /// <summary>
    /// 根据当前页码和滚动方向计算Content目标锚点位置
    /// </summary>
    private void UpdateTargetPosition()
    {
        if (scrollDirection == ScrollDirection.Horizontal)
        {
            // 横向：页数增大，X轴负数增大（向左移动）
            targetPosition = new Vector2(-currentPage * pageSize, contentRect.anchoredPosition.y);
        }
        else
        {
            // 纵向：页数增大，Y轴正数增大（向下移动）
            targetPosition = new Vector2(contentRect.anchoredPosition.x, currentPage * pageSize);
        }
    }

    /// <summary>
    /// 计算总页数：自动模式下根据Content尺寸和页尺寸计算，手动模式下直接取设定值
    /// 编辑器右键可手动触发刷新
    /// </summary>
    [ContextMenu("强制刷新总页数")]
    public void CalculateTotalPages()
    {
        if (!autoCalculateTotalPages)
        {
            totalPages = manualTotalPages;
            return;
        }

        if (contentRect == null || pageSize <= 0)
        {
            totalPages = 1;
            return;
        }

        // 强制刷新UI布局，确保尺寸计算准确
        LayoutRebuilder.ForceRebuildLayoutImmediate(viewportRect);
        LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        Canvas.ForceUpdateCanvases();

        // 根据滚动方向获取Content的总尺寸
        float contentTotalSize = 0;
        if (scrollDirection == ScrollDirection.Horizontal)
        {
            contentTotalSize = !Mathf.Approximately(contentRect.rect.width, 0)
                ? contentRect.rect.width
                : (!Mathf.Approximately(contentRect.sizeDelta.x, 0) ? contentRect.sizeDelta.x : CalculateContentSizeByChildren());
        }
        else
        {
            contentTotalSize = !Mathf.Approximately(contentRect.rect.height, 0)
                ? contentRect.rect.height
                : (!Mathf.Approximately(contentRect.sizeDelta.y, 0) ? contentRect.sizeDelta.y : CalculateContentSizeByChildren());
        }

        // 向上取整计算总页数，避免出现半页
        totalPages = contentTotalSize > 0 && pageSize > 0
            ? Mathf.Max(1, Mathf.CeilToInt(contentTotalSize / pageSize))
            : 1;

        // 修正当前页码，防止越界
        currentPage = Mathf.Clamp(currentPage, 0, totalPages - 1);
        // 重新定位到当前页
        UpdateTargetPosition();
        contentRect.anchoredPosition = targetPosition;
        // 更新翻页按钮状态
        CheckPageButtonActive();
    }

    /// <summary>
    /// 手动遍历Content子物体计算总尺寸，包含布局组的间距和边距
    /// </summary>
    private float CalculateContentSizeByChildren()
    {
        float totalSize = 0;
        if (contentRect.childCount == 0) return 0;

        // 获取布局组组件的间距和边距
        LayoutGroup layoutGroup = contentRect.GetComponent<LayoutGroup>();
        float spacing = layoutGroup != null ? (scrollDirection == ScrollDirection.Horizontal
            ? (layoutGroup as HorizontalLayoutGroup)?.spacing ?? 0
            : (layoutGroup as VerticalLayoutGroup)?.spacing ?? 0) : 0;

        float paddingStart = layoutGroup != null ? (scrollDirection == ScrollDirection.Horizontal
            ? layoutGroup.padding.left
            : layoutGroup.padding.top) : 0;

        float paddingEnd = layoutGroup != null ? (scrollDirection == ScrollDirection.Horizontal
            ? layoutGroup.padding.right
            : layoutGroup.padding.bottom) : 0;

        // 累加所有子物体的尺寸和间距
        for (int i = 0; i < contentRect.childCount; i++)
        {
            RectTransform child = contentRect.GetChild(i) as RectTransform;
            if (child == null) continue;

            LayoutRebuilder.ForceRebuildLayoutImmediate(child);
            totalSize += scrollDirection == ScrollDirection.Horizontal
                ? child.rect.width
                : child.rect.height;

            // 最后一个子物体不加间距
            if (i < contentRect.childCount - 1)
            {
                totalSize += spacing;
            }
        }

        // 加上布局组的边距
        totalSize += paddingStart + paddingEnd;
        return totalSize;
    }

    /// <summary>
    /// 检查并更新翻页按钮的显隐状态：第一页隐藏上一页按钮，最后一页隐藏下一页按钮
    /// </summary>
    private void CheckPageButtonActive()
    {
        btnToNext?.gameObject.SetActive(additionalOneEventIsSet || (currentPage < totalPages - 1));
        btnToPrev?.gameObject.SetActive(minusOneEventIsSet || (currentPage > 0));
    }

    /// <summary>
    /// 动态添加列表项后调用：延迟刷新总页数，确保布局更新完成
    /// </summary>
    public void RefreshAfterAddItem()
    {
        Invoke(nameof(CalculateTotalPages), 0.1f);
    }

    /// <summary>
    /// 手动跳转到指定页码，自动触发吸附动画
    /// </summary>
    public void JumpToPage(int pageIndex)
    {
        if (pageIndex < 0)
        {
            // 检查并执行负一页面回调
            CheckAndExecuteEvent_MinusOne();
        }
        else if (pageIndex >= totalPages)
        {
            // 检查并执行加一页面回调
            CheckAndExecuteEvent_AdditionalOne();
        }
        else
        {
            // 增减页码
            currentPage = Mathf.Clamp(pageIndex, 0, totalPages - 1);
            // 更新目标位置
            UpdateTargetPosition();
            // 更新翻页按钮显隐状态
            CheckPageButtonActive();
            // 启动吸附动画
            isSnapping = true;
        }
    }

    /// <summary>
    /// 跳转到下一页
    /// </summary>
    public void NextPage()
    {
        if (!isSnapping)
        {
            JumpToPage(currentPage + 1);
        }
    }

    /// <summary>
    /// 跳转到上一页
    /// </summary>
    public void PrevPage()
    {
        if (!isSnapping)
        {
            JumpToPage(currentPage - 1);
        }
    }

    /// <summary>
    /// 跳转到第一页（编辑器右键可用）
    /// </summary>
    [ContextMenu("跳转到第一页")]
    private void JumpToFirstPage() => JumpToPage(0);

    /// <summary>
    /// 跳转到最后一页（编辑器右键可用）
    /// </summary>
    [ContextMenu("跳转到最后一页")]
    private void JumpToLastPage() => JumpToPage(totalPages - 1);

    /// <summary>
    /// 运行时动态切换滚动方向，切换后自动刷新页数并跳转到第一页
    /// </summary>
    public void ChangeScrollDirection(ScrollDirection newDirection)
    {
        scrollDirection = newDirection;
        InitScrollDirectionConfig();
        CalculateTotalPages();
        JumpToFirstPage();
    }
    /// <summary>
    /// 检查并执行加一页面回调
    /// </summary>
    public void CheckAndExecuteEvent_AdditionalOne()
    {
        if (additionalOneEventIsSet)
        {
            additionalOneEvent.Invoke();
        }
    }
    /// <summary>
    /// 检查并执行负一页面回调
    /// </summary>
    public void CheckAndExecuteEvent_MinusOne()
    {
        if (minusOneEventIsSet)
        {
            minusOneEvent?.Invoke();
        }
    }
}