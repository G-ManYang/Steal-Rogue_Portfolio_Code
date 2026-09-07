using Newtonsoft.Json;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;

//작성자: 김형진

public class DataManager
{
    #region 생성자
    public DataManager()
    {
        Initialize();
    }

    #endregion

    public GamePlayInfo gamePlayInfo { get; private set; }
    public GameProgressInfo gameProgressInfo { get; private set; }
    public RunInfo runInfo { get; private set; }
    public Dictionary<int, FloorData> dicFloorDatas { get; private set; } = new Dictionary<int, FloorData>();
    public Dictionary<int, RuneData> dicRuneDatas { get; private set; } = new Dictionary<int, RuneData>();
    public Dictionary<int, EnemyData> dicEnemyDatas { get; private set; } = new Dictionary<int, EnemyData>();
    public Dictionary<int, BuffData> dicBuffDatas { get; private set; } = new Dictionary<int, BuffData>();
    public Dictionary<int, DeBuffData> dicDeBuffDatas { get; private set; } = new Dictionary<int, DeBuffData>();
    public Dictionary<int, RewardData> dicRewardDatas { get; private set; } = new Dictionary<int, RewardData>();

    public EnemyInfo enemyInfo { get; private set; }
    public BattleInfo battleInfo { get; private set; }

    public Dictionary<int, EnemyCollectionInfo> enemyCollectionInfo { get; private set; }
        = new Dictionary<int, EnemyCollectionInfo>();
    public Dictionary<int, RuneCollectionInfo> runeCollectionInfo { get; private set; }
        = new Dictionary<int, RuneCollectionInfo>();

    public void Initialize()
    {
        LoadGamePlayInfo();
        LoadGameProgressInfo();
        LoadFloorData();
        LoadRuneDatas();
        LoadEnemyDatas();
        LoadEnemyInfo();
        LoadEnemyCollectionInfo();
        LoadRuneCollectionInfo();
        LoadBuffDatas();
        LoadDeBuffDatas();
        LoadRewardDatas();
    }

    private string ComputeAllDataHash()
    {
        string combinedData = JsonConvert.SerializeObject(gameProgressInfo) +
                              JsonConvert.SerializeObject(runInfo) +
                              JsonConvert.SerializeObject(enemyInfo) +
                              JsonConvert.SerializeObject(enemyCollectionInfo) +
                              JsonConvert.SerializeObject(runeCollectionInfo);

        return combinedData.GetHashCode().ToString();
    }

    public void TurnCountChange()
    {
        if (enemyInfo != null)
        {
            enemyInfo.buffInfos = SetTurnChangeBuffList(enemyInfo.buffInfos);
            enemyInfo.debuffInfos = SetTurnChangeDeBuffList(enemyInfo.debuffInfos);
            SaveEnemyInfo();
        }
        if (runInfo != null)
        {
            runInfo.buffInfos = SetTurnChangeBuffList(runInfo.buffInfos);
            runInfo.debuffInfos = SetTurnChangeDeBuffList(runInfo.debuffInfos);
            SaveRunInfo();
        }
    }

    #region Load

    // --------------------Data Load--------------------

    public RunDefaultData LoadRunDefaultData()
    {
        var textAsset = Resources.Load<TextAsset>("Data/RunDefaultData");
        var json = textAsset.text;
        RunDefaultData runDefaultData = JsonConvert.DeserializeObject<RunDefaultData[]>(json)[0];

        return runDefaultData;
    }

    public void LoadRuneDatas()
    {
        var textAsset = Resources.Load<TextAsset>("Data/RuneData");
        var json = textAsset.text;
        RuneData[] runeDatas = JsonConvert.DeserializeObject<RuneData[]>(json);
        dicRuneDatas.Clear();
        foreach (var runeData in runeDatas)
        {
            dicRuneDatas.Add(runeData.id, runeData);
            //foreach (var grade in runeData.Grade)
            //{
            //    Util.Log($"{runeData.k_name} : {runeData.Element}, {runeData.Skill}, {grade.Rarity}, {grade.maxGauge}");
            //}
        }
        Util.LogWarning($"룬 데이터 로드 완료. 총 {dicRuneDatas.Count}개");
    }

    public void LoadFloorData()
    {
        var textAsset = Resources.Load<TextAsset>("Data/FloorData");
        var json = textAsset.text;
        FloorData[] floorDatas = JsonConvert.DeserializeObject<FloorData[]>(json);
        foreach (var floorData in floorDatas)
        {
            dicFloorDatas.Add(floorData.id, floorData);
        }
        Util.LogWarning($"층 데이터 로드 완료. 총 {dicFloorDatas.Count}개");
    }

