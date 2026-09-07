using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;


// ±èÇüÁø 
// 2024.07.01
public class Item_Btn : MonoBehaviour
{
    private Button btn;
    public GameObject left_Bot;
    public bool is_item_PopOn;

    public Button btn_Left_Bot;
    public Transform img_Left_Bot;
    private Vector3 oriBotPos;
    private void Start()
    {

        btn = this.gameObject.GetComponent<Button>();
        oriBotPos = left_Bot.transform.localPosition;
        btn.onClick.AddListener(() =>
        {
            is_item_PopOn = true;
            left_Bot.transform.DOLocalMove(new Vector3(255, oriBotPos.y, 0), 0.15f);
            left_Bot.transform.DORotate(new Vector3(0, 0, 90), 0.15f);
            img_Left_Bot.DOLocalRotate(new Vector3(0, 0, -90), 0.15f);
        });

        btn_Left_Bot.onClick.AddListener(() =>
        {
            if (is_item_PopOn)
            {
                is_item_PopOn = false;
                left_Bot.transform.DOLocalMove(oriBotPos, 0.15f);
                left_Bot.transform.DORotate(new Vector3(0, 0, 0), 0.15f);
                img_Left_Bot.DOLocalRotate(new Vector3(0, 0, 0), 0.15f);
            }
        });
    }
}
