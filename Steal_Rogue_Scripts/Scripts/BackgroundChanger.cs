using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class BackgroundChanger : MonoBehaviour
{
    [SerializeField] private Image backgroundImg;
    private RectTransform rtImg;

    private void Start()
    {
        switch (SceneManager.GetActiveScene().name)
        {
            case "BattleScene":
                ChangeForBattle();
                break;
            case "MapScene":
            case "MapScene3":
                ChangeForMap();
                break;
        }
    }

    private void ChangeForBattle()
    {
        rtImg = backgroundImg.gameObject.GetComponent<RectTransform>();
        switch (PlayerManager.Instance.dicPlayerInfos[10000].stage)
        {
            case 1:
                backgroundImg.sprite = Resources.Load<Sprite>("Image/Background/Forest");
                break;
            case 2:
                backgroundImg.sprite = Resources.Load<Sprite>("Image/Background/Ant hell");
                rtImg.localPosition = new Vector3(0, -70, 0);
                break;
            case 3:
                backgroundImg.sprite = Resources.Load<Sprite>("Image/Background/Distopia");
                rtImg.localPosition = new Vector3(0, -70, 0);
                break;
            case 4:
                backgroundImg.sprite = Resources.Load<Sprite>("Image/Background/Finalmap");
                rtImg.localPosition = new Vector3(0, -18, 0);
                break;
        }
    }

    private void ChangeForMap()
    {
        switch (PlayerManager.Instance.dicPlayerInfos[10000].stage)
        {
            case 1:
                backgroundImg.sprite = Resources.Load<Sprite>("Image/Background/Forest");
                break;
            case 2:
                backgroundImg.sprite = Resources.Load<Sprite>("Image/Background/Ant hell");
                break;
            case 3:
                if (SceneManager.GetActiveScene().name == "MapScene3")
                    backgroundImg.sprite = Resources.Load<Sprite>("Image/Background/Oasis");
                else
                    backgroundImg.sprite = Resources.Load<Sprite>("Image/Background/Distopia");
                break;
            case 4:
                backgroundImg.sprite = Resources.Load<Sprite>("Image/Background/Finalmap");
                break;
        }
    }
}
