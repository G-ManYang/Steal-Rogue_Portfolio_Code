# Path of Puzzle

> 룬 기반 로그라이크 턴제 RPG

**팀 규모** · 6인  
**기간** · 2026.05.04 ~ 05.22 (3주)  
**담당** · 코어 게임 루프 — 데이터 계층 · 층 진행 · 룬 슬롯 · 상태 머신  
**결과** · 3주 만에 완결된 모바일 빌드 (QA·밸런싱 포함)  
**기술** · Unity 2021.3 / URP · C# · Newtonsoft JSON  

원본 저장소 `workspace/Team_HexaPlay/Dev/Unity/Path_of_Puzzle` 에서 직접 작성한 C# 스크립트 **49개**를 폴더 구조 그대로 옮긴 것이다. 경로 기준은 `Assets/02.Script/` — 그 밖의 경로는 `Assets/` 기준.

## 맡아서 만든 것

### 데이터 생명주기를 3계층으로 분리

값이 **언제까지 살아 있어야 하는지**로 계층을 갈랐다. `02.Data/Data/`의 ~Data는 기획이 정한 읽기 전용 고정값(JSON 로드 후 딕셔너리 캐싱), `02.Data/Info/RunInfo.cs`는 한 판 동안만 유지되고 런이 끝나면 버려지며, `GameProgressInfo.cs`는 판을 넘어 누적된다. 도감(`EnemyCollectionInfo` · `RuneCollectionInfo`)도 이 계층에 놓인다.

### 한 층의 진행 사이클

`10.System/FloorSystem/FloorSystem.cs`가 층 진입과 적 배치를, `10.System/RewardSystem/RewardSystem.cs`가 보상 3장 생성과 적용을, `10.System/SkillSystem/RuneSlotSystem.cs`가 룬 장착을 맡고 다시 다음 층으로 돌아온다. 각 컨트롤러가 FloorSystem을 직접 부르지 않고 OnMoveNextFloor 이벤트를 발행하면 FloorSystem이 구독하는 구조라 결합도가 낮다. 층 이동은 canUpFloor 플래그로 한 사이클에 한 번만 허용해 연타·동시 이벤트로 두 층이 올라가는 문제를 막았다.

### 룬 슬롯 스킬 시스템

`08.Interface/IRuneSkill.cs` 하나로 스킬의 계약을 정하고, `09.StrategySkill/BaseRuneSkill.cs`가 공통 조회를 처리해 개별 스킬은 효과만 쓴다. `RuneSkillFactory.cs`가 RuneData의 skillType·id로 구체 클래스를 분기하고, 장착·게이지·발동은 순수 로직(`RuneSlotSystem.cs`)과 표시(`RuneSlotUI.cs`)로 나눴다.

### 상태 머신으로 묶은 게임 흐름

`01.Core/StateMachine.cs`와 `08.Interface/IState.cs` 위에 선택·퍼즐·전투·게임오버·클리어 상태를 올렸다(`05.State/`). 상태는 서로를 직접 부르지 않고 자기 진입·종료만 책임진다.

### 6인 병렬 개발에서 배운 것

DataManager·GameManager 같은 코어가 모든 기능의 공통 경유지였고, 브랜치가 기능이 아니라 작업자 단위로 갈려 머지마다 충돌이 났다. 인터페이스와 이벤트 구독을 도입해 기능 추가 때 코어 파일을 고칠 일을 줄인 것이 이때의 대응이고, 이후 프로젝트에서 기능 단위 브랜치와 PR 리뷰를 먼저 규칙으로 세운 계기가 됐다.

## 폴더 구성

| 폴더 | 내용 | 파일 |
|---|---|---|
| `01.Core` | 게임 매니저, 범용 상태 머신, 터치 이펙트. | 3 |
| `02.Data` | 정적 데이터 로드 전담 매니저. | 1 |
| `02.Data/Data` | 시트에서 온 정적 데이터와 공용 밸런스 계산식. | 2 |
| `02.Data/Enum` | 속성·등급·스킬·버프 등 열거형 정의. | 6 |
| `02.Data/Info` | 런타임 상태 계층 — 한 판 동안의 값과 판을 넘어 누적되는 값. | 12 |
| `03.View` | 적 겉모습과 애니메이션 종료 통지. | 3 |
| `04.Controller` | 적 컨트롤러·스포너 풀과 체인 결과 전달 객체. | 3 |
| `05.State` | 상태 머신에 물리는 게임 흐름 상태들. | 5 |
| `07.Util` | 공용 유틸리티, 열거형 파서, 버튼 사운드. | 3 |
| `08.Interface` | 상태·룬 스킬 계약 인터페이스. | 2 |
| `09.StrategySkill` | 룬 스킬 구현체의 공통 기반. | 1 |
| `10.System/FloorSystem` | 층 단위 진행 관리. | 1 |
| `10.System/RewardSystem` | 보상 생성과 적용. | 1 |
| `10.System/SkillSystem` | 룬 슬롯 장착·게이지·발동과 그 UI. | 4 |
| `99.TestGame/HJ/Script` | 본인 테스트 폴더. | 1 |
| `Editor` | 엑셀 → JSON·C# 변환 툴. | 1 |

