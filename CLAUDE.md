# Spoon Slayer (숟가락 슬레이어)

Unity로 만드는 1인칭 3D 협동 병맛 게임. 친구 2~4명이 숟가락 하나씩 들고 거대 보스를 수천 번 때려서 잡는다.

> 새 세션(다른 컴퓨터 포함)은 이 파일 → `Docs/기획서.md` 순서로 읽고, 아래 "진행 상황"의 **다음 할 일**부터 이어서 한다.
>
> 2026-12-09에 방향을 바꿨다. 이전 기획(2D 도트 1인칭 패링 로그라이트)은 `Docs/Archive/기획서_v1_1인칭패링로그라이트.md`에 보관했고, **더 이상 기준이 아니다.**

## 기획 문서

- 모든 기획의 기준은 `Docs/기획서.md`(GDD)다. 작업 전에 관련 섹션을 먼저 읽는다. 이 파일에서 "GDD"는 이 기획서를 말한다.
- 문서와 코드가 다르면 문서가 우선이다. 문서에 없거나 모순되는 부분은 임의로 정하지 말고 질문한다.
- GDD는 항목마다 결정 / 제안 / 미결정을 구분한다. **제안과 미결정은 사용자 확인 없이 확정된 것처럼 구현하지 않는다.** 프로토타입에서 임시로 쓸 때는 SO 값으로 빼서 바꾸기 쉽게 한다.
- 수치(데미지, 체력, 초당 타수 상한 등)는 코드에 직접 박지 않고 ScriptableObject 설정 에셋으로 뺀다. GDD의 "초기 수치" 표를 기본값으로 쓴다.

## 현재 단계: 2주 프로토타입 (제안 일정 2026-12-10 ~ 12-23)

GDD "프로토타입" 체크리스트 범위만 만든다. 목표는 "친구랑 숟가락으로 거대 보스를 미친 듯이 때리는 게 웃기고 재밌나" 확인이다. 판단은 X 반응이 아니라 친구 플레이로 한다(GDD "프로토타입", "홍보 순서").

## 규칙

- **현지화**: 화면에 나오는 모든 글자는 Unity Localization(com.unity.localization) String Table로 관리한다. 코드·프리팹에 문자열을 직접 쓰지 않는다. 기본 로케일 ko, 키는 `분류.대상.내용` 3단(예: `ui.result.hitcount`). 분류는 String Table Collection 이름의 소문자(`ui`, `combat`, `spoon`, `boss`, `dialogue`).
- **텍스트**: TextMeshPro + Localize String Event. 문장을 조각내 이어 붙이지 않고 Smart String `{0}`을 쓴다.
- **입력**: 좌클릭 = 공격, **하이브리드**(확정 2026-12-15). 누르고 있으면 처음부터 초당 2타 자동(`SkillTreeData._baseAutoAttackRate`), 연타하면 초당 상한(SO 값)까지 더 빠르게. 강화 "자동 공격" 단계마다 3/4/6/8/10타(GDD "성장 시스템"). 우클릭 **누르는 순간** = 패링 판정(막기 없음, 누르고 있어도 효과 없음). 매달리기 없음. 나머지 조작은 GDD "조작" 표를 따른다.
- **톤**: 게임 전체는 병맛이지만 보스는 끝까지 진지하게 연기한다. 보스 이름·대사·연출을 웃기게 만들지 않는다.
- **그래픽**: 1인칭 3D. 아트는 AI 생성과 에셋스토어.
- **멀티플레이 (확정 2026-12-10)**: NGO + Steam P2P(Facepunch Transport), 호스트 권한. 1주차에는 네트워크 코드를 쓰지 않지만, 나중에 붙이기 쉽게 구조를 나눈다.
  - 입력과 동작을 분리한다(입력 → 의도 → 동작). 보스 체력은 한 곳(보스)에서만 바꾼다.
  - 내 타격 연출·데미지 숫자·패링 판정은 로컬에서 즉시 처리한다. 결과만 나중에 서버로 보낸다.
