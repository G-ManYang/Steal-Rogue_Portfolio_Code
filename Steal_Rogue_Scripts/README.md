# Steal Rogue

> 덱빌딩 로그라이크 턴제 RPG · 구글 플레이 출시

**팀 규모** · 4인  
**기간** · 2024년 · 기획부터 구글 플레이 출시까지  
**담당** · 팀장 겸 클라이언트 리드 · 맵 시스템 · 세이브/로드  
**기술** · Unity · C# · Newtonsoft JSON · Google Play Games Services  

팀장으로 4인 팀을 출시까지 끌고 가면서 애자일 주간 스프린트를 도입했고, 기획 이견으로 일정이 밀렸을 때는 페이퍼 프로토타입으로 서로 같은 그림을 보게 했다. 코드에서는 맵 시스템과 저장 구조를 맡았다.

직접 작성한 C# 스크립트 **40개**를 옮긴 것이다.

## 맡아서 만든 것

### 헥사 맵 런타임 생성

스테이지마다 맵을 따로 짜 두지 않고, **스테이지 번호 하나로 맵이 만들어지도록** 했다. `MapMain.cs`가 스테이지에 대응하는 반경을 정하고, Axial 좌표 (q, r)를 `HexToCartesian`으로 직교 좌표로 바꿔 타일을 깐다. 타일 한 칸(`HexTile.cs`)은 자기 좌표(row·col·id)와 지역·타입만 알고, 위치 계산과 상태 갱신을 스스로 한다. 새 스테이지를 넣을 때 기존 구조를 그대로 재사용할 수 있다.

### 정적 데이터와 진행 정보의 분리

`MapManager.cs`가 맵 도메인의 데이터와 저장을 함께 맡는다. 기획이 정한 정적 데이터(MapData·EventData)는 JSON에서 읽어 딕셔너리로 캐싱해 두고, 플레이 중 변하는 진행 정보(`Data/MapInfo` · `Data/TileInfo` · `Data/EventInfo`)는 따로 두어 `persistentDataPath`에 도메인별 파일로 저장한다 — `map_info.json`, `event_info.json` 처럼 나눠 두면 한쪽이 깨져도 다른 쪽이 살아남는다. 플레이 기록은 `PlayManager.cs`가 같은 방식으로 맡는다.

**고정값(Data)과 런타임 값(Info)을 가르는 이 구분**은 이후 [Path of Puzzle](../Path_of_Puzzle_Scripts/README.md)에서 ~Data / RunInfo / GameProgressInfo 3계층으로, [Twilight & Troupe](../Twilight_and_Troupe_Scripts/README.md)에서 Data / Info 규칙으로 이어졌다.

### 출시에 필요한 것들

`GPGSManager.cs`로 Google Play Games 로그인과 클라우드 세이브를 붙였고, `PlayTimeUpdate.cs`가 1초마다 플레이 시간을 누적해 저장한다.

### 모바일 조작

맵은 핀치와 휠로 확대·축소하고(`MapCameraController.cs`), 드래그를 놓으면 플레이어 위치로 되돌아온다(`ScrollSnapToPlayer.cs`). 팝업이 떠 있는 동안에는 `DoNotTuch.cs`가 카메라 줌을 잠가, 팝업 위에서 핀치가 맵으로 새는 것을 막는다.

## 구성

스크립트는 `Scripts/` 에, 저장 대상이 되는 진행 정보 클래스는 `Data/` 에 있다. 역할로 묶으면 이렇다.

