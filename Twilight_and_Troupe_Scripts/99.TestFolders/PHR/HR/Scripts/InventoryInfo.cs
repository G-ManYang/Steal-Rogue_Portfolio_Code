using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using Newtonsoft.Json;
using System.IO;
using UnityEditor;

[System.Serializable]
public class InventorySlotData
{
    public int itemId;   // 아이템 ID
    public int count;    // 보유 개수
    public InventorySlotData() { }
    public InventorySlotData(int id, int count)
    {
        itemId = id;
        this.count = count;
    }
}

[System.Serializable]
public class InventorySaveData
{
    public List<InventorySlotData> slots = new List<InventorySlotData>(); 
}

// 수정자: 김형진 [MonoBehaviour 상속 제거 / 싱글턴이라 프로세스당 인벤토리가 하나뿐이라서, 플레이어마다 인벤토리가 달라야 하는
//                 멀티플레이에서 성립하지 않았다 (PlayerController.HandleUseItem의 소모품 슬롯 TODO가 이것 때문에 보류돼 있었다) /
//                 PlayerStatsInfo와 같은 순수 class로 바꾸고, 인스턴스는 Player가 소유한다 (Player.inventoryInfo).
//                 디스크 저장/불러오기는 DataManager.LoadInventoryInfo / SaveInventoryInfo로 옮겼다]
// public class InventoryInfo : MonoBehaviour
public class InventoryInfo
{
    // 아래 싱글턴 접근자는 위 사유로 더 이상 쓰지 않는다. Player.inventoryInfo로 접근할 것.
    // private static InventoryInfo _instance;
    // public static InventoryInfo Instance => _instance;

    [Header("Inventory Settings")]
    public int maxSlotCount = 30;

    [SerializeField]
    private List<InventorySlotData> slots = new List<InventorySlotData>();

    // 세이브 경로는 DataManager.InventorySaveFilePath로 옮겼다 (파일명은 그대로라 기존 세이브를 그대로 읽는다).
    // private string SaveFilePath => Path.Combine(Application.persistentDataPath, "InventorySave.json");

    // 작성자: 김형진  // 이 인벤토리의 주인. 아이템을 소모한 뒤 그 플레이어의 장비를 갱신해야 하므로 PlayerStatsInfo와 같이 생성자로 주입받는다.
    private readonly Player _player;

    /// <summary>
    /// 인벤토리의 주인 Player를 받아 만든다. 생성은 Player.Awake가 한다.
    /// 작성자: 김형진
    /// </summary>
    public InventoryInfo(Player player)
    {
        _player = player;
    }

    // MonoBehaviour가 아니게 되어 Awake가 불리지 않는다. 생성과 세이브 적용은 Player가 한다
    // (Player.Awake에서 new, Player.Start에서 ApplyFromSaveData).
    // private void Awake()
    // {
    //     if (_instance != null && _instance != this)
    //     {
    //         Destroy(gameObject);
    //         return;
    //     }
    //     _instance = this;
    //
    //     LoadInventory();
    // }

    // 파일을 읽는 부분은 DataManager.LoadInventoryInfo()로 그대로 옮겼다.
    // 이 클래스는 읽어온 스키마를 받아 넣는 ApplyFromSaveData만 담당한다.
    // public void LoadInventory()
    // {
    //     if (File.Exists(SaveFilePath))
    //     {
    //         try
    //         {
    //             string json = File.ReadAllText(SaveFilePath);
    //             InventorySaveData saveData = JsonConvert.DeserializeObject<InventorySaveData>(json);
    //             if (saveData != null && saveData.slots!= null && saveData.slots.Count > 0)
    //             {
    //                 slots = saveData.slots;
    //                 Debug.Log($"[Inventory] 로컬 인벤토리 로드 성공 : {SaveFilePath}");
    //                 return;
    //             }
    //         }
    //
    //         catch (System.Exception e)
    //         {
    //             Debug.LogError($"[Inventory] 로컬 인벤토리 파싱 실패 : {e.Message}");
    //         }
    //     }
    //
    //     InitDefaultData(); // test
    // }

