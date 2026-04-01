using UnityEngine;

public class TileInfo
{
    public int id;
    public int row;
    public int col;
    public HexTile.TileType type;
    public bool isState;
    public bool isCanMove;
    public bool isPlayerMove;
    public HexTile.Area area;

    public TileInfo
        (int id, int row, int col, HexTile.TileType type,
        bool state, bool canMove, bool playerMove, HexTile.Area area)
    {
        this.id = id;
        this.row = row;
        this.col = col;
        this.type = type;
        this.isState = state;
        this.isCanMove = canMove;
        this.isPlayerMove= playerMove;
        this.area = area;
    }
}