    public void LoadEnemyDatas()
    {
        var textAsset = Resources.Load<TextAsset>("Data/EnemyData");
        var json = textAsset.text;
        EnemyData[] enemyDatas = JsonConvert.DeserializeObject<EnemyData[]>(json);
        dicEnemyDatas.Clear();
        foreach (var enemyData in enemyDatas)
        {
            dicEnemyDatas.Add(enemyData.id, enemyData);
            //Util.Log($"{enemyData.k_Name} : {enemyData.baseHp}, {enemyData.baseAttack}, {enemyData.elementType}, {enemyData.gradeType}");
        }
        Util.LogWarning($"적 데이터 로드 완료. 총 {dicEnemyDatas.Count}개");
    }


    public void LoadBuffDatas()
    {
        var textAsset = Resources.Load<TextAsset>("Data/BuffData");
        var json = textAsset.text;
        BuffData[] buffDatas = JsonConvert.DeserializeObject<BuffData[]>(json);
        dicBuffDatas.Clear();
        foreach (var buffData in buffDatas)
        {
            dicBuffDatas.Add(buffData.id, buffData);
        }
        Util.LogWarning($"버프 데이터 로드 완료. 총 {dicBuffDatas.Count}개");
    }

    public void LoadDeBuffDatas()
    {
        var textAsset = Resources.Load<TextAsset>("Data/DeBuffData");
        var json = textAsset.text;
        DeBuffData[] deBuffDatas = JsonConvert.DeserializeObject<DeBuffData[]>(json);
        dicDeBuffDatas.Clear();
        foreach (var deBuffData in deBuffDatas)
        {
            dicDeBuffDatas.Add(deBuffData.id, deBuffData);
        }
        Util.LogWarning($"디버프 데이터 로드 완료. 총 {dicDeBuffDatas.Count}개");
    }

    public void LoadRewardDatas()
    {
        var textAsset = Resources.Load<TextAsset>("Data/RewardData");
        var json = textAsset.text;
        RewardData[] rewardDatas = JsonConvert.DeserializeObject<RewardData[]>(json);
        dicRewardDatas.Clear();
        foreach (var rewardData in rewardDatas)
        {
            dicRewardDatas.Add(rewardData.id, rewardData);
        }
        Util.LogWarning($"보상 데이터 로드 완료. 총 {dicRewardDatas.Count}개");
    }


    // --------------------Info Load--------------------

    public void LoadGamePlayInfo()
    {
        var path = Path.Combine(Application.persistentDataPath, "GamePlayInfo.json");
        if (!File.Exists(path))
        {
            gamePlayInfo = new GamePlayInfo();
            gamePlayInfo.realPlayTime = 0f;
            gamePlayInfo.allDataHash = ComputeAllDataHash();
            gamePlayInfo.masterVolume = 1f;
            gamePlayInfo.bgmVolume = 1f;
            gamePlayInfo.sfxVolume = 1f;

            SaveGamePlayInfo();
        }
        else
        {
            string json = File.ReadAllText(path);
            gamePlayInfo = JsonConvert.DeserializeObject<GamePlayInfo>(json);
        }
    }

    public void LoadGameProgressInfo()
    {
        var path = Path.Combine(Application.persistentDataPath, "GameProgressInfo.json");
        if (!File.Exists(path))
        {
            if (runInfo == null)
            {
                return;
            }
            gameProgressInfo = new GameProgressInfo();
            gameProgressInfo.maxFloor = 0;
            gameProgressInfo.attack = runInfo != null ? runInfo.attack : 0f;
            gameProgressInfo.maxHp = runInfo != null ? runInfo.maxHP : 0f;
            SaveGameProgressInfo();
        }
        else
        {
            string json = File.ReadAllText(path);
            gameProgressInfo = JsonConvert.DeserializeObject<GameProgressInfo>(json);
        }
    }