## 파일 목록

### `01.Core`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `GameManager.cs` | 김형진 | 런의 시작·이어하기·종료·초기화와 게임오버/클리어 씬 전환을 총괄한다. |
| `StateMachine.cs` | 김형진 | IState 구현체를 교체하며 실행하는 범용 상태 머신. |
| `TouchEffectSpawner.cs` | 김형진 | 터치한 자리에 이펙트를 띄운다. 미리 만들어 둔 풀에서 꺼내 쓰고 크기·알파를 시간에 따라 바꾼다. |

### `02.Data`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `DataManager.cs` | 김형진 | 룬·층·적·버프·디버프 등 정적 데이터(JSON) 로드와 런 진행 데이터 보관을 전담한다. |

### `02.Data/Data`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `BalanceFomula.cs` | 김형진 | 공격력·체력 성장처럼 여러 시스템이 함께 쓰는 밸런스 계산식을 상수와 함께 한곳에 모은 정적 클래스. |
| `RuneData.cs` | 김형진 | 룬 한 종류의 정적 데이터. 등급별 효과(GradeItem)를 함께 담는다. |

### `02.Data/Enum`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `BuffType.cs` | 김형진 | 버프·디버프 종류 열거형. |
| `ElementType.cs` | 김형진 | 퍼즐 블록과 적의 속성 종류 열거형. |
| `EnemyGradeType.cs` | 김형진 | 적 등급(일반·엘리트·보스) 열거형. |
| `EnemyState.cs` | 김형진 | 적의 행동 상태 열거형. |
| `RarityType.cs` | 김형진 | 룬 등급(희귀도) 열거형. |
| `SkillType.cs` | 김형진 | 룬 스킬 종류 열거형. |

### `02.Data/Info`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `BattleInfo.cs` | 김형진 | ─── 플레이어 ──────────────────────────────────────────── |
| `BuffInfo.cs` | 김형진 | 버프 한 종류의 런타임 정보(지속 턴·수치·중첩 여부). |
| `DebuffInfo.cs` | 김형진 | 디버프 한 종류의 런타임 정보. JSON에서 직접 읽고 쓸 수 있도록 일반 속성으로 정의한다. |
| `EnemyCollectionInfo.cs` | 김형진 | 적 도감 정보. 적 id별 처치 횟수를 누적한다. |
| `EnemyInfo.cs` | 김형진 | 현재 전투 중인 적 정보 |
| `GamePlayInfo.cs` | 김형진 | 플레이 시간·볼륨 설정 등 런과 무관하게 유지되는 게임 전역 정보. |
| `GameProgressInfo.cs` | 김형진 | 판을 넘어 누적되는 진행 정보(최고 층, 영구 성장치, 포인트). 런이 끝나도 살아남는 계층이다. |
| `RewardInfo.cs` | 김형진 | 보상 팝업에서 실제로 사용하는 보상 정보. RewardData / BuffData 어느 쪽에서 왔든 이 형태로 통일합니다. |
| `RunInfo.cs` | 김형진 | 런 진행 중 변하는 모든 상태값. 런 시작 시 RunDefaultData 기본값으로 초기화. 게임 오버, 또는 초기화 시 리셋 |
| `RuneCollectionInfo.cs` | 김형진 | 룬 도감 정보. 룬 id별 발견 여부를 기록한다. |
| `RuneInfo.cs` | 김형진 | 룬 한 개의 런타임 상태(현재 게이지, 장착 슬롯 인덱스). |
| `SpecialRewardInfo.cs` | 김형진 | 보상 팝업에서 실제로 사용하는 보상 정보. RewardData / BuffData 어느 쪽에서 왔든 이 형태로 통일합니다. |

### `03.View`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `EnemyActor.cs` | 김형진 | 적의 겉모습 담당. 적 데이터에 맞춰 애니메이션 클립을 갈아끼우고 상태별 모션을 재생한다. |
| `OnDieAnimationEnd.cs` | 김형진 | 사망 애니메이션 종료를 알리는 StateMachineBehaviour. |
| `OnNonLoopAnimationEnd.cs` | 김형진 | 비반복 애니메이션 종료를 알리는 StateMachineBehaviour. |

### `04.Controller`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `ChainResult.cs` | 김형진 | 퍼즐 보드에서 성립한 체인 한 번의 결과(속성·체인 수·콤보 수·약점 여부)를 전투 쪽으로 넘기는 값 객체. |
| `EnemyController.cs` | 김형진 | 적 한 마리의 생성·공격·피격·사망 처리와 데이터 노출을 담당한다. |
| `EnemySpawnerPool.cs` | 김형진 | 적 스포너 풀 클래스입니다. 적을 생성하고 관리하는 역할을 합니다. |