    /// <summary>
    /// DataManager가 읽어온 세이브를 이 인벤토리에 적용한다. 세이브가 없으면(null) 기본 슬롯으로 시작한다.
    /// PlayerStatsInfo.ApplyFromSaveData와 같은 역할이며, 호출은 Player가 한다.
    /// 작성자: 김형진
    /// </summary>
    public void ApplyFromSaveData(InventorySaveData saveData)
    {
        if (saveData != null && saveData.slots != null && saveData.slots.Count > 0)
        {
            slots = saveData.slots;
            return;
        }

        InitDefaultData();
    }

    /// <summary>
    /// 지금 상태를 세이브 스키마로 뽑는다. DataManager.SaveInventoryInfo에 넘길 값이다.
    /// PlayerStatsInfo.ToSaveData와 같은 역할.
    /// 작성자: 김형진
    /// </summary>
    public InventorySaveData ToSaveData()
    {
        InventorySaveData saveData = new InventorySaveData();
        saveData.slots = slots;

        return saveData;
    }

    // 수정자: 김형진 [private -> public / 세이브가 없을 때 기본 슬롯을 만드는 진입점이 ApplyFromSaveData로 옮겨가면서 외부에서도 쓸 수 있어야 함]
    // test 후 삭제
    public void InitDefaultData()
    {
        if (slots == null)
        {
            slots = new List<InventorySlotData>();
        }
        slots.Clear();

        for (int i = 0; i < maxSlotCount; i++)
        {
            slots.Add(new InventorySlotData { itemId = 0, count = 0 });
        }

        // 테스트용 아이템 추가
        //AddItem(7001, 1);
        //AddItem(7001, 2);
        //AddItem(7002, 1);
    }

    public bool AddItem(int itemId, int addCount = 1)
    {
        ItemData itemData = DataManager.Instance.GetItemById(itemId);

        if (itemData == null)
        {
            Debug.Log($"[Inventory] 존재하지 않거나 인벤토리에 넣을 수 있는 아이템 ID입니다 : {itemId} ");
            return false;
        }

        // 기존에 보유중인 아이템일 경우 보유 개수를 중첩
        for (int i = 0; i < slots.Count; ++i)
        {
            if (slots[i].itemId == itemId)
            {
                slots[i].count += addCount;
                SaveInventory();

                RefreshUI();
                Debug.Log($"[InventoryInfo] 기존 슬롯 {i}에 소모 아이템 {itemId} {addCount}개 중첩 완료 (총 개수: {slots[i].count})");
                return true;
            }
        }

        // 신규 아이템일 경우 칸에 새로 추가
        for (int i = 0; i < slots.Count; ++i)
        {
            if (slots[i].itemId == 0)
            {
                slots[i].itemId = itemId;
                slots[i].count = addCount;
                SaveInventory();

                RefreshUI();
                Debug.Log($"[InventoryInfo] 빈 슬롯 {i}에 새 아이템 {itemId} ({addCount}개) 추가 완료");
                return true;
            }
        }

        Debug.LogWarning("[InventoryInfo] 인벤토리가 가득 찼습니다.");
        return false;
    }

    /// <summary>
    /// 아이템을 지정한 수량만큼 소모(차감)합니다. 개수가 0 이하가 되면 슬롯을 비웁니다.
    /// </summary>
    public bool ConsumeItem(int itemId, int useCount = 1)
    {
        if (useCount <= 0)
        {
            Debug.LogWarning("[InventoryInfo] 소모 개수는 1 이상이어야 합니다.");
            return false;
        }

        for (int i = 0; i < slots.Count; ++i)
        {
            if (slots[i].itemId == itemId)
            {
                slots[i].count -= useCount;
                Debug.Log($"[InventoryInfo] 슬롯 {i}의 아이템 {itemId} {useCount}개 소모 (남은 개수: {slots[i].count})");

                if (slots[i].count <= 0)
                {
                    slots[i].itemId = 0;
                    slots[i].count = 0;
                    Debug.Log($"[InventoryInfo] 슬롯 {i}의 아이템 수량이 소진되어 빈 슬롯으로 처리되었습니다.");
                }

                CompactInventory();
                SaveInventory();
                RefreshUI();

                // 수정자: 김형진 [PlayerEquipmentInfo.Instance -> 이 인벤토리의 주인 Player가 가진 playerEquipmentInfo /
                //                 장비도 탈싱글턴돼 플레이어마다 따로 있으므로, 아이템을 쓴 그 플레이어의 장비를 갱신해야 한다]
                PlayerEquipmentInfo playerEquipmentInfo = _player != null ? _player.playerEquipmentInfo : null;

                if (playerEquipmentInfo != null)
                {
                    playerEquipmentInfo.CheckAndUnequipMissingItems();
                }

                // 장비 UI 새로고침
                // 수정자: 김형진 [FindObjectOfType 앞에 UnityEngine.Object를 붙임 / MonoBehaviour 상속을 떼면서 상속으로 쓰던 정적 메서드를 그대로는 못 부르게 됨 / 호출 대상은 동일]
                EquipmentUI equipmentUI = UnityEngine.Object.FindObjectOfType<EquipmentUI>(true);
                if (equipmentUI != null)
                {
                    equipmentUI.RefreshEquipmentUI();
                }

                return true;
            }
        }

        Debug.LogWarning($"[InventoryInfo] 인벤토리에 소모할 아이템 ID {itemId}가 존재하지 않습니다.");
        return false;
    }