- **플레이어 이동**: CharacterController 직접 구현. 패링 실패로 날아갈 때만 래그돌로 바꾼다.
- **폴더**:
  - 스크립트는 `Assets/_Enzeun/Scripts/` 아래 기능별 폴더(Player, Combat, Spoon, Boss, Network, UI, Localization)로 나눈다.
  - **서드파티 에셋은 `Assets/Imports/` 아래에 둔다(확정 2026-12-09).** 지금 Feel, DamageNumbersPro가 여기 있다. 옮길 때는 Unity 안에서 옮겨 `.meta`(GUID)를 유지한다.
    - 예외: `Assets/Plugins/` 경로를 전제로 하는 에셋(DOTween, Odin)은 `Plugins`에 그대로 둔다. 경로를 바꾸면 설정 도구와 업데이트가 꼬일 수 있다.
    - 에셋을 업데이트하면 패키지가 원래 경로(예: `Assets/Feel`)에 다시 풀릴 수 있다. 그러면 `Imports` 쪽으로 합치고 원래 경로의 중복을 지운다.
  - 폐기한 기획은 `Docs/Archive/`에 둔다.

## 진행 상황

### 현재 저장소 상태 (2026-12-11 기준)

- **Unity 프로젝트는 저장소 루트가 아니라 `SpoonSlayer/` 하위 폴더다.** 이 파일의 `Assets/...` 경로는 모두 `SpoonSlayer/Assets/...`를 뜻한다. Unity 6000.3.30f1(6.3 LTS), Universal 3D(URP) 템플릿.
- `_Enzeun` 뼈대 (2026-12-10):
  - `Data/`: 수치 SO 에셋 `CombatData`(타격·패링·그로기), `PlayerData`(체력·이동), `SpoonData`(재질별 데미지). 스크립트는 `Scripts/Combat|Player|Spoon/`, 네임스페이스 `Enzeun.SO`.
  - `Scenes/Prototype_Combat.unity`: 전투 씬(빌드 1번). 첫 화면은 `Scenes/Bootstrap.unity`(빌드 0번).
  - `Localization/`: `LocalizationSettings`, 로케일 ko(프로젝트·시작 로케일)·en, String Table Collection `UI`·`Combat`·`Spoon`·`Boss`·`Dialogue`(키는 아직 없음).
  - `Assets/AddressableAssetsData/`는 Localization이 자동으로 만든 것이다. 옮기지 않는다.
- 1인칭 이동 (2026-12-10):
  - 입력 에셋 `Input/SpoonSlayerInput.inputactions`(키보드·마우스 전용: Move, Look, Attack, Parry, Jump, Sprint). C# 래퍼 `Scripts/Player/SpoonSlayerInput.cs`는 자동 생성 파일이라 직접 고치지 않는다.
  - `PlayerInputReader`(입력 → `PlayerIntent`, 실행 순서 -100) → `PlayerLook`(-50, 몸 yaw·카메라 받침 pitch) → `PlayerMotor`(CharacterController 걷기·달리기·점프·중력). 동작 컴포넌트는 입력 장치를 직접 읽지 않는다.
  - `Prefabs/Player.prefab`을 프로토타입 씬에 배치. `TestGeometry`(상자, 30도 경사)는 감 잡기용 임시 지형이다.
  - 카메라: 씬의 Main Camera(CinemachineBrain) + 플레이어 안 `FirstPersonCamera`(CameraPivot에 하드락, 우선순위 10). `PlayerLook`이 회전을 계속 맡는다.
  - 템플릿 입력 에셋 `Assets/InputSystem_Actions.inputactions`는 지웠다(2026-12-11, 사용자 컨펌).