    public void LoadRunInfo()
    {
        var path = Path.Combine(Application.persistentDataPath, "RunInfo.json");

        if (!File.Exists(path))
        {
            runInfo = new RunInfo();
            runInfo.Initialize(LoadRunDefaultData());
            if (gameProgressInfo == null)
            {
                LoadGameProgressInfo();
            }
            runInfo.attack = gameProgressInfo != null ? gameProgressInfo.attack : runInfo.attack;
            runInfo.maxHP = gameProgressInfo != null ? gameProgressInfo.maxHp : runInfo.maxHP;
            runInfo.currentHP = runInfo.maxHP;

            Util.Log($"새로 로드");

            SaveRunInfo();
        }
        else
        {
            string json = File.ReadAllText(path);
            runInfo = JsonConvert.DeserializeObject<RunInfo>(json);
            Util.Log("기존 런 로드");

            Util.Log($"런 현재 체력 :{runInfo.currentHP}");
            Util.Log($"런 현재 층:{runInfo.currentFloor}");
        }
    }

    public bool CheckRunInfo()
    {
        var path = Path.Combine(Application.persistentDataPath, "RunInfo.json");

        if (File.Exists(path))
        {
            string json = File.ReadAllText(path);
            runInfo = JsonConvert.DeserializeObject<RunInfo>(json);
            Util.Log("기존 런 로드");

            Util.Log($"런 현재 체력 :{runInfo.currentHP}");
            Util.Log($"런 현재 층:{runInfo.currentFloor}");
        }
        return File.Exists(path);
    }

    public void LoadEnemyInfo()
    {
        var path = Path.Combine(Application.persistentDataPath, "EnemyInfo.json");

        if (!File.Exists(path))
        {
            enemyInfo = null;
        }
        else
        {
            string json = File.ReadAllText(path);
            enemyInfo = JsonConvert.DeserializeObject<EnemyInfo>(json);
        }
    }

    public void LoadEnemyCollectionInfo()
    {
        var path = Path.Combine(Application.persistentDataPath, "EnemyCollectionInfo.json");

        if (!File.Exists(path))
        {
            enemyCollectionInfo.Clear();
            foreach (var enemyData in dicEnemyDatas.Values)
            {
                EnemyCollectionInfo info = new EnemyCollectionInfo();
                info.id = enemyData.id;
                info.killCount = 0;
                enemyCollectionInfo.Add(info.id, info);
            }
        }
        else
        {
            string json = File.ReadAllText(path);
            EnemyCollectionInfo[] enemyCollectionInfos = JsonConvert.DeserializeObject<EnemyCollectionInfo[]>(json);
            enemyCollectionInfo.Clear();
            foreach (var info in enemyCollectionInfos)
            {
                enemyCollectionInfo.Add(info.id, info);
            }
        }

        Util.LogWarning($"적 도감 데이터 로드 완료. 총 {enemyCollectionInfo.Count}개");
        SaveEnemyCollectionInfo();
    }

    public void LoadRuneCollectionInfo()
    {
        var path = Path.Combine(Application.persistentDataPath, "RuneCollectionInfo.json");
        if (!File.Exists(path))
        {
            runeCollectionInfo.Clear();
            foreach (var runeData in dicRuneDatas.Values)
            {
                RuneCollectionInfo info = new RuneCollectionInfo();
                info.id = runeData.id;
                info.isFind = false;
                runeCollectionInfo.Add(info.id, info);
            }
        }
        else
        {
            string json = File.ReadAllText(path);
            RuneCollectionInfo[] runeCollectionInfos = JsonConvert.DeserializeObject<RuneCollectionInfo[]>(json);
            runeCollectionInfo.Clear();
            foreach (var info in runeCollectionInfos)
            {
                runeCollectionInfo.Add(info.id, info);
            }
        }
        Util.LogWarning($"룬 도감 데이터 로드 완료. 총 {runeCollectionInfo.Count}개");
        SaveRuneCollectionInfo();
    }



    #endregion



    #region Save

    public void AllSaveInfo()
    {
        SaveRunInfo();
        SaveEnemyInfo();

        SaveEnemyCollectionInfo();
        SaveRuneCollectionInfo();

        SaveGameProgressInfo();
        SaveGamePlayInfo();
    }

    public void RunGameSave()
    {
        SaveRunInfo();
        SaveEnemyInfo();
    }

    public void SaveGamePlayInfo()
    {
        gamePlayInfo.allDataHash = ComputeAllDataHash();
        var path = Path.Combine(Application.persistentDataPath, "GamePlayInfo.json");
        string json = JsonConvert.SerializeObject(gamePlayInfo, Formatting.Indented);
        File.WriteAllText(path, json);
        Util.Log("path:" + path);
    }

    public void SaveGameProgressInfo()
    {
        var path = Path.Combine(Application.persistentDataPath, "GameProgressInfo.json");
        string json = JsonConvert.SerializeObject(gameProgressInfo, Formatting.Indented);
        File.WriteAllText(path, json);
        //Util.Log("path:" + path);
    }