    /// <summary>
    /// 빈 칸을 앞으로 당겨오고(자동 정렬) 데이터를 정리하는 메서드
    /// </summary>
    public void CompactInventory()
    {
        List<InventorySlotData> validItems = new List<InventorySlotData>();

        // 1. 유효한 아이템(itemId > 0)만 골라냅니다.
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] != null && slots[i].itemId > 0)
            {
                validItems.Add(new InventorySlotData(slots[i].itemId, slots[i].count));
            }
        }

        // 2. 전체 슬롯을 빈 칸(0, 0)으로 초기화합니다.
        for (int i = 0; i < slots.Count; i++)
        {
            slots[i] = new InventorySlotData(0, 0);
        }

        // 3. 유효한 아이템들을 앞에서부터 차례대로 다시 채워넣습니다.
        for (int i = 0; i < validItems.Count && i < slots.Count; i++)
        {
            slots[i] = validItems[i];
        }
    }

    /// <summary>
    /// 아이템을 ID 순서대로 정렬하는 메서드
    /// </summary>>
    public void SortInventoryById()
    { 
        // 아이디가 0보다 큰 유효한 아이템들만 골라낸 후 오름차순 정렬
        List<InventorySlotData> validItem = slots
                                            .Where(slots => slots != null && slots.itemId > 0)
                                            .OrderBy(slots => slots.itemId)
                                            .ToList();
        // 전체 슬롯 초기화
        for (int i = 0; i < slots.Count; i++)
        {
            slots[i] = new InventorySlotData { itemId = 0, count = 0 };
        }

        // 정렬된 아이템을 차례대로 다시 채움
        for (int i = 0; i < validItem.Count && i < slots.Count; i++)
        {
            slots[i] = validItem[i];
        }

        SaveInventory();
        RefreshUI();

        Debug.Log("[InventoryInfo] 아이템을 ID순으로 정렬.");
    }

    // 수정자: 김형진 [본문을 DataManager 호출로 교체 / 파일 쓰기 자체는 DataManager.SaveInventoryInfo로 옮겼다 /
    //                 메서드 이름과 호출 시점(AddItem/ConsumeItem/SortInventoryById 끝)은 그대로 둬서 저장 타이밍이 지금과 같게 유지한다.
    //                 호출부가 저장을 따로 챙기게 만들면 빼먹었을 때 조용히 데이터가 날아간다]
    public void SaveInventory()
    {
        DataManager.Instance.SaveInventoryInfo(ToSaveData());

        // 아래가 원래 이 메서드가 직접 하던 파일 쓰기다. DataManager.SaveInventoryInfo가 같은 내용을 그대로 수행한다.
        // InventorySaveData saveData = new InventorySaveData();
        // saveData.slots = slots;
        //
        // string json = JsonConvert.SerializeObject(saveData, Formatting.Indented);
        // File.WriteAllText(SaveFilePath, json);
    }

    /// UI에서 데이터를 가져갈 때 사용하는 메서드
    public InventorySlotData[] GetInventoryItems()
    {
        return slots.ToArray();
    }

    private void RefreshUI()
    {
        // 수정자: 김형진 [FindObjectOfType 앞에 UnityEngine.Object를 붙임 / MonoBehaviour 상속 제거에 따른 것으로, 동작은 동일]
        var inventoryUI = UnityEngine.Object.FindObjectOfType<InventoryUI>();
        if (inventoryUI != null)
        {
            inventoryUI.RefreshInventoryUI();
        }
    }


}