- 1주차 전투 루프 (2026-12-10 밤, 커밋 `ab9f91a`). 자세한 판단·미검증 목록은 `Docs/작업메모_2026-12-10.md`.
  - 타격: `SpoonAttack`(연타 레이캐스트, 초당 상한, DamageNumbersPro, Feel) → `BossHitbox` → `BossController.RequestHit`(보스 체력은 여기서만 바뀜, 2주차 ServerRpc 자리).
  - 보스: `RockGiant`(프리미티브, 히트박스 20개). `BossStompPattern`(이름은 그대로지만 패턴 4종을 돌린다: 발 구르기·연속·엇박·회피. 내려찍기 1번 = `BossStrike`, 종류 = `BossAttackPattern`, `Boss/BossAttackTypes.cs`. 바닥 범위 원판 `RockGiant/AttackArea`. 공격 다리는 `_legs`(오른다리·왼다리, 충돌 지점 `StompImpactPoint_R/_L`) 중 내려찍기마다 랜덤(`BossStrike.LegIndex`), 빛 전조 `StompFlash`는 고른 다리로 옮겨 붙는다. 테스트용 버튼 "다음 패턴 지정"), `BossVisual`(무릎 꿇기·일어나기·쓰러짐, DOTween). 수치는 `Data/BossData_RockGiant`.
  - 플레이어: `PlayerParry`(누른 시각만 기록) · `PlayerCombatant`(발 구르기 판정, 정적 목록 `All`) · `PlayerHealth`(다운·부활) · `PlayerRagdoll`(`Prefabs/PlayerRagdoll` 생성, `RagdollCamera` 우선순위 20).
  - 판: `Match`(`MatchManager` 승리·패배·재시작, 클로즈업 카메라 우선순위 30, 처치 슬로우, `MMTimeManager`). `UI`(`HudView`, `ResultView`, 결과 화면 루트는 꺼진 채 저장). 강화 재질은 `SpoonProgress`(정적, 실행 중만 유지).
  - 문구 키: `ui.hud.*`, `ui.result.*`, `combat.parry.success`, `combat.boss.groggy`, `combat.player.down`, `combat.parry.blame`(Smart `{0}` = 실패한 사람 이름), `spoon.<재질>.name`, `boss.rockgiant.name|title`.
  - 레이어: 6 Player, 7 Ragdoll(서로 충돌 안 함).
- 멀티플레이 (2026-12-11). 자세한 흐름·미검증 목록은 `Docs/작업메모_2026-12-11.md`.
  - 패키지: NGO 2.14.0, Unity Transport 2.7.5, Multiplayer Play Mode 2.0.2, Facepunch Transport(git, community contributions).
  - 씬: `Scenes/Bootstrap.unity`(빌드 0번, NetworkManager + `NetworkSession` + 첫 화면 `ConnectionMenuView`) → `Prototype_Combat`(빌드 1번). 전투 씬을 바로 Play하면 `BootstrapGuard`가 첫 화면으로 보낸다.
  - `NetworkSession`: 혼자 하기·같은 PC 호스트/참가(Unity Transport 127.0.0.1:7777)·Steam 방(친구 전용 로비, AppID 480, F1 초대, 초대 수락 시 자동 참가). 끊기면 NetworkManager를 지우고 0번 씬으로. 실행 인자 `-localhost`, `-localjoin`.
  - 플레이어: `MatchManager`(호스트)가 접속자마다 `Player.prefab`을 `SpawnAsPlayerObject(destroyWithScene: true)`로 만든다. 다시 하기는 호스트만, 씬을 다시 불러 모두 새로 만든다. `PlayerNetwork`가 주인 판별(입력·1인칭 카메라·손은 주인만, 다른 사람에겐 `RemoteBody` 캡슐), 체력·다운 NetworkVariable(주인 쓰기), 날아가기 RPC(시작 위치·속도 + 골반 보정), 부활 타격 RPC. 이동은 NetworkTransform(주인 권한). `PlayerInputReader`는 프리팹에서 꺼져 있고 주인만 켠다.
  - 보스: `BossController`(NetworkBehaviour) 체력·팀 타수·상태 NetworkVariable, 클라이언트는 `HitRpc(데미지)`. `BossStompPattern`은 호스트가 패턴과 내려찍기마다의 충돌 서버 시각을 `PlayAttackRpc(BossStrike[])`로 보내고, 각자 연출·자기 플레이어만 판정해 내려찍기마다 `ReportStrikeRpc`로 보고(한 번이라도 실패하면 실패), 호스트가 모아서 그로기(`KneelRpc`/`StandUpRpc`).
  - 웃음 장치(2026-12-11): 그로기를 놓치면 호스트가 실패한 사람 클라이언트 ID를 `BossStompPattern.BlameRpc`로 보내고 `HudView`가 "OO 때문에 실패!"(HUD `Blame`, 문구 오브젝트는 꺼진 채 저장)를 띄운다. 이름은 `PlayerNetwork` 이름 NetworkVariable(Steam 닉네임 또는 "P번호"). 부활 타격은 `RequestReviveHit(방향)`이 내 화면에서 바로 래그돌을 튀기고 `ReviveBounceRpc`(NotMe)로 남에게도 튀긴다. 바닥 가까이 있을 때만 튐(`RagdollBody.Bounce`). 래그돌 볼링은 `PlayerCombatant.CheckBowling`이 내 화면의 동료 래그돌 골반 속도·거리로 판정해 나를 날린다(맞은 사람 컴퓨터가 판정, 동기화는 기존 FlingRpc).
  - UI: `HudView`·`ResultView`는 `PlayerCombatant.Local`/`LocalChanged`로 내 플레이어에 연결. 결과 화면은 클라이언트에게 "호스트를 기다리는 중". `InviteHintView`는 Steam 로비에 있을 때 "F1: 친구 초대".
  - 네트워크 프리팹 목록은 NGO가 자동으로 만든 `Assets/DefaultNetworkPrefabs.asset`을 쓴다(NGO 관리 파일이라 `_Enzeun`으로 옮기지 않음).
