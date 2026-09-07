using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;
using System.IO;
using System.Linq;
using System;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Reflection;

public class MapManager
{
    public static readonly MapManager Instance = new MapManager();

    public Dictionary<int, MapData> dicMapDatas = new Dictionary<int, MapData>();
    public Dictionary<int, TileInfo> dicTileInfoList = new Dictionary<int, TileInfo>();
    public Dictionary<int, EventData> dicEventDatas = new Dictionary<int, EventData>(); 
    public MapInfo mapInfo = new MapInfo();
    public EventInfo eventInfo;
    private MapManager() { }


    public void LoadMapData()
    {
        var asset = Resources.Load<TextAsset>("Data/map_data");
        var json = asset.text;

        var datas = JsonConvert.DeserializeObject<MapData[]>(json);

        foreach( var data in datas)
        {
            if (!this.dicMapDatas.ContainsKey(data.id))
            {
                this.dicMapDatas.Add(data.id, data);
            }
        }
        Debug.LogFormat("data MapData Load Complete! => Count : {0}", this.dicMapDatas.Count);
    }

    public void LoadEventData()
    {
        var asset = Resources.Load<TextAsset>("Data/event_data");
        var json = asset.text;

        var datas = JsonConvert.DeserializeObject<EventData[]>(json);

        foreach (var data in datas)
        {
            if (!this.dicEventDatas.ContainsKey(data.id)) // 키 중복 검사
            {
                this.dicEventDatas.Add(data.id, data);
            }
        }
        Debug.LogFormat("data EventData Load Complete! => Count : {0}", this.dicEventDatas.Count);
    }

    public void LoadEventInfo()
    {
        string path = Path.Combine(Application.persistentDataPath, "event_info.json");

        if (File.Exists(path))
        {
            string json = File.ReadAllText(path);
            eventInfo = JsonConvert.DeserializeObject<EventInfo>(json);
            File.Delete(path);
        }
        else 
            eventInfo= null;
    }

    public void SaveEventInfo(int id, int TextNum)
    {
        ClearEventInfo();
        eventInfo = new EventInfo(id, TextNum);
        string json = JsonConvert.SerializeObject(eventInfo);
        string path = Path.Combine(Application.persistentDataPath, "event_info.json");
        File.WriteAllText(path, json);
        Debug.Log("eventInfo Save");
    }


    public void LoadMapInfo()
    {
        string path = Path.Combine(Application.persistentDataPath, "map_info.json");
        string json = File.ReadAllText(path);
        mapInfo = JsonConvert.DeserializeObject<MapInfo>(json);

        if (dicTileInfoList.Count <= 1)
        {
            dicTileInfoList.Clear();
            //dicTileInfoList = new Dictionary<int, TileInfo>();
            foreach (TileInfo tileInfo in mapInfo.TileInfos)
            {
                dicTileInfoList.Add(tileInfo.id, tileInfo);
            }
        }
        //MapMain.instance.player.pos = mapInfo.playerPos;
    }


    public void SaveMapInfo(int stage, int mapId, int pos, bool isEventMap, bool isDialog, bool isInLastBossRoom, int bearCount)
    {
        mapInfo.stage = stage;
        mapInfo.stageId = mapId;
        foreach (var tileInfo in dicTileInfoList.Values)
        {
            //Debug.Log(tileInfo.tileNum);
            mapInfo.TileInfos.Add(tileInfo);
        }
        mapInfo.playerPos = pos;
        mapInfo.isEventMap = isEventMap;
        mapInfo.isDialog = isDialog;
        mapInfo.isInLastBossRoom = isInLastBossRoom;
        mapInfo.bearCount = bearCount;
        string json = JsonConvert.SerializeObject(mapInfo);
        string path = Path.Combine(Application.persistentDataPath, "map_info.json");
        File.WriteAllText(path, json);
        Debug.Log("MapInfo Save");
    }

    public void AllSaveMap()
    {
        string json = JsonConvert.SerializeObject(mapInfo);
        string path = Path.Combine(Application.persistentDataPath, "map_info.json");
        File.WriteAllText(path, json);
        Debug.Log("MapInfo Save");
    }


    public void SaveTileInfo(TileInfo tileInfo)
    {
        dicTileInfoList.Add(tileInfo.id, tileInfo);
    }


    internal void ClearMapInfo()
    {
        string file1 = Path.Combine(Application.persistentDataPath, "map_info.json");
        string file2 = Path.Combine(Application.persistentDataPath, "event_info.json");

        if (File.Exists(file1))
        {
            dicTileInfoList.Clear();
            mapInfo.TileInfos.Clear();
            Debug.Log(dicTileInfoList.Count);
            File.Delete(file1);
            Debug.Log("인포 / 딕셔너리 클리어");
        }
        if(File.Exists(file2))
        {
            eventInfo = null;
            File.Delete(file2);
        }
    }

    internal void ClearEventInfo()
    {
        string file = Path.Combine(Application.persistentDataPath, "event_info.json");
        if (File.Exists(file))
        {
            eventInfo = null;
            File.Delete(file);
        }
    }
}
