using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class ItemDesc : MonoBehaviour
{
    private int id;
    [SerializeField] private int xPos = 500;
    [SerializeField] private GameObject content;
    [SerializeField] private TMP_Text name;
    [SerializeField] private TMP_Text desc;
    [SerializeField] private Transform oriParent;
    bool isCanScroll = false;
    Coroutine coroutine;
    public void SetOriId(int id, Transform transform)
    {
        Debug.Log("아이디어 세팅");
        this.id = id;

        name.text = ItemManager.Instance.dicItemDatas[id].item_name;
        desc.text = ItemManager.Instance.dicItemDatas[id].desc;

        this.transform.parent = transform;      
        this.transform.localPosition = new Vector3(xPos, 0,0);
        this.transform.parent = oriParent;
    }

    public void SetDicId(int id, GameObject tr)
    {
        Debug.Log("아이디어 세팅");
        this.id = id;

        name.text = ItemManager.Instance.dicItemInfos[id].item_name;
        desc.text = ItemManager.Instance.dicItemInfos[id].desc;

        
        if(coroutine != null) { StopCoroutine(coroutine); }
        coroutine = StartCoroutine(TransformReSet(tr));
    }
    
    IEnumerator TransformReSet(GameObject tr)
    {
        isCanScroll = true;
        while (isCanScroll)
        {
            this.transform.parent = tr.transform;
            this.transform.localPosition = new Vector3(xPos, 0, 0);
            this.transform.parent = oriParent;
            yield return null;
        }
    }

    public void OnDesc()
    {
        content.SetActive(true);
    }

    public void OffDesc()
    {
        isCanScroll = false;
        content.SetActive(false);
        this.transform.parent = oriParent;
        transform.localPosition = new Vector3(xPos, 0, 0);
    }
}
