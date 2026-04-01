using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;


// ±èÇüÁø 
// 2024.07.01
public class ItemPopup : MonoBehaviour
{
    public GameObject itemPrefab;
    [SerializeField]private Transform content;
    public List<GameObject> itemPrefab_List = new List<GameObject>();

    public GameObject selectPopup;
    public Button btn_Yes;
    public Button btn_No;

    Coroutine coroutine;

    private Vector3 startPos = new Vector3(-1070, -737f, 0);
    private ScrollContentSizeChanger contentSizeChanger;

    private ItemPrefab useItem;
    private void OnEnable()
    {
        btn_Yes.onClick.RemoveAllListeners();
        btn_No.onClick.RemoveAllListeners();
        contentSizeChanger = GetComponentInChildren<ScrollContentSizeChanger>();
        selectPopup.SetActive(false);
        this.gameObject.transform.localPosition = startPos;
        LoadItem();
        this.transform.DOLocalMove(new Vector3(this.transform.localPosition.x, this.transform.localPosition.y + 680, this.transform.localPosition.z), 0.45f);
        gameObject.GetComponent<CanvasGroup>().DOFade(1, 0.225f);

        btn_Yes.onClick.AddListener(() =>
        {
            selectPopup.SetActive(false);
            useItem.OffDesc();
            useItem.UseItem();
        });
        btn_No.onClick.AddListener(() =>
        {
            selectPopup.SetActive(false);
            useItem.OffDesc();
        });
    }

    // Ã¢ ´Ý±â
    public void OffItemPop()
    {
        if (coroutine != null) { StopCoroutine(coroutine); }
        coroutine = StartCoroutine(CoOffPopup());
    }
    
    IEnumerator CoOffPopup()
    {
        OffAllDesc();
        this.transform.DOLocalMove(new Vector3(this.transform.localPosition.x, this.transform.localPosition.y - 680, this.transform.localPosition.z), 0.45f);
        gameObject.GetComponent<CanvasGroup>().DOFade(0, 0.225f);
        yield return new WaitForSeconds(0.3f);
        this.gameObject.SetActive(false);
        ItemClear();
    }


    public void OffAllDesc()
    {
        selectPopup.SetActive(false);
        foreach (var item in itemPrefab_List)
        {
            item.GetComponent<ItemPrefab>().OffDesc();
        }
    }

    #region LoadItem
    private void LoadItem()
    {
        foreach(var item in ItemManager.Instance.dicItemInfos.Values)
        {
            GameObject itemGo = Instantiate(itemPrefab, content);
            itemGo.GetComponent<ItemPrefab>().SetId(item.dic_id, item.original_id, (SceneManager.GetActiveScene().name == "BattleScene" ? ItemPrefab.state.Battle : ItemPrefab.state.Map));
            itemPrefab_List.Add(itemGo);
        }
        contentSizeChanger.ResizingContent(itemPrefab_List.Count);
    }

    private void ItemClear()
    {
        foreach (GameObject item in itemPrefab_List)
        {
            Destroy(item);
        }
        itemPrefab_List.Clear();
    }

    public void ItemReLoad()
    {
        ItemClear();
        LoadItem();
    }
    #endregion

    public void SeletedItem(ItemPrefab item)
    {
        useItem = null;
        selectPopup.SetActive(true);
        useItem = item;
        useItem.OnDesc();
    }
}
