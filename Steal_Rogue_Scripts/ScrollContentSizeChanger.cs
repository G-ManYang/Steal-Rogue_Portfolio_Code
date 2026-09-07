using JetBrains.Annotations;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ScrollContentSizeChanger : MonoBehaviour
{
    enum Scroll_Type
    {
        None, horizon, vertical
    }
    [SerializeField] private RectTransform rectTransform;
    [SerializeField] private Scroll_Type scroll_type;
    [SerializeField] private int horizon_Object;
    [SerializeField] private int vertical_Object;
    [SerializeField] private GridLayoutGroup layoutGroup;

    private int childCount;

    private void OnEnable()
    {
        //ResizingContent();
    }

    public void ResizingContent(int child)
    {
        childCount = child; // 초기화

        //childCount = this.transform.childCount;
        Debug.Log(childCount);

        if (scroll_type == Scroll_Type.None)
        {
        }
        else if (scroll_type == Scroll_Type.vertical)
        {
            int line = (childCount / horizon_Object) + 1;
            rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, (layoutGroup.cellSize.y * line) + (layoutGroup.spacing.y * line) + layoutGroup.padding.top);
            Debug.Log(rectTransform.sizeDelta.y);
        }
        else if (scroll_type == Scroll_Type.horizon)
        {
            int line = (childCount / vertical_Object) + 1;
            rectTransform.sizeDelta = new Vector2((layoutGroup.cellSize.x * line) + (layoutGroup.spacing.x * line) + layoutGroup.padding.left, rectTransform.sizeDelta.y);
        }

        GetComponent<RectTransform>().localPosition = new Vector3(0, 0, 0);
    }

    public void ResizingActiveDeck()
    {
        childCount = 20; // 초기화
        Debug.Log(childCount);

        if (scroll_type == Scroll_Type.None)
        {
        }
        else if (scroll_type == Scroll_Type.vertical)
        {
            int line = (childCount / horizon_Object) + 1;
            rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, (layoutGroup.cellSize.y * line) + (layoutGroup.spacing.y * line) + layoutGroup.padding.top);
            Debug.Log(rectTransform.sizeDelta.y);
        }
        else if (scroll_type == Scroll_Type.horizon)
        {
            int line = (childCount / vertical_Object) + 1;
            rectTransform.sizeDelta = new Vector2((layoutGroup.cellSize.x * line) + (layoutGroup.spacing.x * line) + layoutGroup.padding.left, rectTransform.sizeDelta.y);
        }

        GetComponent<RectTransform>().localPosition = new Vector3(0, 0, 0);
    }
}
