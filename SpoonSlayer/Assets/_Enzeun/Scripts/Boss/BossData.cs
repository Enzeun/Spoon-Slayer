using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Localization;

namespace Enzeun.SO
{
    /// <summary>
    /// 보스 한 마리의 설정. 기본값은 첫 보스(바위 거인) 기준.
    /// GDD 원문 규칙:
    /// - 첫 보스 체력은 4인·흙수저 기준 약 5,000(초안).
    /// - 모든 공격에 크게 보이는 준비 동작과 소리, 맞기 직전의 빛 전조가 있다.
    /// - 보스는 끝까지 진지하게 연기한다. 이름·대사를 웃기게 만들지 않는다.
    /// "(임시)" 값은 GDD에 없는 값이라 프로토타입에서 조정한다.
    /// </summary>
    [CreateAssetMenu(fileName = "BossData", menuName = "Enzeun/Boss Data")]
    public class BossData : ScriptableObject
    {
        #region Info

        [BoxGroup("정보"), SerializeField, LabelText("이름 (Boss 테이블)")]
        private LocalizedString _displayName;

        [BoxGroup("정보"), SerializeField, LabelText("ID (저장 키, 바꾸지 말 것)")]
        private string _bossId = "rockgiant";

        [BoxGroup("정보"), SerializeField, LabelText("전투 씬 이름")]
        private string _sceneName = "Prototype_Combat";

        [BoxGroup("정보"), SerializeField, LabelText("최대 체력 (1인 기준, 인원 보정은 CombatData)"), MinValue(1)]
        [Tooltip("2026-12-12: 인원별 표(1인 ×1.0 ~ 4인 ×2.8)를 곱하므로 1인 기준 값이다. 4인 약 5,000이 되게 1,800(임시).")]
        private int _maxHp = 5000;

        [BoxGroup("보상 (제안)"), SerializeField, LabelText("처치 보상 (숟가락 조각)"), MinValue(0)]
        [Tooltip("이미 깬 보스도 줄지 않는다(확정). 뒤 보스일수록 훨씬 많이(확정). 실패하면 깎은 체력 비율만큼(확정).")]
        private int _clearReward = 100;

        [BoxGroup("정보"), SerializeField, LabelText("실험용 보스 (항상 열림, 클리어 기록 안 함)")]
        [Tooltip("2026-12-15 약점 몰이 실험. 대기실에서 해금 없이 고를 수 있고, 깨도 처음 깸 기록·다음 보스 해금에 들어가지 않는다.")]
        private bool _isTestBoss;

        [BoxGroup("약점 몰이 (실험)"), SerializeField, LabelText("약점 몰이 모드")]
        [Tooltip("2026-12-15 사용자 아이디어(GDD \"약점 몰이\" 제안). 보호막이 없는 다리 하나만 맞는다. 팀 타수가 차면 그 다리를 들어 몰려 있는 사람들 위로 내려찍고(패링), 보호막이 다른 다리로 옮겨 간다. 랜덤 패턴은 쓰지 않는다.")]
        private bool _herdMode;

        [BoxGroup("약점 몰이 (실험)"), SerializeField, LabelText("다리를 들기까지 팀 타수 (1인 기준)"), MinValue(1), ShowIf("_herdMode")]
        private int _herdHitsToLift = 40;

        [BoxGroup("약점 몰이 (실험)"), SerializeField, LabelText("인원별 타수 배율 (1~4인)"), ShowIf("_herdMode")]
        [Tooltip("여럿이 때리면 타수가 빨리 차므로 늘린다. 인원수만큼 늘리지 않아 여럿일수록 조금 빨리 든다.")]
        private float[] _herdHitsScaleByPlayers = { 1f, 1.6f, 2.2f, 2.8f };

        [BoxGroup("약점 몰이 (실험)"), SerializeField, LabelText("안 때려도 다리를 드는 시간(초)"), MinValue(1f), ShowIf("_herdMode")]
        [Tooltip("아무도 안 때리고 있어도 이 시간이 지나면 열린 다리로 내려찍는다(가만히 있으면 안 되게).")]
        private float _herdMaxWait = 12f;

        public string BossId => _bossId;
        public bool IsTestBoss => _isTestBoss;
        public bool HerdMode => _herdMode;
        public float HerdMaxWait => _herdMaxWait;

        /// <summary>인원에 맞춘 "다리를 들기까지 팀 타수".</summary>
        public int GetHerdHitsToLift(int playerCount)
        {
            float scale = 1f;
            if (_herdHitsScaleByPlayers != null && _herdHitsScaleByPlayers.Length > 0)
            {
                int index = Mathf.Clamp(playerCount - 1, 0, _herdHitsScaleByPlayers.Length - 1);
                scale = _herdHitsScaleByPlayers[index];
            }

            return Mathf.Max(1, Mathf.RoundToInt(_herdHitsToLift * scale));
        }
        public string SceneName => _sceneName;
        public LocalizedString DisplayName => _displayName;
        public int MaxHp => _maxHp;
        public int ClearReward => _clearReward;