| 역할 | 파일 |
|---|---|
| 맵 | `MapMain` · `MapManager` · `HexTile` · `MapCameraController` · `MapPlayerController` · `MapOnclickTileEvent` · `SecondStage` · `MapBotButton` · `ScrollSnapToPlayer` · `DoNotTuch` |
| 카드 · 덱 | `ActiveCard02` · `ActiveDeckCard` · `ActiveDeckPopup` · `PrepareCard02` · `PrepareCardHolder` · `PrepareDeckPopup` · `RandomPrepareCard` · `EnforcePopup` |
| 아이템 | `ItemPrefab` · `ItemPopup` · `ItemDesc` · `Item_Btn` |
| 이벤트 · 진행 | `GameMain` · `EventPopUp` · `AnimalSelect` · `AnimalLv` · `SecondStage` |
| UI 공통 | `HeadPlayerInfoSet` · `StatusPopup` · `TutorialPopup` · `MessageLog` · `BackgroundChanger` · `BattleBotButton` · `ScrollContentSizeChanger` · `SceneStartSet` |
| 저장 · 플랫폼 | `MapManager` · `PlayManager` · `PlayTimeUpdate` · `GPGSManager` · `Data/` |

## 파일 목록

### `Scripts`

| 파일 | 설명 |
|---|---|
| `ActiveCard02.cs` | 액티브 카드 한 장의 표시. id와 강화 여부에 따라 이미지·이름·수치·설명을 채운다. |
| `ActiveDeckCard.cs` | 덱에 들어간 액티브 카드 한 줄. 카드 id로 이름과 타입 아이콘을 세팅한다. |
| `ActiveDeckPopup.cs` | 액티브 덱 편성 팝업. 보유 카드와 덱을 나란히 그리고, 카드를 눌러 넣고 빼며 덱 장수를 갱신한다. |
| `AnimalLv.cs` | 동물 레벨 표시. 값이 실제로 바뀐 경우에만 아이콘·레벨 연출을 갱신한다. |
| `AnimalSelect.cs` | 시작 동물 선택 화면. 고른 동물의 프레임을 강조하고 선택을 확정한다. |
| `BackgroundChanger.cs` | 전투·맵 상황에 맞춰 배경 이미지를 교체한다. |
| `BattleBotButton.cs` | 전투 화면 하단 버튼 바. 아이템 버튼과 강조 연출 상태를 관리한다. |
| `DoNotTuch.cs` | 이 오브젝트가 켜져 있는 동안 맵 카메라의 확대·축소를 잠근다. 팝업 위에서 핀치가 맵으로 새는 것을 막는다. |
| `EnforcePopup.cs` | 카드 강화 팝업. 대상 카드를 띄우고 강화 확정을 받는다. |
| `EventPopUp.cs` | 맵 이벤트 진행 팝업. JSON 이벤트 데이터를 읽어 텍스트를 단계별로 넘기고, 결과에 따라 보상 아이템을 지급한다. |
| `GPGSManager.cs` | Google Play Games 로그인과 클라우드 세이브 연동. |
| `GameMain.cs` | 인게임 진입점. 적·맵 데이터를 로드하고 클리어·실패 처리와 씬 전환을 맡는다. |
| `HeadPlayerInfoSet.cs` | 상단 정보 바 표시 — 체력·기력·용기·골드. |
| `HexTile.cs` | 헥사 타일 한 칸. 지역·타입 구분과 좌표(row·col·id)를 들고, 자기 위치 계산과 상태 갱신을 스스로 한다. |
| `ItemDesc.cs` | 아이템 설명창. 대상 위치에 맞춰 이름·설명을 띄우고 닫는다. |
| `ItemPopup.cs` | 아이템 목록 팝업. 보유 아이템을 다시 그리고 선택·사용 확인을 받는다. |
| `ItemPrefab.cs` | 아이템 한 칸. 짧게 누르면 사용, 길게 누르면 설명창이 열리도록 입력 시간을 재서 나눈다. |
| `Item_Btn.cs` | 아이템 창을 여는 하단 버튼. |
| `MapBotButton.cs` | 맵 화면 하단 버튼 바. 전투·준비·상태·아이템 팝업의 열고 닫기를 한곳에서 관리한다. |
| `MapCameraController.cs` | 맵 카메라. 핀치와 휠 확대·축소를 최대·최소 크기 안에서 처리하고 스크롤과 연동한다. |
| `MapMain.cs` | 맵 화면 총괄. 스테이지 번호로 반경을 정해 헥사 맵을 런타임 생성하고(Axial → 직교 좌표 변환), 타일 클릭·플레이어 이동·저장 데이터 반영을 처리한다. |
| `MapManager.cs` | 맵 도메인의 데이터·저장 담당. 정적 데이터는 딕셔너리로 캐싱하고, 진행 정보는 도메인별 JSON 파일로 저장·복원한다. |
| `MapOnclickTileEvent.cs` | 타일을 눌렀을 때 확률로 목적지가 어긋나는 효과와 그 안내 메시지 처리. |
| `MapPlayerController.cs` | 맵 위 플레이어 말. 이동 처리와 이동에 따른 기력 소모를 맡는다. |
| `MessageLog.cs` | 화면에 짧은 안내 메시지를 띄우는 공용 로그. |
| `PlayManager.cs` | 플레이 기록(누적 시간 등)의 저장·복원 담당. |
| `PlayTimeUpdate.cs` | 1초마다 플레이 시간을 누적해 저장한다. |
| `PrepareCard02.cs` | 준비 카드 한 장의 표시. |
| `PrepareCardHolder.cs` | 준비 카드 슬롯. 장착·미장착 상태를 나눠 보여준다. |
| `PrepareDeckPopup.cs` | 준비 덱 편성 팝업. 보유 카드와 덱 슬롯을 그리고 교체를 처리한다. |
| `RandomPrepareCard.cs` | 준비 카드를 무작위로 뽑아 표시한다. |
| `SceneStartSet.cs` | 씬 시작 시 맵·UI 카메라 스택과 레터박스를 맞추려던 스크립트. 지금은 본문이 전부 주석 처리돼 있다. |
| `ScrollContentSizeChanger.cs` | 스크롤 콘텐츠 크기를 자식 개수와 그리드 설정에 맞춰 다시 계산한다. |
| `ScrollSnapToPlayer.cs` | 드래그를 놓으면 플레이어 위치로 부드럽게 스크롤을 되돌린다. |
| `SecondStage.cs` | 2스테이지 전용 이동 효과. 확률에 따라 목적지 타일이 앞뒤로 바뀐다. |
| `StatusPopup.cs` | 능력치 팝업. 공격·마법·방어·최대 체력과 남은 스탯 포인트를 보여준다. |
| `TutorialPopup.cs` | 튜토리얼 팝업 열고 닫기. |

