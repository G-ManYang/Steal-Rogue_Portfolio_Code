# Twilight & Troupe

> 2인 코옵 소울라이크

**팀 규모** · 4인 (기획·아트·프로그래머 혼성)  
**기간** · 2026.07 ~ 진행 중  
**담당** · 전투 시스템 · Excel-JSON 데이터 파이프라인  
**기술** · Unity 2022.3 / URP · C# · Mirror(네트워킹) · FMOD(사운드)  

원본 저장소 `workspace/Team_Ember/Dev/Project_TT (폴더명 Project_TT)` 에서 직접 작성한 C# 스크립트 **93개**를 폴더 구조 그대로 옮긴 것이다. 경로 기준은 `Assets/1.Scripts/` — 그 밖의 경로는 `Assets/` 기준.

## 맡아서 만든 것

### 적 AI — 상태 소유권을 코드가 강제하게

적의 상태를 일반(Idle·Patrol·Investigate)과 전투(Chase·Attack)로 나누고, **누가 그 상태를 바꿀 수 있는지**를 `4.Enemy/EnemyStateAuthority.cs` 한곳에서 판별한다. 전환 창구도 패턴용(RequestStateChange)과 컨트롤러용(ForceStateChange)으로 나눠, 권한 밖 요청은 에디터 경고로 잡힌다. 어그로는 진입 70 / 이탈 30의 비대칭 임계값을 둬 경계에서 상태가 떨리지 않게 했다. 판단은 `EnemyAggroSystem.cs` · `EnemyPatrolRoute.cs`로 빼고 컨트롤러는 실행만 맡는다.

### 데이터 기반 전략 패턴

"무엇을 할지"를 `4.Enemy/Pattern/IEnemyPattern.cs`로 떼어내, 새 적 타입을 추가할 때 EnemyController를 건드리지 않는다. 시트의 patternId를 `EnemyPatternFactory.cs`가 명시 등록 딕셔너리에서 찾아 **매번 새 인스턴스**로 만든다 — 패턴이 콤보 카운트·후퇴 타이머 같은 상태를 들고 있어 캐싱해 공유하면 안 되기 때문이다. 리플렉션을 쓰지 않은 이유는 클래스 리네임 안전성과 IL2CPP 코드 스트리핑이다.

### 직접 구현한 키네마틱 캐릭터 컨트롤러

`1.Core/KCC/KinematicCharacterController.cs` — Rigidbody 물리에 이동을 맡기지 않고 매 이동마다 캡슐 캐스트로 충돌을 직접 푼다. 계단은 턱 높이를 실측해 필요한 만큼만 올리고(StepUp), 경사에서는 이동 벡터를 지면 법선에 투영하며, 겹침은 ComputePenetration으로 밀어낸다. 느린 하강일 때만 판정 범위를 넓혀 계단을 자연스럽게 내려간다(SnapDown). 인스펙터는 `Editor/KCCEditor.cs`.

### 전투 — 계산과 차감의 분리

데미지·포이즈 **계산**은 `1.Core/Combat/CombatManager.cs`가, 실제 **차감**은 대상의 `CombatVitals`가 맡는다. 계산 입력은 `DamageContext.cs` 하나로 모으고, 맞는 쪽은 `IDamageable` · `IPoiseBreakable` · `IGuardable` · `IAttackTypeResistant` 중 필요한 계약만 구현한다 — 상자처럼 포이즈가 없는 대상은 IDamageable만 구현하면 된다.

### 데이터 파이프라인

`Editor/ExcelToJsonConverter.cs` — 기획자가 엑셀만 수정하면 JSON과 C# 클래스가 함께 생성된다. 생성 파일은 재변환 때마다 덮어써지므로 손으로 쓰는 코드는 partial 확장 파일(`4.Enemy/EnemyData.combat.cs`)에 따로 둔다.

### 코옵 네트워킹 (Mirror)

`8.Server/TTNetworkManager.cs`가 세션과 스폰을, `3.Player/PlayerNetworkAuthority.cs`가 로컬 플레이어 전용 컴포넌트 차단을, `PlayerNetworkSync.cs` · `4.Enemy/EnemyNetworkSync.cs`가 상태 전달을 맡는다. 접속은 `8.Server/InviteCode.cs`의 짧은 코드로 한다.

