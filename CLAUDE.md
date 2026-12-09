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
- **입력**: 좌클릭 **연타** = 공격(클릭 1번 = 1타, 초당 상한은 SO 값). 우클릭 **누르는 순간** = 패링 판정(막기 없음, 누르고 있어도 효과 없음). 매달리기 없음. 나머지 조작은 GDD "조작" 표를 따른다.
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

### 현재 저장소 상태 (2026-12-10 기준)

- **Unity 프로젝트는 저장소 루트가 아니라 `SpoonSlayer/` 하위 폴더다.** 이 파일의 `Assets/...` 경로는 모두 `SpoonSlayer/Assets/...`를 뜻한다. Unity 6000.3.30f1(6.3 LTS), Universal 3D(URP) 템플릿.
- `_Enzeun` 뼈대 (2026-12-10):
  - `Data/`: 수치 SO 에셋 `CombatData`(타격·패링·그로기), `PlayerData`(체력·이동), `SpoonData`(재질별 데미지). 스크립트는 `Scripts/Combat|Player|Spoon/`, 네임스페이스 `Enzeun.SO`.
  - `Scenes/Prototype_Combat.unity`: 빌드 씬 목록의 유일한 씬. 지금은 바닥(Plane)과 기본 카메라·조명뿐.
  - `Localization/`: `LocalizationSettings`, 로케일 ko(프로젝트·시작 로케일)·en, String Table Collection `UI`·`Combat`·`Spoon`·`Boss`·`Dialogue`(키는 아직 없음).
  - `Assets/AddressableAssetsData/`는 Localization이 자동으로 만든 것이다. 옮기지 않는다.
- 1인칭 이동 (2026-12-10):
  - 입력 에셋 `Input/SpoonSlayerInput.inputactions`(키보드·마우스 전용: Move, Look, Attack, Parry, Jump, Sprint). C# 래퍼 `Scripts/Player/SpoonSlayerInput.cs`는 자동 생성 파일이라 직접 고치지 않는다.
  - `PlayerInputReader`(입력 → `PlayerIntent`, 실행 순서 -100) → `PlayerLook`(-50, 몸 yaw·카메라 받침 pitch) → `PlayerMotor`(CharacterController 걷기·달리기·점프·중력). 동작 컴포넌트는 입력 장치를 직접 읽지 않는다.
  - `Prefabs/Player.prefab`을 프로토타입 씬에 배치. 씬의 기본 Main Camera는 지웠다. `TestGeometry`(상자, 30도 경사, 높이 15m 기둥)는 감 잡기용 임시 지형이다.
  - 템플릿의 `Assets/InputSystem_Actions.inputactions`는 쓰지 않는다(지울지 미정).
- 아직 없는 것: 게임플레이 코드, asmdef(지금은 Assembly-CSharp), 멀티플레이 패키지(NGO는 2주차에 설치).

### 미결정 (사용자 확인 필요)

1. GDD "남은 확인 사항" 표 참고.

### 다음 할 일

1. 1주차: 이동 손맛 확인(사용자가 Play 모드에서 직접). 수치는 `PlayerData` 에셋에서 조정.
2. 1주차: 좌클릭 연타 레이캐스트 타격(초당 상한), DamageNumbersPro "1", Feel 타격 피드백.
3. 1주차: 임시 바위 거인(프리미티브 조합), 체력, "남은 숟가락질" UI.
4. 1주차: 발 구르기(빛 전조), 우클릭 패링 판정, 실패 시 래그돌로 날아가기.
5. 2주차: NGO 설치, 2인 온라인, 전원 패링 그로기.

## 함정

- 프로젝트를 옮기는 과정에서 `Packages/manifest.json`이 바뀌어 템플릿 패키지(URP, uGUI 등)가 빠진 적이 있다(2026-12-09). 설정 파일은 남아 있는데 패키지만 없어서 UI·TMP 관련 컴파일 에러가 났다. 프로젝트를 옮기거나 복사할 때 `Packages/` 폴더를 함께 옮긴다.
- 서드파티 코드를 `_Enzeun` 자체 asmdef에서 쓸 때는 참조를 직접 추가한다. 특히 `ToUniTask()`는 `UniTask`, `UniTask.DOTween`, `DOTween` 참조가 모두 필요하다(DOTween에는 지금 asmdef가 없다).