### `Data`

저장 대상이 되는 런타임 진행 정보다. 정적 데이터(MapData·EventData)와 구분해 따로 둔다.

| 파일 | 설명 |
|---|---|
| `EventInfo.cs` | 이벤트 진행 정보 — 이벤트 id와 어디까지 읽었는지(텍스트 번호). |
| `MapInfo.cs` | 맵 진행 정보 — 스테이지·맵 id·플레이어 위치·이벤트 맵 여부와 타일 목록. |
| `TileInfo.cs` | 타일 한 칸의 진행 정보 — 좌표·상태·이동 가능 여부. |

## 선별 기준

이 프로젝트는 SVN으로 협업해서 이 저장소에는 원본 커밋 이력이 없고, 작성자 주석 규칙도 없었다.
그래서 다른 폴더처럼 표기나 git 이력으로 거르지 않고, 직접 작성한 파일을 손으로 추려 올렸다.
일부 파일에는 `// 김형진` · `// 작성 : 김형진` 표기와 작업 날짜가 주석으로 남아 있다.

## 참고

- `SceneStartSet.cs` 는 본문이 전부 주석 처리된 상태다. 카메라 스택·레터박스 처리를 다른 방식으로 바꾸면서 남은 파일이다.
- `SecondStage.cs` 와 `MapOnclickTileEvent.cs` 는 `OnSecondEffect` 로직이 겹친다. 뒤엣것이 안내 메시지와 아이템 팝업 연결을 더 들고 있다.