### 빌드 자동화

`Editor/BuildScript.cs`가 배치 모드 빌드 진입점이고, `Editor/Utils/DiscordBuildNotifier.cs`가 성공·실패를 Discord로 알린다. GitHub Actions와 self-hosted 러너로 main 머지부터 배포·알림까지 이어진다.

## 폴더 구성

| 폴더 | 내용 | 파일 |
|---|---|---|
| `1.Core/Camera` | 카메라 리그와 락온 타깃 탐색·전환. | 2 |
| `1.Core/Combat` | 데미지·포이즈 계산 파이프라인과 전투 대상들이 구현하는 계약 인터페이스. | 12 |
| `1.Core/Editor` | 에디터 편의 도구. | 1 |
| `1.Core/Effect` | 이펙트 풀링과 전투 이벤트 연결, 데미지 텍스트. | 8 |
| `1.Core/InputSystem` | 게임패드·UI 입력 처리와 입력 컨텍스트 게이팅. | 4 |
| `1.Core/KCC` | 캡슐 캐스트 기반 키네마틱 캐릭터 컨트롤러. | 1 |
| `1.Core/Util` | 공용 유틸리티와 개발용 FPS 오버레이. | 2 |
| `2.Data` | 정적 데이터 로드 매니저. | 1 |
| `2.Data/Data` | 무기 애니메이션 세트 애셋. | 1 |
| `3.Player` | 플레이어 구성 요소 — 행동·스탯·전투 상태·네트워크 동기화. | 12 |
| `4.Enemy` | 적 유닛 — 상태 소유권, 어그로, 순찰, 네트워크 동기화. | 14 |
| `4.Enemy/Pattern` | 적 행동 규칙 인터페이스와 팩토리, 기본 근접 패턴. | 3 |
| `6.UI` | 로딩 화면과 게임패드 UI 보조. | 4 |
| `6.UI/InGame` | 인게임 UI 진입점과 카메라 연출. | 3 |
| `6.UI/LobbyUI` | 로비·대기실 — 캐릭터 선택, 초대 코드 접속, 준비/시작 흐름. | 8 |
| `6.UI/PlayerHUD` | 플레이어·아군 HUD 게이지. | 3 |
| `8.Server` | 코옵 세션 — NetworkManager 확장, 초대 코드, 적 배치. | 5 |
| `99.TestFolders/BSH/SH/Scripts/UI` | 설정창 탭 버튼 (팀원 폴더 안에 작성한 것). | 1 |
| `99.TestFolders/PHR/HR/Scripts` | 인벤토리·장비 런타임 상태 (멀티플레이용으로 재구성한 것). | 2 |
| `99.TestFolders/PHR/HR/Scripts/Passive` | 패시브 스탯 계산. | 1 |
| `Editor` | 데이터 컨버터, 빌드 스크립트, 커스텀 인스펙터. | 3 |
| `Editor/DoubleL` | 무기 본 리타게팅 툴. | 1 |
| `Editor/Utils` | 빌드 알림. | 1 |

## 파일 목록

### `1.Core/Camera`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `CameraRig.cs` | 김형진 | 카메라 리그: 위치는 항상 타깃(플레이어)을 따라가고, 회전은 Look 입력이 있을 때만 갱신한다 (입력 없으면 마지막 각도 그대로 유지). |
| `LockOnSystem.cs` | 김형진 | 락온 타깃의 탐색/유지/해제/전환을 전담한다. 락온 상태(IsLockedOn, CurrentTarget)의 소유자는 이 클래스 하나다 - PlayerInputHandler는 버튼 눌림(OnLockOn)과 Look… |