    public void SaveRunInfo()
    {
        if (runInfo == null)
        {
            Util.LogWarning($"런 세이브 시도 하지만 런은 null");
            return;
        }
        var path = Path.Combine(Application.persistentDataPath, "RunInfo.json");
        string json = JsonConvert.SerializeObject(runInfo, Formatting.Indented);
        File.WriteAllText(path, json);
        //Util.Log("path:" + path);
    }

    public void SaveEnemyInfo()
    {
        if (enemyInfo == null)
        {
            Util.Log("EnemyInfo가 null이므로 저장하지 않습니다.");
            return;
        }
        var path = Path.Combine(Application.persistentDataPath, "EnemyInfo.json");
        string json = JsonConvert.SerializeObject(enemyInfo, Formatting.Indented);
        File.WriteAllText(path, json);
        //Util.Log("path:" + path);
    }

    public void SaveEnemyCollectionInfo()
    {
        string json = JsonConvert.SerializeObject(enemyCollectionInfo.Values);
        string path = Path.Combine(Application.persistentDataPath, "EnemyCollectionInfo.json");
        File.WriteAllText(path, json);
        //Util.Log("EnemyCollectionInfo path:" + path);
    }

    public void SaveRuneCollectionInfo()
    {
        string json = JsonConvert.SerializeObject(runeCollectionInfo.Values);
        string path = Path.Combine(Application.persistentDataPath, "RuneCollectionInfo.json");
        File.WriteAllText(path, json);
        //Util.Log("RuneCollectionInfo path:" + path);
    }


    #endregion

    #region Get

    public EnemyData GetRandomFloorEnemyData(int layer)
    {
        Util.LogWarning("새 층 " + layer);
        FloorData floorData = dicFloorDatas.First(x => x.Value.layer == layer).Value;
        Util.Log("FloorData" + floorData.id);
        List<FloorItem> enemyIds = floorData.Floor;
        Util.Log("enemyIds.Count : " + enemyIds?.Count);
        int randomIndex = Random.Range(0, enemyIds.Count);

        Util.Log("적 이름 : " + GetEnemyData(enemyIds[randomIndex].enemyId).name);
        return GetEnemyData(enemyIds[randomIndex].enemyId);
    }

    public FloorData GetFloorData(int layer)
    {
        FloorData floorData = dicFloorDatas.First(x => x.Value.layer == layer).Value;

        return floorData;
    }

    public EnemyData GetEnemyData(int id)
    {
        return dicEnemyDatas[id];
    }

    #endregion

    #region Set

    public void SetEnemyInfo(EnemyInfo enemyInfo)
    {
        this.enemyInfo = enemyInfo;
        if (enemyInfo.currentHp <= 0)
        {
            SetEnemyCollectionID(enemyInfo.id);
            this.enemyInfo = null;
            Util.Log("enmeyInfo.currentHP :" + enemyInfo?.currentHp);
            DeleteData("EnemyInfo.json");
            return;
        }
        SaveEnemyInfo();
    }

    public void SetRunInfo(RunInfo runInfo)
    {
        this.runInfo = runInfo;
        SaveRunInfo();
    }

    public void SetBattleInfo(BattleInfo battleInfo)
    {
        this.battleInfo = battleInfo;
    }

    // 적 도감 킬 카운트 증가
    public void SetEnemyCollectionID(int id)
    {
        if (enemyCollectionInfo.ContainsKey(id))
        {
            enemyCollectionInfo[id].killCount++;
            SaveEnemyCollectionInfo();
        }
    }

    // 룬 도감 발견 처리
    public void SetRuneCollectionID(int id)
    {
        if (runeCollectionInfo.ContainsKey(id))
        {
            if (runeCollectionInfo[id].isFind) return;
            runeCollectionInfo[id].isFind = true;
            SaveRuneCollectionInfo();
        }
    }

    public void SetPlayerAddBuff(BuffInfo buffInfo)
    {
        if (runInfo.buffInfos.ContainsKey(buffInfo.id))
        {
            runInfo.buffInfos.Remove(buffInfo.id);
            runInfo.AddBuff(buffInfo);
        }
        else
        {
            runInfo.AddBuff(buffInfo);
        }
        SaveRunInfo();
    }

    public void SetPlayerAddDeBuff(DeBuffInfo debuffInfo)
    {
        runInfo.AddDeBuff(debuffInfo);
        SaveRunInfo();
    }

