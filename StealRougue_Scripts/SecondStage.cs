using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SecondStage : MonoBehaviour
{
    [SerializeField] private GameObject message;

    public int OnSecondEffect(List<GameObject> hexTiles, int num)
    {
        int rand = Random.Range(0, 100);
        int oriNum = num;
        if (rand < 20)   // 2스테이지에서는 특정 확률로 랜덤으로 이동
        {
            foreach (var tile in hexTiles)
            {
                if (rand < 10 && tile.GetComponent<HexTile>().isCanMove 
                    && num < tile.GetComponent<HexTile>().id)
                {
                    num = tile.GetComponent<HexTile>().id;
                    break;
                }
                else if (rand < 20 && tile.GetComponent<HexTile>().isCanMove 
                    && num > tile.GetComponent<HexTile>().id)
                {
                    num = tile.GetComponent<HexTile>().id;
                    break;
                }
            }
            if (oriNum != num) StartCoroutine(OnMessage());
        }
        return num;
    }

    IEnumerator OnMessage()
    {
        message.SetActive(true);
        if (Input.anyKeyDown)
        {
            message.SetActive(false);
        }
        yield return new WaitForSeconds(1);
        message.SetActive(false);
    }
}