### `05.State`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `BattleState.cs` | 김형진 | 전투 상태. 상태 머신에서 전투 구간의 진입·종료와 이벤트 연결을 맡는다. |
| `GameClearState.cs` | 김형진 | 게임 클리어 상태. |
| `GameOverState.cs` | 김형진 | 게임 오버 상태. |
| `PuzzleState.cs` | 김형진 | 퍼즐 조작 상태. 턴 시작 요청을 TurnController에 알린다. |
| `SelectState.cs` | 김형진 | 선택 상태(보상·룬 등 플레이어가 고르는 구간). |

### `07.Util`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `ButtonSystem.cs` | 김형진 | 버튼음 출력 기능 분화 및 사운드 매니저를 통한 재생 |
| `EnumParser.cs` | 김형진 | 시트에서 읽은 문자열을 각종 열거형으로 변환하는 정적 파서. |
| `Util.cs` | 김형진 | 프로젝트 공용 정적 유틸리티. 게임 시작 시 자동 실행되는 초기화 어트리뷰트 등을 제공한다. |

### `08.Interface`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `IRuneSkill.cs` | 김형진 | 룬 스킬 한 개가 구현해야 하는 계약(발동·패시브). |
| `IState.cs` | 김형진 | 상태 머신이 요구하는 상태의 계약(Enter/Execute/Exit). |

### `09.StrategySkill`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `BaseRuneSkill.cs` | 김형진 | 룬 스킬 구현체들의 공통 기반. 자기 RuneData·RuneInfo 조회를 여기서 처리해 개별 스킬은 효과만 쓰면 된다. |

### `10.System/FloorSystem`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `FloorSystem.cs` | 김형진 | 층 단위 진행 관리. 층 시작·상승, 층별 적 배치, 게임오버·클리어 처리를 담당한다. |

### `10.System/RewardSystem`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `RewardSystem.cs` | 김형진 | 보상 3장 생성과 선택된 보상 적용. Status·Heal·랜덤 슬롯의 구성 규칙을 코드로 고정한다. |

### `10.System/SkillSystem`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `RuneSkillFactory.cs` | 김형진 | RuneData의 skillType 또는 id로 구체 스킬 클래스를 분기 생성한다. |
| `RuneSlotController.cs` | 김형진 | 룬 슬롯의 입력·게이지 충전·발동을 UI와 이어주는 컨트롤러. 체인 결과와 턴 변화를 받아 슬롯 상태를 갱신한다. |
| `RuneSlotSystem.cs` | 김형진 | 룬 슬롯의 장착·해제·게이지 누적·발동·패시브 일괄 처리를 담당하는 순수 로직. |
| `RuneSlotUI.cs` | 김형진 | 룬 슬롯 한 칸의 표시. 게이지·발동 준비 상태·등급별 색과 발동 이펙트를 그린다. |

### `99.TestGame/HJ/Script`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `MonsterGeneratorTest.cs` | 김형진 | 적 생성 흐름을 확인하기 위한 테스트용 스크립트. |

### `Editor`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `ExcelToJsonConverter.cs` | 김형진 | 엑셀 시트를 JSON과 C# 데이터 클래스로 변환하는 에디터 툴. 헤더·타입 행 순서를 자동 감지하고 빈 셀을 경고한다. |

## 어떤 기준으로 골랐나

1. 파일 헤더·클래스 서머리의 **첫 `작성자` 표기**가 김형진(또는 이전에 쓰던 이름 만양)인 파일.
2. 작성자 표기가 비었거나 아예 없지만, 원본 저장소의 **git 최초 생성 커밋 작성자가 본인**인 파일.

`수정자:` · `Modifier:` · `2차 작성자` 표기는 작성자로 세지 않았다 — 남이 쓴 파일을 고친 것이지 쓴 것이 아니다.
서드파티 애셋과 자동 생성물(Input System 액션 클래스, 엑셀 컨버터가 만드는 데이터 클래스)도 제외했다.
사본의 작성자 표기는 **김형진으로 통일**했다. 표기가 없던 파일에는 `// 작성자: 김형진` 을 넣었고, 원본 프로젝트 파일은 건드리지 않았다.

## 참고

- 코어 루프 중 전투 판정(BattleSystem)과 턴 진행(TurnController), 보상 UI 컨트롤러는 팀원이 작성한 파일이라 이 폴더에 포함하지 않았다. 여기 있는 것은 데이터 계층·층 진행·룬 슬롯·상태 머신 쪽이다.
- `02.Data/Data/`의 BuffData·EnemyData·FloorData 등은 엑셀 컨버터가 생성하는 파일이라 제외했다. 직접 쓴 `RuneData.cs`와 `BalanceFomula.cs`만 남겼다.
