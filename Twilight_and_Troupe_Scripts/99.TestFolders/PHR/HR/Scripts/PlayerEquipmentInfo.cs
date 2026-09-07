using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Newtonsoft.Json;

[Serializable]
public class PlayerEquipmentSlotData
{
    public int slotIndex;
    public int equippedItemId;
}

[Serializable]
public class PlayerEquipmentSaveData
{
    public List<PlayerEquipmentSlotData> equipmentSlots = new List<PlayerEquipmentSlotData>();
}

// 수정자: 김형진 [싱글턴 제거 / 프로세스당 장비 슬롯이 하나뿐이라 플레이어마다 장비가 달라야 하는 멀티플레이에서 성립하지 않았다
//                 (PlayerController.HandleUseItem의 소모품 슬롯 TODO가 이것 때문에 보류돼 있었다) /
//                 PlayerStatsInfo처럼 소유 Player를 생성자로 주입받고, 인스턴스는 Player가 들고 있는다 (Player.playerEquipmentInfo).
//                 디스크 저장/불러오기는 DataManager.LoadPlayerEquipmentInfo / SavePlayerEquipmentInfo로 옮겼다]
public class PlayerEquipmentInfo
{
    // 아래 싱글턴 접근자는 위 사유로 더 이상 쓰지 않는다. Player.playerEquipmentInfo로 접근할 것.
    // private static PlayerEquipmentInfo _instance;
    //
    // public static PlayerEquipmentInfo Instance
    // {
    //     get
    //     {
    //         if (_instance == null)
    //         {
    //             _instance = new PlayerEquipmentInfo();
    //         }
    //
    //         return _instance;
    //     }
    // }

    [Header("Player Equipment Settings")]
    public int maxEquipmentSlots = 10;

    private List<PlayerEquipmentSlotData> equipmentSlots =
        new List<PlayerEquipmentSlotData>();

    public event Action<int, int> OnEquipmentChanged;

    // 작성자: 김형진  // 이 장비의 주인. 소모품 수량 확인 때 "그 플레이어의" 인벤토리를 봐야 하므로 PlayerStatsInfo와 같이 생성자로 주입받는다.
    private readonly Player _player;

    // 세이브 경로는 DataManager.PlayerEquipmentSaveFilePath로 옮겼다 (파일명은 그대로).
    // private string SaveFilePath =>
    //     Path.Combine(Application.persistentDataPath, "PlayerEquipmentSave.json");

    // 수정자: 김형진 [private 생성자 -> Player를 받는 public 생성자 / 싱글턴을 막으려던 private 생성자였는데 이제 Player가 직접 만들어야 한다 /
    //                 생성자 안에서 파일을 읽던 것도 뺐다 - 읽기는 DataManager가 하고, Player가 ApplyFromSaveData로 넣어준다]
    // 외부에서 new PlayerEquipmentInfo()를 하지 못하게 막음
    // private PlayerEquipmentInfo()
    // {
    //     LoadEquipment();
    // }
    public PlayerEquipmentInfo(Player player)
    {
        _player = player;
    }

    // 파일을 읽는 부분은 DataManager.LoadPlayerEquipmentInfo()로 옮겼다.
    // 이 클래스는 읽어온 스키마를 받아 넣는 ApplyFromSaveData만 담당한다.
    // public void LoadEquipment()
    // {
    //     if (File.Exists(SaveFilePath))
    //     {
    //         try
    //         {
    //             string json = File.ReadAllText(SaveFilePath);
    //
    //             PlayerEquipmentSaveData saveData =
    //                 JsonConvert.DeserializeObject<PlayerEquipmentSaveData>(json);
    //
    //             if (saveData != null &&
    //                 saveData.equipmentSlots != null &&
    //                 saveData.equipmentSlots.Count > 0)
    //             {
    //                 equipmentSlots = saveData.equipmentSlots;
    //
    //                 CheckAndUnequipMissingItems();
    //                 return;
    //             }
    //         }
    //         catch (Exception e)
    //         {
    //             Debug.LogError(
    //                 $"[PlayerEquipment] 로컬 장비 데이터 파싱 실패 : {e.Message}"
    //             );
    //         }
    //     }
    //
    //     InitDefaultEquipment();
    // }

    /// <summary>
    /// DataManager가 읽어온 세이브를 이 장비 슬롯에 적용한다. 세이브가 없으면(null) 기본 슬롯으로 시작한다.
    /// 원래 LoadEquipment가 하던 일 중 파일 읽기를 뺀 나머지이며, 성공 시 CheckAndUnequipMissingItems를 부르는 것도 그대로다.
    /// 작성자: 김형진
    /// </summary>
    public void ApplyFromSaveData(PlayerEquipmentSaveData saveData)
    {
        if (saveData != null &&
            saveData.equipmentSlots != null &&
            saveData.equipmentSlots.Count > 0)
        {
            equipmentSlots = saveData.equipmentSlots;

            CheckAndUnequipMissingItems();
            return;
        }

        InitDefaultEquipment();
    }