    public void SetEnemyAddBuff(BuffInfo buffInfo)
    {
        if (enemyInfo == null)
        {
            return;
        }
        enemyInfo.AddBuff(buffInfo);
        SaveEnemyInfo();
    }

    public void SetEnemyAddDeBuff(DeBuffInfo debuffInfo)
    {
        Util.Log("에너미 애드 디버프 호출");

        if (enemyInfo == null)
        {
            Util.Log("에너미 인포 널이라 디버프 안돼");
            return;
        }

        if (debuffInfo.id == 6000 && enemyInfo.debuffInfos.ContainsKey(debuffInfo.id))
        {
            Util.Log("[화상 디버프 중첩 데이터 매니저] 기존 화상 중첩 수 : " + enemyInfo.debuffInfos[debuffInfo.id].turnValue);
            enemyInfo.debuffInfos[debuffInfo.id].turnValue += debuffInfo.turnValue;
            return;
        }

        Util.Log("[디버프 적용중]");

        enemyInfo.AddDeBuff(debuffInfo);
        SaveEnemyInfo();
    }

    public void SetMasterVolume(float amount)
    {
        gamePlayInfo.masterVolume = amount;
        SaveGamePlayInfo();
    }


    public void SetSFXVolume(float amount)
    {
        gamePlayInfo.sfxVolume = amount;
        SaveGamePlayInfo();
    }

    public void SetBGMVolume(float amount)
    {
        gamePlayInfo.bgmVolume = amount;
        SaveGamePlayInfo();
    }



    public Dictionary<int, BuffInfo> SetTurnChangeBuffList(Dictionary<int, BuffInfo> buffInfos)
    {
        if (buffInfos == null) Util.LogWarning("[데이터매니저]버프 인포 Null");

        var toRemove = new List<int>();

        foreach (BuffInfo buffInfo in buffInfos.Values.ToList())
        {
            buffInfo.turnValue--;

            if (buffInfo.turnValue <= 0)
            {
                toRemove.Add(buffInfo.id);
            }
        }

        foreach (var id in toRemove)
        {
            buffInfos.Remove(id);
        }

        return buffInfos;
    }

    public Dictionary<int, DeBuffInfo> SetTurnChangeDeBuffList(Dictionary<int, DeBuffInfo> debuffInfos)
    {
        if (debuffInfos == null) Util.LogWarning("[데이터매니저]디버프 인포 Null");

        var toRemove = new List<int>();

        foreach (DeBuffInfo debuffInfo in debuffInfos.Values.ToList())
        {
            debuffInfo.turnValue--;

            if (debuffInfo.turnValue <= 0)
            {
                toRemove.Add(debuffInfo.id);
            }
        }

        foreach (var id in toRemove)
        {
            debuffInfos.Remove(id);
        }

        return debuffInfos;
    }
    #endregion


    #region Delete

    public void ClearRun()
    {
        if (runInfo == null) return;

        runInfo = null;
        enemyInfo = null;
        battleInfo = null;

        DeleteData("RunInfo.json");
        DeleteData("EnemyInfo.json");
    }

    private void DeleteData(string fileName)
    {
        var path = Path.Combine(Application.persistentDataPath, fileName);
        if (File.Exists(path))
        {
            File.Delete(path);
            Util.LogWarning($"{fileName} 데이터가 삭제되었습니다.");
        }
        else
        {
            Util.LogWarning($"{fileName} 데이터가 존재하지 않습니다.");
        }
    }

    private void DeleteAllData()
    {
        var runInfoPath = Path.Combine(Application.persistentDataPath, "RunInfo.json");
        if (File.Exists(runInfoPath))
            File.Delete(runInfoPath);
        var enemyInfoPath = Path.Combine(Application.persistentDataPath, "EnemyInfo.json");
        if (File.Exists(enemyInfoPath))
            File.Delete(enemyInfoPath);
        var enemyCollectionInfoPath = Path.Combine(Application.persistentDataPath, "EnemyCollectionInfo.json");
        if (File.Exists(enemyCollectionInfoPath))
            File.Delete(enemyCollectionInfoPath);
        var runeCollectionInfoPath = Path.Combine(Application.persistentDataPath, "RuneCollectionInfo.json");
        if (File.Exists(runeCollectionInfoPath))
            File.Delete(runeCollectionInfoPath);
        Util.LogWarning("모든 데이터가 삭제되었습니다.");
    }
    #endregion
}
