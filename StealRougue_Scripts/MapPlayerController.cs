using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 김형진
public class MapPlayerController : MonoBehaviour
{
    public int pos;
    public Image icon;
    public HexTile hexTile;
    public Vector2 posIndex;    // 플레이어가 위치한 칸의 배열 정보
    public Image fade;

    public void SetPlayerMove(int pos, GameObject tile)
    {
        this.pos = pos;
        this.hexTile = tile.GetComponent<HexTile>();
        posIndex = hexTile.GetIndex();

        StartCoroutine(CoPlayerMoveAnim(tile));
    }

    IEnumerator CoPlayerMoveAnim(GameObject tile)
    {
        icon.gameObject.transform.DOScale(new Vector3(0, 0, 0), 0.2f);
        yield return new WaitForSeconds(0.1f);
        this.transform.position = new Vector3(tile.transform.position.x, tile.transform.position.y, tile.transform.position.z - 2);
        icon.gameObject.transform.DOScale(new Vector3(1, 1, 1), 0.2f);

        MapMain.instance.UpdateMap(hexTile, posIndex);
    }

    public void DecreasePlayerEnergy()
    {
        //if(tile.type != MapTile.TileType.CAMP)
        //{
        Debug.Log("이동 기력 감소");
        if (PlayerManager.Instance.dicPlayerInfos[10000].energy > 0)
        {
            PlayerManager.Instance.dicPlayerInfos[10000].energy -= 1;
        }
        else
        {
            PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp -= 1;
        }

        //if (tile.type == MapTile.TileType.ENEMY || tile.type == MapTile.TileType.ELITE_ENEMY || tile.type == MapTile.TileType.BOSS)
        //{
        //    Debug.Log("전투 시작 추가 감소");
        //    if (PlayerManager.Instance.dicPlayerInfos[10000].energy > 0)
        //    {
        //        PlayerManager.Instance.dicPlayerInfos[10000].energy -= 1;
        //    }
        //    else
        //    {
        //        PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp -= 1;
        //    }
        //}

        Debug.LogFormat("체력 : {0}", PlayerManager.Instance.dicPlayerInfos[10000].currunt_hp);
        Debug.LogFormat("기력 : {0}", PlayerManager.Instance.dicPlayerInfos[10000].energy);
        PlayerManager.Instance.SavePlayerInfo();

        GameMain.Instance.FailedGame(fade);
    }
}