    /// <summary>
    /// 지금 상태를 세이브 스키마로 뽑는다. DataManager.SavePlayerEquipmentInfo에 넘길 값이다.
    /// 작성자: 김형진
    /// </summary>
    public PlayerEquipmentSaveData ToSaveData()
    {
        PlayerEquipmentSaveData saveData =
            new PlayerEquipmentSaveData();

        saveData.equipmentSlots = equipmentSlots;

        return saveData;
    }

    // 수정자: 김형진 [private -> public / 기본 슬롯 생성 진입점이 ApplyFromSaveData로 옮겨가면서 외부에서도 부를 수 있어야 함]
    public void InitDefaultEquipment()
    {
        equipmentSlots.Clear();

        for (int i = 0; i < maxEquipmentSlots; i++)
        {
            equipmentSlots.Add(
                new PlayerEquipmentSlotData
                {
                    slotIndex = i,
                    equippedItemId = 0
                }
            );
        }

        SaveEquipment();
    }

    public bool EquipItem(int slotIndex, int itemId)
    {
        if (slotIndex < 0 || slotIndex >= equipmentSlots.Count)
            return false;

        if (!IsValidAndExistsForSlot(slotIndex, itemId))
            return false;

        equipmentSlots[slotIndex].equippedItemId = itemId;

        SaveEquipment();

        // 장비가 변경되었다는 사실만 알림
        OnEquipmentChanged?.Invoke(slotIndex, itemId);

        return true;
    }

    private bool IsValidAndExistsForSlot(int slotIndex, int itemId)
    {
        if (DataManager.Instance == null)
            return false;

        if (slotIndex >= 0 && slotIndex <= 2)
        {
            return DataManager.Instance.GetWeaponById(itemId) != null;
        }

        if (slotIndex >= 3 && slotIndex <= 5)
        {
            return DataManager.Instance.GetTalismanById(itemId) != null;
        }

        if (slotIndex >= 6 && slotIndex <= 9)
        {
            return DataManager.Instance.GetItemById(itemId) != null;
        }

        return false;
    }

    public void UnequipItem(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= equipmentSlots.Count)
            return;

        equipmentSlots[slotIndex].equippedItemId = 0;

        SaveEquipment();

        OnEquipmentChanged?.Invoke(slotIndex, 0);
    }

    // 수정자: 김형진 [본문을 DataManager 호출로 교체 / 파일 쓰기는 DataManager.SavePlayerEquipmentInfo로 옮겼다 /
    //                 메서드 이름과 호출 시점(EquipItem/UnequipItem/InitDefaultEquipment 끝)은 그대로 둬서 저장 타이밍을 유지한다]
    public void SaveEquipment()
    {
        DataManager.Instance.SavePlayerEquipmentInfo(ToSaveData());

        // 아래가 원래 이 메서드가 직접 하던 파일 쓰기다. DataManager.SavePlayerEquipmentInfo가 같은 내용을 수행한다.
        // PlayerEquipmentSaveData saveData =
        //     new PlayerEquipmentSaveData();
        //
        // saveData.equipmentSlots = equipmentSlots;
        //
        // string json =
        //     JsonConvert.SerializeObject(
        //         saveData,
        //         Formatting.Indented
        //     );
        //
        // File.WriteAllText(SaveFilePath, json);
    }

    public PlayerEquipmentSlotData[] GetEquipmentItems()
    {
        return equipmentSlots.ToArray();
    }

    public void CheckAndUnequipMissingItems()
    {
        // 수정자: 김형진 [InventoryInfo.Instance -> 이 장비의 주인 Player가 가진 inventoryInfo /
        //                 "로컬 플레이어"가 아니라 "이 장비의 주인"을 봐야 맞다 - 장비도 인벤토리도 이제 플레이어마다 따로 있기 때문이다.
        //                 생성 시점(Player.Awake)에는 아직 로컬 플레이어가 확정되지 않아 LocalPlayerController 경유로는 null이 나오는 문제도 함께 없어진다]
        InventoryInfo inventoryInfo = _player != null ? _player.inventoryInfo : null;

        if (inventoryInfo == null)
            return;

        InventorySlotData[] inventoryItems =
            inventoryInfo.GetInventoryItems();

        for (int i = 0; i < equipmentSlots.Count; i++)
        {
            // 무기/탈리스만은 인벤토리 수량 체크 대상이 아님
            if (i < 6)
                continue;

            int equippedId =
                equipmentSlots[i].equippedItemId;

            if (equippedId <= 0)
                continue;

            int totalCount = 0;

            foreach (var slot in inventoryItems)
            {
                if (slot != null &&
                    slot.itemId == equippedId)
                {
                    totalCount += slot.count;
                }
            }

            if (totalCount <= 0)
            {
                UnequipItem(i);
            }
        }
    }
}