### `1.Core/Combat`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `AttackType.cs` | 김형진 | 공격 판정 타입. 대상의 속성 저항(strikeResist 등)을 어떤 값으로 조회할지 결정한다. |
| `CombatManager.cs` | 김형진 | 데미지/포이즈 데미지 계산을 전담하는 싱글톤. 실제 HP/Poise 차감은 대상의 IDamageable 구현체에 위임한다 (CombatManager는 계산만, 차감은 대상이). |
| `CombatVitals.cs` | 김형진 | 런타임 HP/Poise 보유 및 변경 이벤트 발행을 담당한다. 플레이어/적 공통으로 사용한다. 데미지 "계산"(공식 적용)은 CombatManager의 책임이고, 이 클래스는 계산된 최종값을 "차감"만 한다. |
| `DamageContext.cs` | 김형진 | 데미지 계산(기획서 1~5단계)에 필요한 입력값들을 한데 모은 구조체. CombatManager.CalculateDamage가 이 값들을 받아 단계별로 최종 데미지를 산출한다. |
| `IAttackTypeResistant.cs` | 김형진 | 공격 타입별 저항치를 제공하는 대상의 계약 (현재는 EnemyData 기반 적만 구현). |
| `ICombatStats.cs` | 김형진 | CharacterState&lt;T&gt;가 제네릭 제약으로 요구하는 최소 공통 스탯. |
| `IDamageable.cs` | 김형진 | 무기/공격에 맞을 수 있는 모든 대상의 최소 공통 계약. 캐릭터(플레이어/적)뿐 아니라 상자/항아리, 다운된 아군 등 "맞으면 반응하는 모든 것"이 구현한다. |
| `IGuardable.cs` | 김형진 | 가드로 정면 공격을 막을 수 있는 대상의 계약. TryGuard가 true를 반환하면 호출부(WeaponHitBox)는 HP/포이즈 데미지 적용을 모두 건너뛴다 (완전 무효화 + 넉백은 구현체 책임). |
| `IHealthReadable.cs` | 김형진 | 현재/최대 체력을 조회할 수 있는 대상의 계약. 로그/UI 등에서 "남은 체력"을 확인할 때 쓴다. |
| `IPoiseBreakable.cs` | 김형진 | 포이즈(강인도)와 크리티컬 개념을 가진 대상의 계약. 전투 캐릭터(플레이어/적)만 구현한다. 상자·항아리처럼 포이즈가 없는 대상은 IDamageable만 구현하고 이 인터페이스는 구현하지 않는다. |
| `WeaponAttackTypeResolver.cs` | 김형진 | 무기의 weaponType 문자열로 기본 공격 타입(AttackType)을 결정한다. 레이피어(rapier)는 찌르기(Pierce), 대검(great sword)은 베기(Slash). |
| `WeaponHitBox.cs` | 김형진 | 무기에 부착하는 히트박스. 공격 모션 전체가 아니라 일부 구간(타격이 실제로 일어나는 구간)만 켜져 있어야 하므로, 코드 타이머로 활성화 구간을 직접 제어한다 (Animation Event 대신, 빠른 진행을 위… |

### `1.Core/Editor`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `HiddenComponentRevealer.cs` | 김형진 | 선택한 오브젝트에서 HideFlags로 인스펙터에 숨겨진 컴포넌트를 다시 보이게 한다. |

### `1.Core/Effect`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `BloodEffectAdapter.cs` | 김형진 | KriptoFX VolumetricBloodFX 프리팹을 EffectSpawner의 풀에서 재사용할 수 있게 맞춰주는 어댑터. 에셋을 직접 고치면 업데이트 시 유실되므로, 바깥에서 보정하는 방식을 택했다. |
| `CombatEffectBinder.cs` | 김형진 | 전투 이벤트(피격·가드·크리티컬 등)와 이펙트를 잇는 바인더의 추상 기반 클래스. 트리거·타이밍 열거형을 함께 정의한다. |
| `DamageText.cs` | 김형진 | 피격 시 월드 공간에 뜨는 데미지 숫자. 위로 떠오르며 서서히 사라지고, 항상 카메라를 향한다. 생성·반납은 EffectSpawner가 맡고, 이 클래스는 한 번의 표시 연출만 담당한다. |
| `EffectInstance.cs` | 김형진 | 풀에서 꺼내 재생 중인 이펙트 하나의 런타임 상태(Info)를 관리한다. 정적 원본은 프리팹 자체이고, 이 컴포넌트는 "지금 재생 중인 인스턴스"만 다룬다. |
| `EffectSpawner.cs` | 김형진 | 이펙트 프리팹을 풀링해서 재생하는 싱글톤. 프리팹 참조 자체를 풀의 키로 쓴다. 이펙트 "목록"(enum·중앙 테이블)을 이 클래스가 들지 않는 것이 설계의 핵심이다. |
| `EffectTrigger.cs` | 김형진 | 이름으로 호출할 이펙트 하나. 인스펙터에서 목록으로 편집한다. |
| `IEffectDuration.cs` | 김형진 | 파티클이 아니라 자체 연출로 재생 길이가 정해지는 이펙트가 구현한다 (데미지 텍스트 등). |
| `XWeaponTrailController.cs` | 김형진 | 무기에 붙은 X-WeaponTrail을 공격 구간에만 켜고 끈다. 트레일은 생성·반납이 아니라 켜고 끄는 지속 연출이라 EffectSpawner를 거치지 않는다. |

### `1.Core/InputSystem`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `InputContext.cs` | 김형진 | 입력 컨텍스트. 현재 어떤 입력을 받아들일지 결정한다. Gameplay가 아닐 때는 PlayerInputHandler가 게임플레이용 입력 이벤트를 발행하지 않아, 캐릭터 행동과 어그로 발생이 자연스럽게 함께 멈춘다. |
| `PlayerInputHandler.cs` | 김형진 | 게임패드 입력을 읽어 이벤트로 발행하는 핸들러. PlayerController는 이 클래스의 이벤트를 구독하기만 하며, 서로 직접 참조하지 않는다(느슨한 결합). InputContext로 입력을 게이팅한다. |
| `UICursor.cs` | 김형진 | 마우스 커서의 잠금·표시를 한 곳에서 관리한다. 씬 오브젝트도 인스펙터 배선도 없이 스스로 붙는다 (UIInput과 같은 방식) - 로비처럼 PlayerInputHandler가 없는 씬에서도 똑같이 동작해야 하기… |
| `UIInput.cs` | 김형진 | UI 액션맵(PlayerControls.UI) 하나를 프로젝트 전체가 공유해 쓰기 위한 진입점. |

### `1.Core/KCC`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `KinematicCharacterController.cs` | 김형진 | 캡슐 캐스트 기반의 키네마틱 캐릭터 컨트롤러. Rigidbody 물리에 이동을 맡기지 않고, 매 이동마다 직접 캡슐 캐스트로 충돌을 풀어 위치를 계산한다. |

### `1.Core/Util`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `FrameCounter.cs` | 김형진 | 화면 좌상단에 FPS와 프레임 시간(ms)을 그리는 개발용 오버레이. |
| `Util.cs` | 김형진 | 프로젝트 공용 정적 유틸리티. 게임 시작 시 자동 실행되는 초기화 어트리뷰트 등을 제공한다. |

### `2.Data`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `DataManager.cs` | 박해령 | 정적 데이터(JSON) 로드·조회 전담 매니저. 인벤토리·장비·퀘스트·세이브 슬롯의 디스크 I/O를 이곳으로 모았다. |

### `2.Data/Data`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `WeaponAnimationSet.cs` | 김형진 | 무기 하나에 대응하는 애니메이터 오버라이드 컨트롤러를 들고 있는 애셋. WeaponData.cs는 엑셀 컨버터가 매번 덮어쓰는 자동 생성 파일이라(비-partial 필드 전제), AnimationClip·Anim… |

### `3.Player`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `Player.cs` | 김형진 | 플레이어 한 명을 구성하는 컴포넌트를 묶는 진입점. 외형 프리팹 대응표(PlayerVisualData)를 함께 둔다. |
| `PlayerActionType.cs` | 김형진 | 플레이어가 "실제로 수행한" 단발 행동(사건)의 종류. 입력이 들어온 것이 아니라 행동이 성립한 순간을 가리킨다. |
| `PlayerActor.cs` | 김형진 | 플레이어의 모션 재생 담당. 공격 종류와 네트워크 전송용 행동 열거형을 함께 정의한다. |
| `PlayerCharacterSync.cs` | 김형진 | 로비에서 고른 캐릭터를 인게임 플레이어에게 나르는 어댑터. Player는 네트워크를 모르는 채로 두고(PlayerNetworkSync·PlayerNetworkAuthority와 같은 방식) 이 컴포넌트만 Mirr… |
| `PlayerCombatEffectBinder.cs` | 김형진 | 플레이어의 전투 이벤트에 이펙트를 연결한다. 인스펙터에서 프리팹만 어사인하면 되고 코드 수정은 필요 없다. 적 쪽과 달리 가드 성공(GuardBlocked)·패리 성공(Parried)까지 다룬다. |
| `PlayerCombatVitals.cs` | 김형진 | CharacterState&lt;PlayerStats&gt;의 구체화. Unity는 제네릭 MonoBehaviour를 컴포넌트로 직접 GameObject에 붙일 수 없으므로, 플레이어/적마다 이렇게 빈 구체 클래… |
| `PlayerController.cs` | 김형진 | PlayerInputHandler의 이벤트를 구독해 실제 캐릭터 행동(이동, 공격 등)으로 변환한다. 의존 방향: PlayerController -> PlayerInputHandler (단방향). |
| `PlayerNetworkAuthority.cs` | 김형진 | 로컬 플레이어에게만 필요한 컴포넌트를 원격 플레이어에서 꺼두는 권위 바인더. NetworkIdentity와 같은 오브젝트(Player_Base 루트)에 붙인다 - 자동 탐색이 자기 자식 계층만 훑기 때문이다. |
| `PlayerNetworkSync.cs` | 김형진 | 플레이어 한 명의 상태를 다른 클라이언트에 실어 나르는 네트워크 어댑터. NetworkIdentity와 같은 오브젝트(Player_Net 루트)에 붙인다 - Mirror는 같은 오브젝트의 NetworkBehavi… |
| `PlayerStateType.cs` | 김형진 | 플레이어의 "지속되는" 이동 상태. 순간 사건(PlayerActionType)과 달리, 한동안 유지되는 상태를 가리킨다. 이벤트로 한 번 발행하는 것이 아니라, "지금 어떤 이동 상태인지"를 조회하는 용도로 쓴다. |
| `PlayerStats.cs` | 김형진 | 플레이어의 정적 스탯(최대치 개념). 현재 HP·포이즈 같은 런타임 변동값은 CombatVitals가 따로 보유한다. |
| `PlayerVisualBody.cs` | 김형진 | 외형(Visual) 프리팹이 자기 몸 치수를 선언하는 컴포넌트. 캐릭터마다 체형이 달라 같은 캡슐로는 맞지 않으므로, 치수를 외형 쪽이 들고 있다가 Player가 외형을 붙인 뒤 읽어서 KinematicChara… |

### `4.Enemy`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `Enemy.cs` | 김형진 | 한 적 유닛을 구성하는 모든 컴포넌트(Controller/Actor/Vitals/Hitbox/Agent)를 묶어 총괄하는 진입점(Facade). |
| `EnemyActor.cs` | 김형진 | 적의 모션 재생 담당. 공격 종류와 네트워크 전송용 행동 열거형을 함께 정의한다. |
| `EnemyAggroSystem.cs` | 김형진 | 적 한 마리가 "누구를 얼마나 미워하는가"를 관리하는 순수 로직 (MonoBehaviour 아님). 2인 이상 협동을 전제로 하므로 어그로는 단일 수치가 아니라 플레이어별 게이지다. |
| `EnemyCombatEffectBinder.cs` | 김형진 | 적의 전투 이벤트에 이펙트를 연결한다. 인스펙터에서 프리팹만 어사인하면 되고 코드 수정은 필요 없다. 가드/패리는 적에 없으므로 그 항목을 지정해도 발동하지 않는다. |
| `EnemyCombatVitals.cs` | 김형진 | CombatVitals&lt;EnemyStats&gt;의 구체화. PlayerCombatVitals와 동일한 이유로 구체 클래스가 필요하다. |
| `EnemyController.cs` | 김형진 | 적의 실행 도구이자 상태 보관소. 이 클래스는 패턴이 내린 결정을 받아 NavMeshAgent 이동, 공격 실행, 상태 전환을 수행한다. |
| `EnemyDamageTextPresenter.cs` | 김형진 | 적이 데미지를 받을 때 머리 위에 데미지 숫자를 띄운다. 데미지 수치는 CombatVitals.OnDamaged가 알려주므로 맞은 쪽에서 구독한다 (때린 쪽인 WeaponHitBox는 계산 전 값만 알고 최종 데… |
| `EnemyData.combat.cs` | 김형진 | 컨버터가 자동 생성하는 EnemyData partial 확장. 자동 생성 파일(EnemyData.cs)은 시트 재변환 때마다 덮어써지므로, 손으로 쓰는 코드(인터페이스 구현/편의 프로퍼티)는 절대 그 파일에 넣지… |
| `EnemyNetworkSync.cs` | 김형진 | 적 한 마리의 HP·크리티컬(스태거) 상태를 다른 클라이언트에 실어 나르는 네트워크 어댑터. PlayerNetworkSync와 같은 패턴. |
| `EnemyPatrolRoute.cs` | 김형진 | 적의 순찰 경로와 활동(leash) 범위를 관리하는 순수 로직 (MonoBehaviour 아님). 경로는 '스폰 위치'를 시작점으로, 그 뒤에 지정된 순찰 포인트들을 순서대로 잇는다. |
| `EnemySensorUtility.cs` | 김형진 | 거리/시야각 판정처럼 여러 IEnemyPattern 구현체가 공통으로 필요로 하는 순수 계산을 모은 정적 유틸리티. 상태나 참조를 들고 있지 않으며, 입력값만으로 결과를 반환한다. |
| `EnemyState.cs` | 김형진 | 적의 거시적 행동 상태. EnemyController가 보유하며, IEnemyPattern 구현체들이 참조한다. |
| `EnemyStateAuthority.cs` | 김형진 | EnemyState를 '일반'과 '전투'로 나누고, 각 상태의 전환을 누가 주관하는지 정하는 정책 표. 적의 상태머신은 EnemyController와 IEnemyPattern 두 곳에 나뉘어 있다. |
| `PatrolMode.cs` | 김형진 | 순찰 경로 순환 방식. PingPong: 경로 끝에 도달하면 역방향으로 되돌아온다 (길목, 건물 내부 등 막힌 경로에 적합). |

### `4.Enemy/Pattern`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `EnemyPatternBasicmelee.cs` | 김형진 | 가장 단순한 기본 근접 적 패턴. 이 클래스는 "각 상태에서 무엇을 어떻게 하는가"(행동)만 담당한다. |
| `EnemyPatternFactory.cs` | 김형진 | patternId(시트 문자열) → IEnemyPattern 인스턴스 생성을 전담하는 팩토리. 리플렉션 대신 명시 등록을 쓴다 - 클래스 리네임에 안전하고, IL2CPP 코드 스트리핑 문제가 없다. |
| `IEnemyPattern.cs` | 김형진 | 적의 구체적인 행동 규칙(전투 중 무엇을 어떻게 할지)을 정의하는 인터페이스. 새로운 적 타입을 추가할 때는 EnemyController를 수정하지 않고 이 인터페이스의 새 구현체만 추가하면 된다. |

### `6.UI`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `ISceneInitializer.cs` | 김형진 | 무거운 초기화를 Awake/Start가 아닌 로딩 구간으로 옮기기 위한 인터페이스. 구현체는 Awake에서 SceneController.RegisterInitializer(this)를 호출한다. |
| `LoadingScreen.cs` | 김형진 | 씬 전환 중 표시되는 로딩 화면. SceneController가 소유하며 씬 전환과 무관하게 유지된다. |
| `UICancelTracker.cs` | 김형진 | Cancel(뒤로 = B/Q)을 지금 안쪽 단계가 가져가고 있는지 추적한다. Cancel은 "한 단계 뒤로"다. |
| `UIFirstSelectedOnEnable.cs` | 김형진 | 이 오브젝트가 활성화될 때 게임패드 Navigate가 움직일 첫 선택 대상을 EventSystem에 지정한다. |

### `6.UI/InGame`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `CameraManager.cs` | 김형진 | 인게임 카메라의 포스트 프로세싱을 제어한다. UI 팝업이 열리고 닫힐 때 피사계 심도를 켜고 끈다. |
| `InGameMenuTabController.cs` | 김형진 | 인게임 메뉴(InGameUIMenu)의 좌측 아이콘 바(UIBar/SelectUI)를 클릭하면 오른쪽 내용 패널을 전환한다. |
| `InGameUIManager.cs` | 김형진 | 인게임 UI의 진입점. 네트워크 스폰이 씬 UI의 OnEnable보다 늦기 때문에, 탐색 대신 로컬 플레이어 확정 이벤트를 구독해 연결한다. |

### `6.UI/LobbyUI`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `LobbyCharacterSelect.cs` | 김형진 | 대기실의 캐릭터 선택 흐름을 맡는다. Duo 대기실에서 CharacterChoice를 누르면 Solo 패널을 "선택기"로 열고, 거기서 캐릭터를 고른 뒤 선택 완료를 누르면 서버에 확정하고 대기실로 돌아온다. |
| `LobbyDuoPanel.cs` | 김형진 | 2인 플레이 패널의 접속 담당. 방을 여는 쪽은 "코드 생성"을 눌러 호스트가 되고, 들어가는 쪽은 남이 준 코드를 입력해 손님으로 붙는다. |
| `LobbyGameStartBtn.cs` | 김형진 | 로비의 게임 시작 버튼. 세션 여부에 따라 씬을 넘기는 방법이 갈린다. |
| `LobbyMenuBtnController.cs` | 김형진 | 로비 메뉴 버튼 흐름. 어느 패널을 열지 먼저 정하고 팝업은 마지막에 켠다 — 순서가 뒤바뀌면 OnEnable 시점에 대상이 정해져 있지 않다. |
| `LobbyPlayer.cs` | 김형진 | 로비에 들어와 있는 플레이어 한 명. 로비 씬에서만 존재하며 인게임으로 넘어갈 때 파괴된다. 이 컴포넌트는 참가자 셀(LobbyPlayerCell) 프리팹의 루트에 붙는다 - 즉 화면에 보이는 그 행 자체다. |
| `LobbyPlayerSlots.cs` | 김형진 | 로비에서 참가자 셀(LobbyPlayerCell)이 들어갈 자리를 알려주는 표지판. |
| `LobbyPopupOutSet.cs` | 김형진 | 로비 팝업의 Out(Start/Esc) 처리. 깊이와 상관없이 창을 통째로 닫으며, 한 단계 뒤로 가는 Cancel과 구분한다. |
| `LobbyReadyPanel.cs` | 김형진 | 대기실의 준비/시작 흐름을 그리는 곳. 두 사람 모두 "준비 완료" 버튼만 갖고 있다가, 둘 다 준비되면 방장의 버튼만 "게임 시작"으로 갈린다. |

### `6.UI/PlayerHUD`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `CoOpPlayerVitalHUD.cs` | 김형진 | 아군(원격 플레이어)의 HP 게이지를 PlayerCombatVitals의 변경 이벤트에 연결한다. |
| `PlayerDownedGauge.cs` | 김형진 | 쓰러진 플레이어 위에 떠서 부활 상황을 보여주는 월드 공간 게이지. 바깥 링은 부활 가능한 시간이 얼마나 남았는지를, 안쪽 링은 아군이 부활 게이지를 얼마나 깎았는지를 나타낸다. |
| `PlayerVitalHUD.cs` | 김형진 | 플레이어의 HP·FP·스태미나 게이지를 PlayerCombatVitals의 변경 이벤트에 연결한다. 값 계산은 하지 않고 통지받은 (current, max)를 슬라이더에 반영만 한다. |

### `8.Server`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `EnemySpawnEntry.cs` | 김형진 | 인게임 씬에 적 하나를 배치하는 한 칸의 설정. "어디에 / 어떤 적을 / 어디를 순찰하게"를 한 묶음으로 둔다. |
| `EnemySpawnPoints.cs` | 김형진 | 인게임 씬에 놓인 적 배치 목록. 이 컴포넌트를 인게임 씬 어딘가에 하나 두고 칸을 채운다. 한 칸(EnemySpawnEntry)이 "어디에 / 어떤 적을 / 어디를 순찰하게"를 함께 들고 있다. |
| `InviteCode.cs` | 김형진 | 접속 정보를 짧은 초대 코드로 바꾸고 되돌린다. 지금은 IPv4 주소와 포트를 그대로 인코딩한다 - 진짜 은닉이 아니라 "눈에 안 띄게" 하는 수준이다. |
| `OfflineSceneObjectActivator.cs` | 김형진 | 네트워크 세션 없이 단독 실행할 때, Mirror가 꺼둔 씬 네트워크 오브젝트를 도로 켜준다. |
| `TTNetworkManager.cs` | 김형진 | Mirror NetworkManager 확장. 코옵 세션의 접속·플레이어 스폰·씬 전환을 처리하고, 로비에서 고른 캐릭터 번호를 씬을 넘어 들고 있는다. |

### `99.TestFolders/BSH/SH/Scripts/UI`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `SettingsTabButton.cs` | 김형진 | 설정창 좌측 탭 버튼 하나에 붙는다. 선택(패드 Navigate로 도달하거나 마우스로 클릭)되면 관련 패널을 미리보기로 전환하고, 확정(A/클릭)하면 그 패널의 첫 선택 대상으로 포커스를 넘긴다. |

### `99.TestFolders/PHR/HR/Scripts`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `InventoryInfo.cs` | 김형진 | 플레이어별 인벤토리 런타임 상태. 싱글턴과 MonoBehaviour 상속을 걷어내고 Player가 소유하도록 재구성했다. |
| `PlayerEquipmentInfo.cs` | 김형진 | 플레이어별 장비 슬롯 런타임 상태. 싱글턴을 걷어내고 Player 소유로 옮겼다. |

### `99.TestFolders/PHR/HR/Scripts/Passive`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `PlayerPassiveManager.cs` | 김형진 | 패시브 적용 전 스탯을 기준으로 보관하고, 장착 패시브를 반영한 최종 스탯을 계산한다. |

### `Editor`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `BuildScript.cs` | 김형진 | 배치 모드 빌드 진입점. GitHub Actions의 self-hosted 러너가 -executeMethod로 호출한다. |
| `ExcelToJsonConverter.cs` | 김형진 | 엑셀 시트를 JSON과 C# 데이터 클래스로 변환하는 에디터 툴. 헤더·타입 행 순서를 자동 감지하고 빈 셀을 경고한다. |
| `KCCEditor.cs` | 김형진 | KinematicCharacterController 전용 인스펙터. 폴드아웃으로 항목을 묶어 값 확인을 쉽게 한다. |

### `Editor/DoubleL`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `WeaponBoneRetargeter.cs` | 김형진 | 무기 본을 다른 리그로 옮겨 붙이는 에디터 윈도우. |

### `Editor/Utils`

| 파일 | 작성자 표기 | 설명 |
|---|---|---|
| `DiscordBuildNotifier.cs` | 김형진 | 로컬 빌드와 원격(batchmode) 빌드 양쪽에서 성공·실패를 Discord로 알린다. 웹훅 URL은 하드코딩하지 않고 환경변수로 받는다. |

## 어떤 기준으로 골랐나

1. 파일 헤더·클래스 서머리의 **첫 `작성자` 표기**가 김형진(또는 이전에 쓰던 이름 만양)인 파일.
2. 작성자 표기가 비었거나 아예 없지만, 원본 저장소의 **git 최초 생성 커밋 작성자가 본인**인 파일.

`수정자:` · `Modifier:` · `2차 작성자` 표기는 작성자로 세지 않았다 — 남이 쓴 파일을 고친 것이지 쓴 것이 아니다.
서드파티 애셋과 자동 생성물(Input System 액션 클래스, 엑셀 컨버터가 만드는 데이터 클래스)도 제외했다.
사본의 작성자 표기는 **김형진으로 통일**했다. 표기가 없던 파일에는 `// 작성자: 김형진` 을 넣었고, 원본 프로젝트 파일은 건드리지 않았다.

## 참고

- `2.Data/DataManager.cs` 는 작성자 표기가 **박해령**이다. 인벤토리·장비·퀘스트·세이브 슬롯의 디스크 I/O를 이 클래스로 모으는 작업을 맡아 네 개 영역을 추가했고(`// 작성자: 김형진 [영역 추가 ...]`), 그 작업을 보이기 위해 포함했다.
- 적 패턴 구현체는 팀에서 나눠 맡았다. 이 폴더에는 기본 근접 패턴(`EnemyPatternBasicmelee.cs`)만 있고, 엘리트·보스·원거리 패턴은 팀원이 작성해 포함하지 않았다.
