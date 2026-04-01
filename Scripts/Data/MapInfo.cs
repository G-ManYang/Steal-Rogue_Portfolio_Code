using System.Collections.Generic;

public class MapInfo
{
    public int stage;
    public int stageId;
    public List<TileInfo> TileInfos = new List<TileInfo>();
    public int playerPos;
    public bool isEventMap;
    public bool isDialog;
    public bool isInLastBossRoom;
    public int bearCount;
}