- 빌드: `D:\Git\Spoon-Slayer\Builds\SpoonSlayer_Proto\`(+ 같은 폴더 zip). `Builds/`는 git에서 빠진다.
- 사운드 구조(2026-12-11): Feel `MMF_Player`마다 `MMF_MMSoundManagerSound` 슬롯을 붙여 두었다(클립은 비어 있음, 비어 있으면 소리 없이 넘어감). 클립만 인스펙터에서 넣으면 된다. 소리 창구는 Bootstrap의 `SoundManager`(MMSoundManager, 씬 전환에도 유지), 설정·믹서는 Feel 것을 복제한 `Audio/SpoonSlayerSoundSettings`·`SpoonSlayerAudioMixer`(Master·Music·Sfx·UI). 슬롯 목록은 `Docs/작업메모_2026-12-11.md` 12절.
- 사운드 클립(2026-12-11): Asset Store 팩에서 고른 wav만 `Assets/Imports/Audio/`에 넣어 13개 슬롯과 전투 음악(`Music/`)에 연결. 남의 숟가락 소리는 `PlayerNetwork.HitSoundRpc`(Unreliable) → `Feedbacks/RemoteHitFeedbacks`(3D 1.5~25m). 작업메모 16절. `Imports`는 git 제외라 다른 PC에서는 비어 보인다. 목록은 작업메모 13절.
- 공포 효과음(2026-12-15): AAR Horror SFX Pack에서 wav 11개만 `Assets/Imports/Audio/AARHorror/`에 풀어 보스 소리(포효·금속 충격·징·심벌·배경)에 한 겹 더 얹음. 보스는 공포 팩, 플레이어는 카툰. 작업메모_2026-12-15 7절.
- 데모 기본 요소(2026-12-15): 폰트 Noto Sans KR(`Fonts/`), 게임 종료(`QuitGameButton`), 언어·화면 모드·해상도(`DisplaySettingsView`, 프리팹 `Prefabs/UI/SettingsExtras`), 버전 표시(`VersionLabelView`). **버전은 정식 출시 전까지 0.1 고정.** 작업메모_2026-12-15 8절.
- 진행도 삭제·폴리싱(2026-12-15 밤): 첫 화면 `ProgressResetButton`(두 번 클릭), 공격 경고 문구 `AttackWarningView`(난이도 SO `_attackWarning`, 이벤트 `BossStompPattern.StrikeRaised`), HUD 외곽선 머티리얼 `Fonts/NotoSansKR SDF Outline.mat`. 작업메모_2026-12-15 10절.
- 결과 화면 "오늘의 범인"(2026-12-11): `PlayerNetwork` 개인 기록(타격·날아감·범인 횟수 NetworkVariable) → `ResultView` 1등 표시. 키 `ui.result.awards.title`, `ui.result.award.*`. 작업메모 14절.
- 친구 테스트 안내·관찰 시트: `Docs/친구테스트_안내.md`.
- ESC 메뉴·설정(2026-12-11): `EscMenuView`(감도·볼륨·첫 화면으로, 입력 에셋 `UI/Pause`), 설정 저장 `GameSettings`(PlayerPrefs, 볼륨은 믹서 파라미터 직접), 첫 판 조작 힌트 `ControlsHintView`, 끊김 안내(`SessionExitReason` → 첫 화면 문구). 작업메모 17절.
- 코드 점검·최적화(2026-12-11): 보스 처치 중 날아가기 버그 수정, HUD 같은 값 다시 안 그림, 데미지 숫자 풀링, 사운드 풀 32. 작업메모 18절.
- 친구 피드백 반영(2026-12-11 밤, 사용자 수면 중 구현).
  - 자세한 구조·임시 값·판단 목록: `Docs/작업메모_2026-12-11_피드백구현.md`.
  - 난이도: `Data/Difficulty_*`, `DifficultyData`.
  - 그로기 수치: `BossController` 그로기 NetworkVariable, HUD `GroggyBar`.
  - 격노: 체력 30% 이하.
  - 성장: `Scripts/Growth/`의 `SkillTreeData`·`PlayerProgress`(영구 저장 json)·`PlayerGrowth`.
  - 대기실: 씬 `Lobby`(빌드 2번), `Scripts/Lobby/`. 판 도중 참가는 거절한다.
  - 보스 목록: `Data/BossRoster`.
  - 결과 화면은 "대기실로" 하나.
- 보스 모델·UI 에셋(2026-12-11 밤):
  - 보스: Rock Golem(무료)을 `RockGiant/Model` + `BossModelRig`(IK로 프리미티브 뼈대를 따라감, 끄면 원래 모습).
  - UI: Stone UI 스프라이트로 버튼·패널·바 교체.
  - 둘 다 `Assets/Imports/`(git 제외)라 다른 PC에서는 My Assets에서 받아 같은 경로에 넣어야 한다.
- T5 확장·레드 드래곤(2026-12-12 낮, 사용자 부재 중 구현). 자세한 판단·미검증: `Docs/작업메모_2026-12-12_드래곤.md`.
  - 보스 "몸" 분리: 추상 `BossBody`(모습) ↔ `BossStompPattern`(패턴·네트워크·판정). `GolemBody`(바위 거인, `BossVisual` 사용), `DragonBody`(드래곤). `MatchManager._bossBody`.
  - 보스 5마리 `Data/BossRoster`: 바위·서리·용암·흑요석 거인(변형, 같은 씬 `Prototype_Combat`, `BossController._bossIndex` NetworkVariable로 데이터 선택, 색은 `BossVariantLook`) → 레드 드래곤(씬 `Boss_RedDragon`, 빌드 3번, 상자로 만든 임시 모델).
  - 드래곤 패턴: 꼬리 휩쓸기(점프 회피), 브레스(장판), 급강하(패링 가능·그로기 2배), 불바다(코리안만, `BossCover` 바위 뒤 생존). 체력 50%에 2페이즈(`BossController.Phase`, 비행).
  - 스킬 4개 추가(jump·resist·dive·fling, 총 48칸), 4번째 가지 "재주"(`SkillBranch.Fun`). 재질 기준 0/10/20/34/48, 최종 보스를 깨면 용수저(`SpoonMaterial.Dragon`).
  - HUD 보스 대사 `BossLine`(BossData `IntroLine`·`PhaseTwoLine`). 홍보 도구 `PromoCaptureTool`(Bootstrap, F12 스크린샷·F10 UI 숨기기). 홍보 초안 `Docs/홍보_초안.md`.
- 밸런스·스킬 재정리(2026-12-14~15). 자세한 내용·미확인·고민: `Docs/작업메모_2026-12-15.md`.
  - 그로기: 자연 회복 없음, 실패 시 게이지 비율 감소(10/30/100%), 인원별 쌓이는 양 배율, 지속 8초.
  - 다운: 난이도 `DifficultyData._hitsToDown`(3/2/1대), 1대 피해 = 기본 체력 ÷ (횟수 + "한 대 더 버티기"). `CombatData._parryFailDamage`는 지웠다.
  - 스킬 53칸(한 대 더 버티기 1단계, 낙법, 발 빠르기, 긴 숟가락, 대박 숟가락, 받아치기). 스킬 칸 버튼은 `Lobby` 씬에 손으로 배치돼 있다. **칸을 추가하면 버튼(`SkillNodeView`)도 만들어 `SkillTreeView._nodeViews`에 넣어야 한다.**
  - 데미지 숫자는 조준점 앞(화면 기준), 드래곤 2페이즈 착지·급강하 패링 추락.
  - 클라이언트 플레이어 생성은 `MatchManager`가 `OnLoadEventCompleted` 뒤에 한다(대기실 → 전투 멈춤 버그 수정).
- 약점 몰이 실험 보스(2026-12-15): `Scenes/Boss_HerdTest`(빌드 4번, 드래곤 씬 복사), `Data/BossData_HerdTest`(`_isTestBoss`·`_herdMode`), 대기실 버튼 `Boss5`. 코드: `BossController` "Herd" 영역(열린 다리 NetworkVariable, 보호막 판정 `IsShielded`), `BossStompPattern.ServerHerdAsync`, `BossHitbox._legIndex`, `BossHerdView`(다리 색), `SpoonAttack` 보호막 "0" 표시. 기획서 "친구끼리 웃긴 상황" 약점 몰이 항목.
- 빌드: `Scripts/Editor/BuildTool.cs`(메뉴 Enzeun > Build, 배치 모드 가능). `SpoonData`의 재질별 데미지는 쓰이지 않는다(재질은 외형만).
- 아직 없는 것: asmdef(지금은 Assembly-CSharp), 랭킹, 드래곤 진짜 모델, 트롤·크라켄.

### 친구 테스트 결과

- 2026-12-11, 3명(나 + 친구 2명, 모두 게임을 많이 하는 사람). 둘 다 "재밌었다". 피드백 6개(무력화 게이지, 발악 패턴, 점프 회피, 패링 타이트하게, 고난도 즉사기) → GDD 갱신(난이도·그로기 수치·성장 스킬 트리·랭킹). 사용자 판단: 도전해 볼 만하다.
- Steam 초대: 오버레이(F1·Shift+Tab)가 exe 직접 실행에서는 안 붙음. Steam 친구 목록 우클릭 "게임 초대"로 들어옴(확인 필요).

### 미결정 (사용자 확인 필요)

1. GDD "남은 확인 사항" 표 참고.

### 다음 할 일

**2026-12-15 정리한 순서 (작업메모_2026-12-15 5절)**: 친구 피드백("이도저도 아니다", "욕심이 많아 보인다", "발가락 때리면 다른 발이 안 보인다")을 받고, 새 기능은 멈추고 데모 범위로 좁혀 친구 테스트 2차를 하기로 했다.

0. **약점 몰이 실험 보스로 친구 테스트**(2026-12-15 사용자 결정): 대기실 6번째 "실험: 약점 몰이". 몰려다니며 때리는 게 흩어져 때리는 것보다 웃긴지, 사고(볼링·단체로 날아가기)가 나는지 본다. 플레이어끼리 몸이 부딪히는지는 확인 안 함.
1. **데모 범위 잠그기는 보류**(2026-12-15 사용자 결정): 0번 결과로 핵심 루프를 정한 뒤 한다. 그때 범위는 보스만 제한, 강화·난이도는 열어 둔다. 작업메모_2026-12-15 9절.
2. **억울함 줄이기 폴리싱**: 패링 전조 가독성, 바닥 그림자·방향 소리(GDD "보스" 제안), 타격·패링 소리, 범인 표시 가독성, HUD 정리.
3. 새 빌드로 친구 테스트 2차 → 통과하면 모르는 사람 2~3팀(itch.io 비공개 링크) → Steam 페이지(100달러)·X 시작.
4. 메뉴·UI 스킨·음악·보스 모델·OFL 폰트는 Steam 페이지 직전에.

아래는 이전 목록(남은 확인 거리).

0. **사용자 확인(2026-12-12)**: `Docs/작업메모_2026-12-12_드래곤.md` 1절(보스 5마리 체력·보상, 드래곤 패턴, 새 스킬, 용수저, 변형 거인을 자리 채우기로 쓴 것)과 6절 미확인(점프 회피·엄폐·급강하 패링·변형 보스 화면·멀티). 드래곤 진짜 모델을 쓸지(에셋스토어 추가는 사용자가).
0. **사용자 확인(2026-12-11)**: `Docs/작업메모_2026-12-11_피드백구현.md` 1절 판단 목록(보스 체력 1800, 난이도 수치, 스킬 비용·Tier, 재질 기준, 결과 화면 버튼 등)을 보고 값을 정한다. 5절 "확인 못 함"(2명 이상 대기실·해금 막힘·판 도중 참가 거절·나감 처리, 골렘 무릎 꿇기 자세)을 같은 PC 2창(두 번째 창은 `-profile p2`)으로 확인한다.
1. PC 앞에서 같은 PC 2창으로 화면 확인(범인 이름·결과 화면 배치·소리 크기, 작업메모 15절 미확인 목록).
2. 친구와 Steam(480) 테스트. `Docs/친구테스트_안내.md`대로 녹화·기록. 결과에 따라 동기화 문제 수정.
3. 소리·음악 들어 보고 교체(음악 후보 2곡 더 있음), 빛 전조 가독성.
4. 친구 플레이로 GDD "프로토타입" 판단 기준 확인 → Steam 페이지 여부 결정.

## 함정

- 프로젝트를 옮기는 과정에서 `Packages/manifest.json`이 바뀌어 템플릿 패키지(URP, uGUI 등)가 빠진 적이 있다(2026-12-09). 설정 파일은 남아 있는데 패키지만 없어서 UI·TMP 관련 컴파일 에러가 났다. 프로젝트를 옮기거나 복사할 때 `Packages/` 폴더를 함께 옮긴다.
- Feel의 Cinemachine 피드백(`MMF_CinemachineImpulse`)은 스크립팅 심볼 `MM_CINEMACHINE3`가 있어야 컴파일된다(설정해 둠). 시간 관련 피드백(FreezeFrame, TimescaleModifier)은 씬에 `MMTimeManager`가 없으면 에러 없이 무시된다.
- Smart String(`{0}`)을 쓰는 Localize String Event가 인자 없이 켜지면 서식 에러가 난다. 인자를 넣은 뒤 켜지도록, 나중에 켜질 UI는 꺼진 채 저장한다.
- 테스트 팁(Unity MCP): 에디터에 포커스가 없으면 Play 모드 시간이 멈추고 Input System 이벤트 주입도 안 먹는다. `EditorApplication.isPaused = true; Time.captureFramerate = 60;` 후 `EditorApplication.Step()`을 반복해 프레임을 넘기고, 입력 대신 `SendMessage("Swing")`, `SendMessage("Press")`로 동작을 부른다. MCP 스크립트에서는 리플렉션(`BindingFlags`)과 UniTask 반환 메서드를 쓸 수 없다.
- uGUI 슬라이더의 min/max를 onValueChanged 리스너를 붙인 뒤 바꾸면 값 보정 이벤트가 나가 그 값이 저장된다. 범위는 리스너 전(`Awake`)에 정한다(2026-12-11 감도 0.2 저장 버그).
- 한글 폰트는 `Fonts/NotoSansKR-VariableFont_wght SDF`(동적, TMP 기본·대체 폰트)다(2026-12-15). 맑은 고딕 임시 장치 `KoreanFontFallback`은 꺼 두었고 파일 삭제는 컨펌 대기. 새 TMP 글자는 이 폰트를 쓴다. 동적 폰트라 Play 중 에셋 파일이 바뀔 수 있다(빌드 때 비움).
- 빌드할 때 Addressables(Localization이 씀)가 "Addressables Build Report" 대화상자를 띄우면 에디터가 멈춘 채 기다린다(MCP 명령도 응답 없음). No를 누르면 계속된다. MCP로 빌드할 땐 이 창을 확인한다.
- Facepunch Transport에도 `ReadOnly` 속성이 있어 Odin `ReadOnly`와 겹친다. 둘 다 쓰는 파일은 `using ReadOnlyAttribute = Sirenix.OdinInspector.ReadOnlyAttribute;`.
- MCP 스크립트에서는 Facepunch 어셈블리를 참조할 수 없다. `System.Type.GetType("Netcode.Transports.Facepunch.FacepunchTransport, Facepunch Transport for Netcode for GameObjects")`로 다룬다.
- Steam 오버레이(초대 창)는 에디터에서 안 뜬다. Steam 테스트는 빌드로 한다. Facepunch Transport의 `Shutdown`은 `SteamClient.Shutdown()`까지 부르므로, 끊긴 뒤 첫 화면의 `NetworkSession`이 Steam을 다시 켠다.
- 에디터 Play 종료 시 NGO 내부 `NetworkObject.OnNetworkBehaviourDestroyed` NullReference가 몇 줄 찍힌다(NetworkManager가 먼저 지워져서). 게임 진행 중에는 안 난다.
- 코드가 Transform을 직접 움직이는 오브젝트(보스 다리 등)에 Rigidbody를 붙일 땐 Kinematic + Interpolation None. 보간을 켜면 트윈이 끝난 뒤 옛 위치로 되돌아가 다리가 공중에 남는다(2026-12-11 수정).
- 스크립트로 새로 만든 씬의 in-scene NetworkObject는 GlobalObjectIdHash가 0으로 저장돼 스폰되지 않는다. 에디터에서 그 씬을 한 번 열고 다시 저장하면 생성된다(2026-12-11 Lobby).
- Play 중에 스크립트를 고치면 재컴파일로 정적 값(NetworkSession.Instance 등)이 날아가 판이 멈춘 것처럼 보인다. Play를 끄고 고친다.
- Smart String LSE는 `SetReference`나 `StringReference =`로 키를 바꾸는 순간 바로 다시 그린다. 인자(`Arguments`)를 먼저 넣고 키를 바꾼다.
- Overlay 캔버스는 카메라 렌더에 안 찍힌다. MCP로 화면을 확인할 땐 잠깐 ScreenSpaceCamera로 바꿔 RenderTexture로 찍는다(작업메모 2026-12-11_피드백구현).
- 서드파티 코드를 `_Enzeun` 자체 asmdef에서 쓸 때는 참조를 직접 추가한다. 특히 `ToUniTask()`는 `UniTask`, `UniTask.DOTween`, `DOTween` 참조가 모두 필요하다(DOTween에는 지금 asmdef가 없다).
- 씬을 `AssetDatabase.CopyAsset`으로 복사하면 in-scene NetworkObject 해시가 원본과 겹칠 수 있다(확인은 안 함, 예방). 다른 씬을 열었다가 복사본을 다시 열어 저장하면 새로 생성된다(2026-12-12 `Boss_RedDragon`). 저장 후 두 씬의 `GlobalObjectIdHash`가 다른지 grep으로 확인한다.
- `PlayerCombatant.CanReceiveStomp`는 **내 플레이어만** true다(판정용). 호스트가 "누구를 노릴지" 고를 때는 `IsStanding`을 쓴다.