        #endregion

        #region Stomp

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("첫 공격까지(초)"), MinValue(0f)]
        private float _firstStompDelay = 5f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("공격 간격 최소(초) (난이도가 없을 때만)"), MinValue(0f)]
        private float _stompIntervalMin = 6f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("공격 간격 최대(초) (난이도가 없을 때만)"), MinValue(0f)]
        private float _stompIntervalMax = 10f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("발 들어 올리는 시간(초)"), MinValue(0.1f)]
        private float _stompRaiseDuration = 1.4f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("발 들어 올리는 높이(m)"), MinValue(0f)]
        private float _stompRaiseHeight = 5f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("내려찍는 시간(초)"), MinValue(0.05f)]
        [Tooltip("빛 전조 → 충돌 시간(CombatData)보다 짧아야 빛이 발이 내려오기 전에 보인다.")]
        private float _stompSlamDuration = 0.25f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("충격 반경(m)"), MinValue(0f)]
        private float _stompRadius = 9f;

        [BoxGroup("발 구르기 (임시)"), SerializeField, LabelText("발 되돌리는 시간(초)"), MinValue(0.05f)]
        private float _stompRecoverDuration = 1f;

        public float FirstStompDelay => _firstStompDelay;
        public float StompIntervalMin => _stompIntervalMin;
        public float StompIntervalMax => _stompIntervalMax;
        public float StompRaiseDuration => _stompRaiseDuration;
        public float StompRaiseHeight => _stompRaiseHeight;
        public float StompSlamDuration => _stompSlamDuration;
        public float StompRadius => _stompRadius;
        public float StompRecoverDuration => _stompRecoverDuration;

        #endregion

        #region Patterns

        [BoxGroup("패턴 비율 (임시)"), SerializeField, LabelText("발 구르기"), MinValue(0f)]
        private float _stompWeight = 1f;

        [BoxGroup("패턴 비율 (임시)"), SerializeField, LabelText("연속 공격"), MinValue(0f)]
        private float _comboWeight = 1f;

        [BoxGroup("패턴 비율 (임시)"), SerializeField, LabelText("엇박 공격"), MinValue(0f)]
        private float _offBeatWeight = 1f;

        [BoxGroup("패턴 비율 (임시)"), SerializeField, LabelText("회피 공격"), MinValue(0f)]
        private float _escapeWeight = 1f;

        [BoxGroup("연속 공격 (임시)"), SerializeField, LabelText("내려찍는 횟수 최소"), MinValue(2)]
        private int _comboCountMin = 2;

        [BoxGroup("연속 공격 (임시)"), SerializeField, LabelText("내려찍는 횟수 최대"), MinValue(2)]
        private int _comboCountMax = 3;

        [BoxGroup("연속 공격 (임시)"), SerializeField, LabelText("다시 드는 시간(초)"), MinValue(0.1f)]
        [Tooltip("충돌 뒤 다음 빛이 켜질 때까지. 짧으면 앞 공격에 누른 것이 '성급한 패링'으로 잡히므로, 코드가 늦은 입력 허용 + 성급한 입력 구간 + 0.1초보다 짧아지지 않게 늘린다.")]
        private float _comboReraiseDuration = 0.8f;

        [BoxGroup("엇박 공격 (임시)"), SerializeField, LabelText("속임 동작 시간(초)"), MinValue(0.1f)]
        [Tooltip("발을 반쯤 내렸다가 다시 올리는 시간. 빛은 켜지지 않는다.")]
        private float _offBeatFeintDuration = 0.55f;

        [BoxGroup("엇박 공격 (임시)"), SerializeField, LabelText("속임 뒤 멈춤 최소(초)"), MinValue(0f)]
        [Tooltip("속임 동작에서 발이 가장 낮을 때 누르면, 멈춤이 짧을수록 빛 직전 입력(성급한 패링)으로 잡혀 실패한다.")]
        private float _offBeatPauseMin = 0f;

        [BoxGroup("엇박 공격 (임시)"), SerializeField, LabelText("속임 뒤 멈춤 최대(초)"), MinValue(0f)]
        private float _offBeatPauseMax = 0.6f;

        [BoxGroup("회피 공격 (임시)"), SerializeField, LabelText("빨간 빛 경고 시간(초)"), MinValue(0.1f)]
        [Tooltip("빨간 빛이 켜진 뒤 충돌까지. 발 드는 시간 + 이 시간 안에 범위 밖으로 달려 나가야 한다.")]
        private float _escapeWarnDuration = 2f;

        [BoxGroup("회피 공격 (임시)"), SerializeField, LabelText("충격 반경(m)"), MinValue(0f)]
        private float _escapeRadius = 16f;

        public float StompWeight => _stompWeight;
        public float ComboWeight => _comboWeight;
        public float OffBeatWeight => _offBeatWeight;
        public float EscapeWeight => _escapeWeight;
        public int ComboCountMin => _comboCountMin;
        public int ComboCountMax => _comboCountMax;
        public float ComboReraiseDuration => _comboReraiseDuration;
        public float OffBeatFeintDuration => _offBeatFeintDuration;
        public float OffBeatPauseMin => _offBeatPauseMin;
        public float OffBeatPauseMax => _offBeatPauseMax;
        public float EscapeWarnDuration => _escapeWarnDuration;
        public float EscapeRadius => _escapeRadius;

        #endregion

        #region Dragon

        [BoxGroup("드래곤 패턴 비율 (임시)"), SerializeField, LabelText("꼬리 휩쓸기 (1페이즈)"), MinValue(0f)]
        [Tooltip("0이면 안 씀. 바위 거인은 0.")]
        private float _sweepWeight;

        [BoxGroup("드래곤 패턴 비율 (임시)"), SerializeField, LabelText("브레스 (1·2페이즈)"), MinValue(0f)]
        private float _breathWeight;

        [BoxGroup("드래곤 패턴 비율 (임시)"), SerializeField, LabelText("급강하 (2페이즈)"), MinValue(0f)]
        private float _diveWeight;

        [BoxGroup("드래곤 패턴 비율 (임시)"), SerializeField, LabelText("불바다 (2페이즈, 코리안만)"), MinValue(0f)]
        private float _wipeWeight;

        [BoxGroup("비행 페이즈 (임시)"), SerializeField, LabelText("2페이즈 시작 체력 비율 (0이면 없음)"), Range(0f, 1f)]
        [Tooltip("GDD 레드 드래곤: 2페이즈 비행. 이 비율 이하로 체력이 깎이면 날아오른다.")]
        private float _flightPhaseHpRatio;

        [BoxGroup("꼬리 휩쓸기 (임시)"), SerializeField, LabelText("준비 시간(초)"), MinValue(0.1f)]
        private float _sweepRaiseDuration = 1.2f;

        [BoxGroup("꼬리 휩쓸기 (임시)"), SerializeField, LabelText("빛 경고 시간(초)"), MinValue(0.1f)]
        [Tooltip("빛이 켜진 뒤 충돌까지. 충돌 순간 공중에 있어야 피한다.")]
        private float _sweepWarnDuration = 0.9f;

        [BoxGroup("꼬리 휩쓸기 (임시)"), SerializeField, LabelText("반경(m, 보스 중심)"), MinValue(0f)]
        private float _sweepRadius = 15f;

        [BoxGroup("브레스 (임시)"), SerializeField, LabelText("준비 시간(초)"), MinValue(0.1f)]
        private float _breathRaiseDuration = 1.2f;

        [BoxGroup("브레스 (임시)"), SerializeField, LabelText("빨간 빛 경고 시간(초)"), MinValue(0.1f)]
        private float _breathWarnDuration = 1.6f;

        [BoxGroup("브레스 (임시)"), SerializeField, LabelText("반경(m, 노린 자리 중심)"), MinValue(0f)]
        private float _breathRadius = 7f;

        [BoxGroup("급강하 (임시)"), SerializeField, LabelText("목표 위로 날아가는 시간(초)"), MinValue(0.1f)]
        private float _diveRaiseDuration = 2f;

        [BoxGroup("급강하 (임시)"), SerializeField, LabelText("반경(m)"), MinValue(0f)]
        private float _diveRadius = 9f;

        [BoxGroup("급강하 (임시)"), SerializeField, LabelText("패링 그로기 배율"), MinValue(0f)]
        [Tooltip("급강하는 받아치기 어려운 대신 그로기가 크게 쌓인다(작업메모 2026-12-12 제안).")]
        private float _diveGroggyMultiplier = 2f;

        [BoxGroup("급강하 (임시)"), SerializeField, LabelText("착지 뒤 땅에 머무는 시간(초)"), MinValue(0f)]
        [Tooltip("이 동안만 때릴 수 있다. 지나면 다시 날아오른다.")]
        private float _diveLandedDuration = 5f;

        [BoxGroup("2페이즈 착지 (임시)"), SerializeField, LabelText("착지 전 하늘 공격 횟수"), MinValue(1)]
        [Tooltip("2페이즈에서 하늘 공격(급강하·브레스·불바다)을 이만큼 하면 땅에 내려와 지상 패턴을 한다(2026-12-15 사용자 컨펌).")]
        private int _airAttacksBeforeLanding = 2;

        [BoxGroup("2페이즈 착지 (임시)"), SerializeField, LabelText("땅에 머무는 시간(초)"), MinValue(0f)]
        [Tooltip("이 동안은 1페이즈 패턴(꼬리 휩쓸기·발 구르기 등)을 쓴다. 지나면 다시 날아오른다.")]
        private float _groundPhaseDuration = 10f;

        [BoxGroup("2페이즈 착지 (임시)"), SerializeField, LabelText("급강하 패링 시 추락(바로 그로기)")]
        [Tooltip("누구든 급강하를 패링하면 게이지와 상관없이 땅에 처박혀 그로기가 된다(2026-12-15 사용자 컨펌).")]
        private bool _diveParryCrash = true;

        [BoxGroup("불바다 (임시)"), SerializeField, LabelText("준비 시간(초)"), MinValue(0.1f)]
        private float _wipeRaiseDuration = 1.5f;

        [BoxGroup("불바다 (임시)"), SerializeField, LabelText("빨간 빛 경고 시간(초)"), MinValue(0.1f)]
        [Tooltip("이 시간 안에 엄폐물(BossCover) 뒤로 숨어야 한다.")]
        private float _wipeWarnDuration = 4f;

        public float SweepWeight => _sweepWeight;
        public float BreathWeight => _breathWeight;
        public float DiveWeight => _diveWeight;
        public float WipeWeight => _wipeWeight;
        public float FlightPhaseHpRatio => _flightPhaseHpRatio;
        public float SweepRaiseDuration => _sweepRaiseDuration;
        public float SweepWarnDuration => _sweepWarnDuration;
        public float SweepRadius => _sweepRadius;
        public float BreathRaiseDuration => _breathRaiseDuration;
        public float BreathWarnDuration => _breathWarnDuration;
        public float BreathRadius => _breathRadius;
        public float DiveRaiseDuration => _diveRaiseDuration;
        public float DiveRadius => _diveRadius;
        public float DiveGroggyMultiplier => _diveGroggyMultiplier;
        public float DiveLandedDuration => _diveLandedDuration;
        public int AirAttacksBeforeLanding => _airAttacksBeforeLanding;
        public float GroundPhaseDuration => _groundPhaseDuration;
        public bool DiveParryCrash => _diveParryCrash;
        public float WipeRaiseDuration => _wipeRaiseDuration;
        public float WipeWarnDuration => _wipeWarnDuration;

        #endregion

        #region Presentation

        [BoxGroup("연출"), SerializeField, LabelText("등장 대사 (Dialogue 테이블, 비면 없음)")]
        [Tooltip("보스는 진지하게 연기한다(GDD 톤). 대사는 짧게.")]
        private LocalizedString _introLine;

        [BoxGroup("연출"), SerializeField, LabelText("2페이즈 대사 (비면 없음)")]
        private LocalizedString _phaseTwoLine;

        [BoxGroup("연출"), SerializeField, LabelText("모델 색 (변형 보스용, 흰색이면 그대로)")]
        private Color _tint = Color.white;

        [BoxGroup("연출"), SerializeField, LabelText("빛나는 색 (변형 보스용, 검정이면 그대로)")]
        private Color _emissionTint = Color.black;

        [BoxGroup("보상 (제안)"), SerializeField, LabelText("마지막 보스 (처치 시 특별 보상)")]
        [Tooltip("GDD: 마지막 보스 처치는 Tier 대신 특별 보상. 2026-12-12 임시: 용수저 외형.")]
        private bool _isFinalBoss;

        public LocalizedString IntroLine => _introLine;
        public LocalizedString PhaseTwoLine => _phaseTwoLine;
        public Color Tint => _tint;
        public Color EmissionTint => _emissionTint;
        public bool IsFinalBoss => _isFinalBoss;

        #endregion

        #region Groggy

        [BoxGroup("그로기 연출 (임시)"), SerializeField, LabelText("무릎 꿇는 시간(초)"), MinValue(0.05f)]
        private float _kneelDuration = 0.6f;

        [BoxGroup("그로기 연출 (임시)"), SerializeField, LabelText("몸이 내려가는 깊이(m)"), MinValue(0f)]
        private float _kneelDepth = 10f;

        [BoxGroup("그로기 연출 (임시)"), SerializeField, LabelText("앞으로 숙이는 각도(도)"), Range(0f, 90f)]
        private float _kneelPitch = 40f;

        public float KneelDuration => _kneelDuration;
        public float KneelDepth => _kneelDepth;
        public float KneelPitch => _kneelPitch;

        #endregion
    }
}
