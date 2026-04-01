using Newtonsoft.Json;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public class PlayManager
{
    public static readonly PlayManager Instance = new PlayManager();

    public Dictionary<int,PlayData> playInfo = new Dictionary<int, PlayData>();

    public void LoadPlayInfo()
    {
        string path = Path.Combine(Application.persistentDataPath, "play_info.json");

        if(File.Exists(path))
        {
            string json = File.ReadAllText(path);
            var datas = JsonConvert.DeserializeObject<PlayData[]>(json);

            foreach (var data in datas)
            {
                if (!this.playInfo.ContainsKey(data.id)) // 키 중복 검사
                {
                    this.playInfo.Add(data.id, data);
                }
            }
        }
        else
        {
            var asset = Resources.Load<TextAsset>("Data/play_data");
            var json = asset.text;
            var datas = JsonConvert.DeserializeObject<PlayData[]>(json);
            foreach (var data in datas)
            {
                if (!this.playInfo.ContainsKey(data.id)) // 키 중복 검사
                {
                    this.playInfo.Add(data.id, data);
                }
            }
            SavePlayInfo();
        }


        Debug.LogFormat("data PlayInfo Load Complete!", this.playInfo);
    }

    public void SavePlayInfo()
    {
        var Datas = this.playInfo.Values.ToArray();
        var json = JsonConvert.SerializeObject(Datas);
        string path = Path.Combine(Application.persistentDataPath, "play_info.json");
        File.WriteAllText(path, json);
    }

    public void ClearPlayInfo()
    {
        string file = Path.Combine(Application.persistentDataPath, "map_info.json");

        if (File.Exists(file))
        {
            playInfo = null;
            File.Delete(file);
        }
    }

    public string GetPlayTime()
    {
        string time;
        
        int sec = playInfo[10000].sec % 60;
        int min = (playInfo[10000].sec / 60) % 60;
        int hou = (playInfo[10000].sec / 60) / 60;

        time = $"{hou:00} : {min:00} : {sec:00}";
        return time;
    }
}
