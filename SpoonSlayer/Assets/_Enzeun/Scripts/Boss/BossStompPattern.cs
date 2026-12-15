using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Enzeun.SO;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using Unity.Netcode;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 보스 다리 공격 패턴(발 구르기·연속·엇박·회피)과 그로기 진행. GDD 원문 규칙:
    /// - 보스 공격은 맞기 직전에 빛이 번쩍이는 전조와 소리가 있다. 진지하게 연출한다.
    /// - 누구든 패링에 1번 성공할 때마다 그로기 수치가 쌓이고, 최대치가 차면 보스가 무릎을 꿇는다(2026-12-11 확정,
    ///   이전의 "전원 패링 1번 = 그로기"를 바꿈). 범위 밖 플레이어는 판정·보고하지 않는다.
    /// - 판정은 각자 자기 화면에서 한다(온라인 지연 때문). 호스트는 공격이 떨어지는 시각만 알려 준다.
    /// - 공격 간격·판정 창은 난이도 표, 체력이 일정 비율 이하면 발악(간격 짧게, 연속 공격 많이).
    /// 사용자 결정(2026-12-11):
    /// - 빛이 켜져 있는 동안 = 패링 판정 창.
    /// - 패링에 실패할 때마다 실패한 사람 이름을 모두에게 띄운다.
    /// - 회피 공격은 빨간 빛, 넓은 범위, 도망갈 시간이 충분해야 한다. 패링 불가, 그로기 없음.
    /// - 모든 공격은 바닥에 빨간 범위 표시를 띄운다.
    /// - 왼다리·오른다리 중 내려찍기마다 랜덤으로 공격한다.
    /// 내려찍기 한 번의 시간 순서: 범위 표시·발 올리기 → (엇박이면 속임 동작) → 빛 켜짐(충돌 WarnDuration초 전)
    /// → 내려찍기 → 충돌 → 늦은 입력 허용 끝(빛 꺼짐) → 판정.
    /// 네트워크 흐름:
    /// 1. 호스트가 패턴과 내려찍기마다의 충돌 시각(서버 시간)을 정해 모두에게 보낸다(<see cref="PlayAttackRpc"/>).
    /// 2. 모두가 그 시각에 맞춰 같은 연출을 재생하고, 각자 자기 플레이어만 판정해 호스트에 보고한다(<see cref="ReportStrikeRpc"/>).
    /// 3. 호스트가 보고마다 그로기 수치를 바꾸고(<see cref="BossController"/>), 차면 모두에게 알린다(<see cref="KneelRpc"/>, <see cref="StandUpRpc"/>).
    /// 클래스 이름은 씬 연결을 유지하려고 그대로 둔다(발 구르기만 있던 시절의 이름).
    /// </summary>
    public class BossStompPattern : NetworkBehaviour
    {
        #region Pattern

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [BoxGroup("참조"), SerializeField, Required, LabelText("몸 (바위 거인·드래곤)")]
        [Tooltip("2026-12-12 구조 변경: 다리·자세 연출은 보스마다 다른 BossBody가 맡는다.")]
        private BossBody _body;

        [BoxGroup("참조"), SerializeField, Required, LabelText("전투 수치")]
        private CombatData _combatData;

        [BoxGroup("참조"), SerializeField, LabelText("엄폐물 레이어")]
        [Tooltip("불바다(코리안 즉사기) 판정. 하늘의 보스에서 내 몸까지 선을 그어 BossCover가 붙은 콜라이더에 막히면 산다.")]
        private LayerMask _coverMask = ~0;

        [BoxGroup("전조"), SerializeField, Required, LabelText("빛 전조 라이트")]
        private Light _flashLight;

        [BoxGroup("전조"), SerializeField, Required, LabelText("빛 전조 구체")]
        private Transform _flashOrb;

        [BoxGroup("전조"), SerializeField, LabelText("빛 세기"), MinValue(0f)]
        private float _flashIntensity = 60f;

        [BoxGroup("전조"), SerializeField, LabelText("빛 켜지는 시간(초)"), MinValue(0.01f)]
        [Tooltip("판정 창이 열리는 순간부터 이 시간 동안 최대 밝기까지 올라간다. 판정 창 길이에는 영향 없음.")]
        private float _flashRiseTime = 0.05f;

        [BoxGroup("전조"), SerializeField, LabelText("빛 꺼지는 시간(초)"), MinValue(0.01f)]
        [Tooltip("판정 창이 닫힌 뒤(충돌 + 늦은 입력 허용) 이 시간 동안 꺼진다. 꺼지는 중에는 판정이 이미 끝났다.")]
        private float _flashFadeTime = 0.1f;

        [BoxGroup("전조"), SerializeField, LabelText("회피 공격 빛 색")]
        private Color _escapeFlashColor = new Color(1f, 0.1f, 0.05f);

        [BoxGroup("전조"), SerializeField, LabelText("발 들 때 피드백 (Feel, 선택)")]
        private MMF_Player _raiseFeedbacks;

        [BoxGroup("전조"), SerializeField, LabelText("빛 전조 피드백 (Feel, 선택)")]
        private MMF_Player _flashFeedbacks;

        [BoxGroup("범위 표시"), SerializeField, Required, LabelText("바닥 범위 표시 (원판)")]
        [Tooltip("지름 1m 원판(Y 두께는 그대로 둔다). 콜라이더 없이. 공격마다 반경에 맞춰 크기를 바꾼다.")]
        private Renderer _areaIndicator;

        [BoxGroup("범위 표시"), SerializeField, LabelText("패링 가능 공격 색")]
        private Color _areaColor = new Color(1f, 0.1f, 0.05f, 0.25f);

        [BoxGroup("범위 표시"), SerializeField, LabelText("회피 공격 색")]
        private Color _escapeAreaColor = new Color(1f, 0f, 0f, 0.5f);

        [BoxGroup("범위 표시"), SerializeField, LabelText("바닥에서 띄우는 높이(m)"), MinValue(0f)]
        private float _areaGroundOffset = 0.03f;

        [BoxGroup("범위 표시"), SerializeField, LabelText("펼쳐지는 시간(초)"), MinValue(0.01f)]
        private float _areaGrowDuration = 0.25f;

        [BoxGroup("충돌"), SerializeField, LabelText("충돌 피드백 (Feel)")]
        private MMF_Player _impactFeedbacks;

        [BoxGroup("충돌"), SerializeField, LabelText("발에 깔리는 반경(m) (임시)"), MinValue(0f)]
        private float _underFootRadius = 2f;

        [BoxGroup("그로기"), SerializeField, LabelText("그로기 시작 피드백 (Feel, 선택)")]
        private MMF_Player _groggyFeedbacks;

        [BoxGroup("네트워크"), SerializeField, LabelText("판정 보고 기다리는 시간(초) (임시)"), MinValue(0f)]
        [Tooltip("마지막 충돌 + 늦은 입력 허용이 지난 뒤, 클라이언트 보고가 도착하기를 이만큼 더 기다린다. 핑보다 길어야 한다.")]
        private float _reportWait = 0.5f;

        /// <summary>공격 결과가 나올 때마다 늘어난다(이전, 다음). 호스트에서만 발생한다.</summary>
        public event Action<int, int> StompCountChanged;

        [ShowInInspector, ReadOnly, LabelText("공격 횟수")]
        public int StompCount { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("마지막 공격 패턴")]
        public BossAttackPattern LastPattern { get; private set; }

        /// <summary>내려찍기 준비(발 들기)가 시작될 때마다 모두에게 발생한다. 인자는 충돌 지점(바닥). 불바다는 제외.</summary>
        public event Action<Vector3> StrikeRaised;

        /// <summary>누가 패링에 실패할 때마다 모두에게 발생한다. 인자는 실패한 사람의 클라이언트 ID 목록.</summary>
        public event Action<ulong[]> ParryBlamed;

        private BossStrike _currentStrike;
        private Vector3 _flashLocalPosition;
        private Quaternion _flashLocalRotation;
        private Vector3 _orbBaseScale;
        private Color _flashBaseColor;
        private Renderer _orbRenderer;
        private Color _orbBaseColor;
        private MaterialPropertyBlock _block;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            // 빛 전조는 공격 지점 기준 같은 자리에 붙인다. 다리끼리 좌우 대칭이라 같은 로컬 위치를 쓴다.
            _flashLocalPosition = _flashLight.transform.localPosition;
            _flashLocalRotation = _flashLight.transform.localRotation;
            _orbBaseScale = _flashOrb.localScale;
            _flashBaseColor = _flashLight.color;
            _block = new MaterialPropertyBlock();

            _orbRenderer = _flashOrb.GetComponent<Renderer>();
            if (_orbRenderer != null && _orbRenderer.sharedMaterial != null && _orbRenderer.sharedMaterial.HasProperty(BaseColorId))
            {
                _orbBaseColor = _orbRenderer.sharedMaterial.GetColor(BaseColorId);
            }
            else
            {
                _orbRenderer = null;
            }

            HideFlash();
            HideArea();
        }

        public override void OnNetworkSpawn()
        {
            _boss.PhaseChanged += OnPhaseChanged;
            if (IsServer)
            {
                RunAsync(destroyCancellationToken).Forget();
            }
        }

        public override void OnNetworkDespawn()
        {
            _boss.PhaseChanged -= OnPhaseChanged;
        }

        private void OnPhaseChanged(int prev, int next)
        {
            _body.OnPhaseChanged(prev, next);
        }

        #endregion

        #region Server

        private int _attackId;
        private int _reportAttackId = -1;
        private BossAttackPattern _forcedPattern;

        // 2페이즈 착지(2026-12-15): 하늘 공격 횟수, 땅에 머무는 중인지와 끝나는 서버 시각, 이번 급강하를 누가 패링했는지.
        private int _airAttackCount;
        private bool _isGroundPhase;
        private double _groundPhaseEnd;
        private bool _isDiveCrashed;
        private int _forcedPoint = -1;

        private double ServerNow => NetworkManager.ServerTime.Time;

        /// <summary>
        /// 다음 공격 패턴을 지정한다(테스트용, 호스트만). None이면 비율대로 고른다.
        /// </summary>
        [Button("다음 패턴 지정 (호스트)"), BoxGroup("테스트")]
        public void ForceNextPattern(BossAttackPattern pattern)
        {
            _forcedPattern = pattern;
        }

        private async UniTaskVoid RunAsync(CancellationToken ct)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(_boss.Data.FirstStompDelay), cancellationToken: ct);

            while (!ct.IsCancellationRequested && !_boss.IsDead && IsSpawned)
            {
                if (_boss.State != BossState.Normal)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, ct);
                    continue;
                }

                // 공격 사이에 타격만으로 그로기 수치가 찼을 수도 있다.
                if (_boss.IsGroggyFull)
                {
                    await ServerGroggyAsync(ct);
                    continue;
                }

                // 약점 몰이 실험(2026-12-15): 랜덤 패턴 대신 "열린 다리를 다 같이 때리면 그 다리를 든다" 루프.
                if (_boss.IsHerdMode)
                {
                    await ServerHerdAsync(ct);
                    continue;
                }

                EndGroundPhaseIfOver();
                BossAttackPattern pattern = PickPattern();
                bool isAirAttack = _boss.Phase >= 2 && !_isGroundPhase;
                await ServerAttackAsync(pattern, ct);
                if (_boss.IsDead)
                {
                    return;
                }

                CountAirAttack(isAirAttack && !_isDiveCrashed);

                // 간격 동안 그로기 수치가 차면 바로 무릎 꿇게 기다리기를 끊는다.
                // 람다: 이번 간격의 끝 시각(waitEnd)을 캡처해야 해서 쓴다.
                float waitEnd = Time.time + PickInterval();
                await UniTask.WaitUntil(() => Time.time >= waitEnd || _boss.IsGroggyFull || _boss.IsDead, cancellationToken: ct);
            }
        }

        /// <summary>
        /// 약점 몰이 한 바퀴(호스트). 열린 다리에 팀 타수가 차거나 기다림 시간이 지나면 그 다리로 내려찍고(패링),
        /// 끝나면 보호막을 다른 다리로 옮긴다. 그로기가 차면 바로 돌아가 무릎 꿇기를 먼저 한다.
        /// </summary>
        private async UniTask ServerHerdAsync(CancellationToken ct)
        {
            // 람다: 이번 기다림의 끝 시각(waitEnd)을 캡처해야 해서 쓴다.
            float waitEnd = Time.time + _boss.Data.HerdMaxWait;
            await UniTask.WaitUntil(
                () => _boss.IsHerdLiftReady || Time.time >= waitEnd || _boss.IsGroggyFull || _boss.IsDead || _boss.State != BossState.Normal,
                cancellationToken: ct);
            if (_boss.IsDead || _boss.IsGroggyFull || _boss.State != BossState.Normal)
            {
                return;
            }

            _forcedPoint = _boss.OpenLeg;
            await ServerAttackAsync(BossAttackPattern.Stomp, ct);
            if (_boss.IsDead)
            {
                return;
            }

            _boss.MoveOpenLeg(_body.StrikePointCount);
        }

        /// <summary>
        /// 2페이즈에서 하늘 공격을 정해진 횟수만큼 하면 땅에 내려온다(2026-12-15 사용자 컨펌: 계속 날기만 해서 때릴 수가 없음).
        /// </summary>
        private void CountAirAttack(bool isAirAttack)
        {
            if (!isAirAttack || _isGroundPhase || _boss.Phase < 2)
            {
                return;
            }

            _airAttackCount++;
            if (_airAttackCount < _boss.Data.AirAttacksBeforeLanding)
            {
                return;
            }

            _isGroundPhase = true;
            _groundPhaseEnd = ServerNow + _boss.Data.GroundPhaseDuration;
            GroundHoldRpc(true);
        }

        private void EndGroundPhaseIfOver()
        {
            if (!_isGroundPhase || ServerNow < _groundPhaseEnd)
            {
                return;
            }

            _isGroundPhase = false;
            _airAttackCount = 0;
            GroundHoldRpc(false);
        }

        [Rpc(SendTo.Everyone)]
        private void GroundHoldRpc(bool isHolding)
        {
            _body.SetGroundHold(isHolding);
        }

        /// <summary>
        /// 다음 공격까지의 간격. 난이도 표 값을 쓰고, 발악 중이면 배율을 곱한다(GDD 제안).
        /// </summary>
        private float PickInterval()
        {
            DifficultyData difficulty = _boss.Difficulty;
            float min = _boss.Data.StompIntervalMin;
            float max = _boss.Data.StompIntervalMax;
            if (difficulty != null)
            {
                min = difficulty.AttackIntervalMin;
                max = difficulty.AttackIntervalMax;
            }

            float interval = UnityEngine.Random.Range(min, Mathf.Max(min, max));
            if (_boss.IsEnraged && difficulty != null)
            {
                interval *= difficulty.EnrageIntervalMultiplier;
            }

            return interval;
        }

        /// <summary>
        /// BossData의 패턴 비율대로 고른다. 발악 중에는 연속 공격 비율이 커진다.
        /// 2페이즈(드래곤 비행)는 급강하·브레스·불바다(즉사기를 허용한 난이도만)에서 고른다. 비율이 모두 0이면 발 구르기.
        /// </summary>
        private BossAttackPattern PickPattern()
        {
            if (_forcedPattern != BossAttackPattern.None)
            {
                BossAttackPattern forced = _forcedPattern;
                _forcedPattern = BossAttackPattern.None;
                return forced;
            }

            BossData data = _boss.Data;
            DifficultyData difficulty = _boss.Difficulty;
            _weights.Clear();
            if (_boss.Phase >= 2 && !_isGroundPhase)
            {
                AddWeight(BossAttackPattern.Dive, data.DiveWeight);
                AddWeight(BossAttackPattern.Breath, data.BreathWeight);
                if (difficulty != null && difficulty.AllowWipe)
                {
                    AddWeight(BossAttackPattern.Wipe, data.WipeWeight);
                }

                return Roll(BossAttackPattern.Dive);
            }

            float comboWeight = data.ComboWeight;
            if (_boss.IsEnraged && difficulty != null)
            {
                comboWeight *= difficulty.EnrageComboWeightMultiplier;
            }

            AddWeight(BossAttackPattern.Stomp, data.StompWeight);
            AddWeight(BossAttackPattern.Combo, comboWeight);
            AddWeight(BossAttackPattern.OffBeat, data.OffBeatWeight);
            AddWeight(BossAttackPattern.Escape, data.EscapeWeight);
            AddWeight(BossAttackPattern.Sweep, data.SweepWeight);
            AddWeight(BossAttackPattern.Breath, data.BreathWeight);
            return Roll(BossAttackPattern.Stomp);
        }

        private readonly System.Collections.Generic.List<(BossAttackPattern Pattern, float Weight)> _weights =
            new System.Collections.Generic.List<(BossAttackPattern Pattern, float Weight)>();

        private void AddWeight(BossAttackPattern pattern, float weight)
        {
            if (weight > 0f)
            {
                _weights.Add((pattern, weight));
            }
        }

        private BossAttackPattern Roll(BossAttackPattern fallback)
        {
            float total = 0f;
            for (int i = 0; i < _weights.Count; i++)
            {
                total += _weights[i].Weight;
            }

            if (total <= 0f)
            {
                return fallback;
            }

            float roll = UnityEngine.Random.value * total;
            for (int i = 0; i < _weights.Count; i++)
            {
                if (roll < _weights[i].Weight)
                {
                    return _weights[i].Pattern;
                }

                roll -= _weights[i].Weight;
            }

            return _weights[_weights.Count - 1].Pattern;
        }

        /// <summary>이 판의 패링 판정 창(빛 켜진 시간). 난이도마다 다르다.</summary>
        private float ParryWindow
        {
            get
            {
                DifficultyData difficulty = _boss.Difficulty;
                return difficulty != null ? difficulty.ParryWindow : _combatData.ParryWindow;
            }
        }

        /// <summary>이 판의 늦은 입력 허용. 난이도마다 다르다.</summary>
        private float ParryLateGrace
        {
            get
            {
                DifficultyData difficulty = _boss.Difficulty;
                return difficulty != null ? difficulty.ParryLateGrace : _combatData.ParryLateGrace;
            }
        }

        /// <summary>패턴마다 준비 동작 시간(발 들기, 꼬리 당기기, 목표 위로 날아가기).</summary>
        private float GetRaiseDuration(BossAttackPattern pattern)
        {
            BossData data = _boss.Data;
            switch (pattern)
            {
                case BossAttackPattern.Sweep:
                    return data.SweepRaiseDuration;
                case BossAttackPattern.Breath:
                    return data.BreathRaiseDuration;
                case BossAttackPattern.Dive:
                    return data.DiveRaiseDuration;
                case BossAttackPattern.Wipe:
                    return data.WipeRaiseDuration;
                default:
                    return data.StompRaiseDuration;
            }
        }

        /// <summary>
        /// 패턴의 내려찍기 타이밍을 만든다. 첫 내려찍기는 지금부터 준비 동작 시간 뒤에 시작한다.
        /// </summary>
        private BossStrike[] BuildStrikes(BossAttackPattern pattern)
        {
            BossData data = _boss.Data;
            float window = ParryWindow;
            double firstWarnStart = ServerNow + GetRaiseDuration(pattern);

            switch (pattern)
            {
                case BossAttackPattern.Combo:
                {
                    int count = UnityEngine.Random.Range(data.ComboCountMin, Mathf.Max(data.ComboCountMin, data.ComboCountMax) + 1);
                    DifficultyData difficulty = _boss.Difficulty;
                    if (_boss.IsEnraged && difficulty != null)
                    {
                        count += difficulty.EnrageComboExtra;
                    }

                    // 앞 공격에 누른 입력이 다음 공격의 '성급한 패링'으로 잡히지 않게 최소 간격을 둔다.
                    float minReraise = ParryLateGrace + _combatData.ParryEarlyLockout + 0.1f;
                    float reraise = Mathf.Max(data.ComboReraiseDuration, minReraise);

                    var strikes = new BossStrike[count];
                    double impact = firstWarnStart + window;
                    for (int i = 0; i < count; i++)
                    {
                        strikes[i] = MakeParryableStrike(impact, 0f, data.StompRadius);
                        impact += reraise + window;
                    }

                    return strikes;
                }
                case BossAttackPattern.OffBeat:
                {
                    float pause = UnityEngine.Random.Range(data.OffBeatPauseMin, Mathf.Max(data.OffBeatPauseMin, data.OffBeatPauseMax));
                    float feint = data.OffBeatFeintDuration + pause;
                    return new[] { MakeParryableStrike(firstWarnStart + feint + window, feint, data.StompRadius) };
                }
                case BossAttackPattern.Escape:
                    return new[] { MakeHazardStrike(firstWarnStart, data.EscapeWarnDuration, data.EscapeRadius) };
                case BossAttackPattern.Sweep:
                    return new[] { MakeHazardStrike(firstWarnStart, data.SweepWarnDuration, data.SweepRadius) };
                case BossAttackPattern.Breath:
                {
                    BossStrike strike = MakeHazardStrike(firstWarnStart, data.BreathWarnDuration, data.BreathRadius);
                    strike.TargetPosition = PickTargetPosition();
                    return new[] { strike };
                }
                case BossAttackPattern.Dive:
                {
                    BossStrike strike = MakeParryableStrike(firstWarnStart + window, 0f, data.DiveRadius);
                    strike.TargetPosition = PickTargetPosition();
                    strike.GroggyMultiplier = data.DiveGroggyMultiplier;
                    return new[] { strike };
                }
                case BossAttackPattern.Wipe:
                    return new[] { MakeHazardStrike(firstWarnStart, data.WipeWarnDuration, 9999f) };
                default:
                    return new[] { MakeParryableStrike(firstWarnStart + window, 0f, data.StompRadius) };
            }
        }

        private BossStrike MakeParryableStrike(double impactTime, float feintDuration, float radius)
        {
            return new BossStrike
            {
                ImpactTime = impactTime,
                WarnDuration = ParryWindow,
                FeintDuration = feintDuration,
                Radius = radius,
                IsParryable = true,
                LateGrace = ParryLateGrace,
                GroggyMultiplier = 1f
            };
        }

        /// <summary>패링할 수 없는 공격(회피·꼬리·브레스·불바다). 빛은 충돌까지 켜진다.</summary>
        private static BossStrike MakeHazardStrike(double warnStart, float warnDuration, float radius)
        {
            return new BossStrike
            {
                ImpactTime = warnStart + warnDuration,
                WarnDuration = warnDuration,
                FeintDuration = 0f,
                Radius = radius,
                IsParryable = false,
                LateGrace = 0f,
                GroggyMultiplier = 1f
            };
        }

        /// <summary>
        /// 브레스·급강하가 노릴 자리. 서 있는 플레이어 중 한 명을 랜덤으로 고른다(호스트는 NetworkTransform으로 모두의 위치를 안다).
        /// 아무도 없으면 보스 앞.
        /// </summary>
        private Vector3 PickTargetPosition()
        {
            var players = PlayerCombatant.All;
            int count = 0;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].IsStanding)
                {
                    count++;
                }
            }

            Vector3 ground = transform.position;
            if (count == 0)
            {
                return ground + transform.forward * 12f;
            }

            int pick = UnityEngine.Random.Range(0, count);
            for (int i = 0; i < players.Count; i++)
            {
                if (!players[i].IsStanding)
                {
                    continue;
                }

                if (pick == 0)
                {
                    Vector3 position = players[i].transform.position;
                    return new Vector3(position.x, ground.y, position.z);
                }

                pick--;
            }

            return ground;
        }

        private async UniTask ServerAttackAsync(BossAttackPattern pattern, CancellationToken ct)
        {
            BossData data = _boss.Data;
            _boss.SetState(BossState.Stomping);

            _attackId++;
            _reportAttackId = _attackId;
            _isDiveCrashed = false;

            BossStrike[] strikes = BuildStrikes(pattern);

            // 내려찍기마다 공격 지점(다리·앞발)을 랜덤으로 고른다(2026-12-11 사용자 결정).
            for (int i = 0; i < strikes.Length; i++)
            {
                strikes[i].Pattern = pattern;
                strikes[i].PointIndex = _forcedPoint >= 0 ? (byte)_forcedPoint : _body.PickStrikePoint(pattern);
            }

            _forcedPoint = -1;

            LastPattern = pattern;
            PlayAttackRpc(_attackId, pattern, strikes);

            // 모두의 판정 보고가 도착할 때까지 기다린다. 보고는 도착하는 대로 그로기 수치에 반영된다.
            // 람다: 이번 공격의 판정 시각(resolveTime)을 캡처해야 해서 쓴다.
            BossStrike last = strikes[strikes.Length - 1];
            double resolveTime = last.ImpactTime + last.LateGrace + _reportWait;
            await UniTask.WaitUntil(() => ServerNow >= resolveTime || _boss.IsDead, cancellationToken: ct);

            _reportAttackId = -1;
            int prev = StompCount;
            StompCount = prev + 1;
            StompCountChanged?.Invoke(prev, StompCount);
            if (_boss.IsDead)
            {
                return;
            }

            // 공격 도중 그로기 수치가 찼거나 급강하를 패링당해 추락했으면 공격이 끝나자마자 무릎을 꿇는다.
            if (_boss.IsGroggyFull || _isDiveCrashed)
            {
                if (_isDiveCrashed)
                {
                    _airAttackCount = 0;
                }

                await ServerGroggyAsync(ct);
                return;
            }

            await UniTask.Delay(TimeSpan.FromSeconds(data.StompRecoverDuration), cancellationToken: ct);
            _boss.SetState(BossState.Normal);
        }

        [Rpc(SendTo.Everyone)]
        private void BlameRpc(ulong[] failedClientIds)
        {
            // 결과 화면 "오늘의 범인" 기록: 내 플레이어가 지목됐으면 내가 센다.
            PlayerCombatant local = PlayerCombatant.Local;
            if (local != null && local.Network != null && Array.IndexOf(failedClientIds, local.Network.OwnerClientId) >= 0)
            {
                local.Network.IncreaseBlamedCount();
            }

            ParryBlamed?.Invoke(failedClientIds);
        }

        /// <summary>
        /// 내려찍기 한 번의 판정 보고(패링 가능한 공격만, 범위 안에 있던 사람만 보낸다).
        /// 성공하면 그 사람의 그로기 배율로 수치를 쌓고, 실패하면 난이도에 따라 깎고 모두에게 알린다(2026-12-11 확정:
        /// 실패할 때마다 "OO이(가) 패링에 실패했습니다!!").
        /// </summary>
        [Rpc(SendTo.Server)]
        private void ReportStrikeRpc(int attackId, bool isParried, float groggyGainMultiplier, RpcParams rpcParams = default)
        {
            // 이미 판정이 끝난 공격의 늦은 보고는 버린다.
            if (attackId != _reportAttackId || _boss.IsDead)
            {
                return;
            }

            if (isParried)
            {
                _boss.AddParryGroggy(groggyGainMultiplier);
                if (LastPattern == BossAttackPattern.Dive && _boss.Data.DiveParryCrash)
                {
                    _isDiveCrashed = true;
                }

                return;
            }

            _boss.ApplyParryFail();
            BlameRpc(new[] { rpcParams.Receive.SenderClientId });
        }

        private async UniTask ServerGroggyAsync(CancellationToken ct)
        {
            _boss.SetState(BossState.Groggy);
            KneelRpc();

            float duration = _combatData.GroggyDuration + GetPartyGroggyDurationBonus();
            await UniTask.Delay(TimeSpan.FromSeconds(_boss.Data.KneelDuration + duration), cancellationToken: ct);
            if (_boss.IsDead)
            {
                return;
            }

            StandUpRpc();
            await UniTask.Delay(TimeSpan.FromSeconds(_boss.Data.KneelDuration * 1.5f), cancellationToken: ct);
            _boss.ResetGroggy();
            _boss.SetState(BossState.Normal);
        }

        /// <summary>
        /// 그로기 지속 성장은 보스 한 마리에 하나만 적용되므로 파티에서 가장 큰 값을 쓴다(2026-12-12 임시 판단).
        /// </summary>
        private static float GetPartyGroggyDurationBonus()
        {
            float best = 0f;
            var players = PlayerCombatant.All;
            for (int i = 0; i < players.Count; i++)
            {
                PlayerNetwork network = players[i].Network;
                if (network != null && network.IsSpawned)
                {
                    best = Mathf.Max(best, network.GroggyDurationBonus);
                }
            }

            return best;
        }

        #endregion

        #region Client

        private CancellationTokenSource _attackCts;

        public override void OnDestroy()
        {
            CancelAttack();
            base.OnDestroy();
        }

        [Rpc(SendTo.Everyone)]
        private void PlayAttackRpc(int attackId, BossAttackPattern pattern, BossStrike[] strikes)
        {
            CancelAttack();
            _attackCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);

            // 서버 시간을 내 Time.time으로 바꾸는 차이. 호스트는 0이다.
            float toLocal = Time.time - (float)NetworkManager.ServerTime.Time;
            PlayAttackAsync(attackId, strikes, toLocal, _attackCts.Token).Forget();
        }

        private async UniTaskVoid PlayAttackAsync(int attackId, BossStrike[] strikes, float toLocal, CancellationToken ct)
        {
            for (int i = 0; i < strikes.Length; i++)
            {
                BossStrike strike = strikes[i];
                float impactTime = (float)strike.ImpactTime + toLocal;
                bool isAlive = await PlayStrikeAsync(strike, impactTime, ct);

                // 내려찍는 도중에 보스가 죽었으면 판정하지 않는다(처치 연출 중에 날아가는 것 방지).
                if (!isAlive || _boss.IsDead)
                {
                    return;
                }

                ResolveLocalImpact(attackId, impactTime, strike);
            }
        }

        /// <summary>
        /// 내려찍기 한 번의 연출. 보스가 도중에 죽으면 false.
        /// </summary>
        private async UniTask<bool> PlayStrikeAsync(BossStrike strike, float impactTime, CancellationToken ct)
        {
            BossData data = _boss.Data;
            float warnStart = impactTime - strike.WarnDuration;
            float feintStart = warnStart - strike.FeintDuration;

            // 1. 바닥 범위 표시 + 준비 동작. 늦게 받은 만큼 빨리 한다.
            _currentStrike = strike;
            _body.PrepareStrike(strike);
            AttachFlash(strike);
            ShowArea(strike.Radius, strike.IsParryable, strike.Pattern);
            PlayFeedbacks(_raiseFeedbacks, ImpactPosition);
            if (strike.Pattern != BossAttackPattern.Wipe)
            {
                StrikeRaised?.Invoke(ImpactPosition);
            }

            await _body.RaiseAsync(strike, Mathf.Max(0.02f, feintStart - Time.time), ct);
            if (_boss.IsDead)
            {
                ResetLeg();
                return false;
            }

            // 범위 표시는 몸이 목표로 옮겨 간 뒤 위치를 다시 맞춘다(급강하).
            MoveArea();

            // 2. 엇박: 발을 반쯤 내렸다가 다시 올리고, 빛 없이 잠깐 멈춘다.
            if (strike.FeintDuration > 0f)
            {
                float motion = Mathf.Min(data.OffBeatFeintDuration, strike.FeintDuration);
                await _body.FeintAsync(strike, motion, ct);
                await WaitUntilAsync(warnStart, ct);
            }

            // 3. 빛 전조. 패링 가능하면 판정 창이 닫힐 때까지(충돌 + 늦은 입력 허용), 패링 불가 공격은 빨간 빛으로 충돌까지.
            float litEnd = strike.IsParryable ? impactTime + strike.LateGrace : impactTime;
            Color flashColor = strike.IsParryable ? _flashBaseColor : _escapeFlashColor;
            PlayFlash(litEnd - Time.time, flashColor);
            PlayFeedbacks(_flashFeedbacks, ImpactPosition);

            await WaitUntilAsync(impactTime - data.StompSlamDuration, ct);

            // 4. 충돌 동작
            await _body.SlamAsync(strike, Mathf.Clamp(impactTime - Time.time, 0.02f, data.StompSlamDuration), ct);
            PlayFeedbacks(_impactFeedbacks, ImpactPosition);
            HideArea();

            // 5. 늦게 누른 패링까지 받아 준다. 판정 기준은 정해진 충돌 시각이다.
            if (strike.IsParryable)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(strike.LateGrace), cancellationToken: ct);
            }

            return true;
        }

        /// <summary>지금 공격의 충돌 지점(바닥 높이).</summary>
        private Vector3 ImpactPosition => _body.GetImpactPoint(_currentStrike);

        /// <summary>빛 전조를 이번 공격 지점으로 옮긴다.</summary>
        private void AttachFlash(BossStrike strike)
        {
            Transform flash = _flashLight.transform;
            flash.SetParent(_body.GetFlashAnchor(strike), false);
            flash.localPosition = _flashLocalPosition;
            flash.localRotation = _flashLocalRotation;
        }

        private static UniTask WaitUntilAsync(float time, CancellationToken ct)
        {
            float wait = Mathf.Max(0f, time - Time.time);
            return UniTask.Delay(TimeSpan.FromSeconds(wait), cancellationToken: ct);
        }

        /// <summary>
        /// 내 플레이어가 범위 안이면 판정을 맡기고, 패링 가능한 공격이면 결과를 호스트에 보고한다. 범위 밖이면 보고하지 않는다.
        /// 꼬리 휩쓸기는 충돌 순간 공중이면 피하고, 불바다는 엄폐물 뒤면 산다(2026-12-12).
        /// </summary>
        private void ResolveLocalImpact(int attackId, float impactTime, BossStrike strike)
        {
            PlayerCombatant target = PlayerCombatant.Local;
            if (target == null || !target.CanReceiveStomp)
            {
                return;
            }

            Vector3 center = ImpactPosition;
            float distance = Vector3.ProjectOnPlane(target.transform.position - center, Vector3.up).magnitude;
            if (distance > strike.Radius)
            {
                return;
            }

            if (strike.Pattern == BossAttackPattern.Sweep && target.IsAirborne)
            {
                target.NotifyDodged();
                return;
            }

            if (strike.Pattern == BossAttackPattern.Wipe && IsCovered(target))
            {
                target.NotifyDodged();
                return;
            }

            bool isUnderFoot = distance <= _underFootRadius;
            int hitsToDown = 3;
            if (_boss.Difficulty != null)
            {
                hitsToDown = _boss.Difficulty.HitsToDown;
            }

            bool isParried = target.ResolveStomp(center, impactTime, isUnderFoot, strike, hitsToDown);
            if (!strike.IsParryable)
            {
                // 패링할 수 없는 공격은 막는 공격이 아니라서 그로기·실패 알림과 관계없다.
                return;
            }

            PlayerStats stats = target.Growth.Stats;
            float gain = stats.GroggyGainMultiplier * Mathf.Max(0f, strike.GroggyMultiplier);
            if (strike.Pattern == BossAttackPattern.Dive)
            {
                gain *= 1f + stats.DiveCounterBonus;
            }

            ReportStrikeRpc(attackId, isParried, gain);
        }

        /// <summary>하늘의 보스(빛 전조 자리)에서 내 가슴까지 선을 그어 엄폐물(BossCover)에 막히는지.</summary>
        private bool IsCovered(PlayerCombatant target)
        {
            Vector3 from = _flashLight.transform.position;
            Vector3 to = target.transform.position + Vector3.up * 1.2f;
            Vector3 direction = to - from;
            RaycastHit[] hits = Physics.RaycastAll(from, direction.normalized, direction.magnitude, _coverMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider.GetComponentInParent<BossCover>() != null)
                {
                    return true;
                }
            }

            return false;
        }

        [Rpc(SendTo.Everyone)]
        private void KneelRpc()
        {
            PlayFeedbacks(_groggyFeedbacks, _body.transform.position);
            _body.KneelAsync(destroyCancellationToken).Forget();
        }

        [Rpc(SendTo.Everyone)]
        private void StandUpRpc()
        {
            _body.StandUpAsync(destroyCancellationToken).Forget();
        }

        private void CancelAttack()
        {
            if (_attackCts == null)
            {
                return;
            }

            _attackCts.Cancel();
            _attackCts.Dispose();
            _attackCts = null;
        }

        private void ResetLeg()
        {
            _body.ResetPose();
            HideFlash();
            HideArea();
        }

        private static void PlayFeedbacks(MMF_Player feedbacks, Vector3 position)
        {
            if (feedbacks != null)
            {
                feedbacks.PlayFeedbacks(position);
            }
        }

        #endregion

        #region Flash

        private Sequence _flash;

        /// <summary>
        /// 빛을 켜서 <paramref name="litDuration"/>초 동안 유지한 뒤 끈다. 패링 가능한 공격은 켜져 있는 시간이 곧 판정 창이다.
        /// </summary>
        private void PlayFlash(float litDuration, Color color)
        {
            if (_flash != null && _flash.IsActive())
            {
                _flash.Kill();
            }

            _flashLight.color = color;
            _flashLight.enabled = true;
            _flashLight.intensity = 0f;
            _flashOrb.gameObject.SetActive(true);
            _flashOrb.localScale = Vector3.zero;
            SetOrbColor(color == _flashBaseColor ? _orbBaseColor : color);

            // 빠르게 켜지고 → 판정 창 동안 최대 밝기 유지 → 창이 닫히면 빠르게 꺼진다.
            float rise = Mathf.Min(_flashRiseTime, Mathf.Max(0.01f, litDuration));
            float hold = Mathf.Max(0f, litDuration - rise);
            _flash = DOTween.Sequence()
                .Append(_flashLight.DOIntensity(_flashIntensity, rise))
                .Join(_flashOrb.DOScale(_orbBaseScale, rise).SetEase(Ease.OutBack))
                .AppendInterval(hold)
                .Append(_flashLight.DOIntensity(0f, _flashFadeTime))
                .Join(_flashOrb.DOScale(Vector3.zero, _flashFadeTime).SetEase(Ease.InQuad))
                .OnComplete(HideFlash)
                .SetLink(gameObject);
        }

        private void SetOrbColor(Color color)
        {
            if (_orbRenderer == null)
            {
                return;
            }

            _orbRenderer.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, color);
            _orbRenderer.SetPropertyBlock(_block);
        }

        private void HideFlash()
        {
            _flashLight.enabled = false;
            _flashOrb.gameObject.SetActive(false);
        }

        #endregion

        #region Area

        private Tween _areaTween;

        /// <summary>
        /// 충돌 지점 바닥에 반경 <paramref name="radius"/>m 원을 펼친다. 충돌할 때 <see cref="HideArea"/>로 끈다.
        /// </summary>
        private void ShowArea(float radius, bool isParryable, BossAttackPattern pattern)
        {
            if (_areaTween != null && _areaTween.IsActive())
            {
                _areaTween.Kill();
            }

            Transform area = _areaIndicator.transform;
            MoveArea();

            // 불바다는 맵 전체라 바닥 원을 그리지 않는다(빨간 하늘 빛과 대사로 알린다).
            if (pattern == BossAttackPattern.Wipe)
            {
                _areaIndicator.gameObject.SetActive(false);
                return;
            }

            // 부모 크기와 상관없이 세계 기준 지름이 2r이 되게 한다.
            Vector3 parentScale = area.parent != null ? area.parent.lossyScale : Vector3.one;
            float diameter = radius * 2f;
            var target = new Vector3(diameter / parentScale.x, area.localScale.y, diameter / parentScale.z);
            area.localScale = new Vector3(0f, target.y, 0f);

            _areaIndicator.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, isParryable ? _areaColor : _escapeAreaColor);
            _areaIndicator.SetPropertyBlock(_block);
            _areaIndicator.gameObject.SetActive(true);

            _areaTween = area.DOScale(target, _areaGrowDuration).SetEase(Ease.OutCubic).SetLink(gameObject);
        }

        private void MoveArea()
        {
            Vector3 center = ImpactPosition;
            _areaIndicator.transform.position = new Vector3(center.x, transform.position.y + _areaGroundOffset, center.z);
        }

        private void HideArea()
        {
            if (_areaTween != null && _areaTween.IsActive())
            {
                _areaTween.Kill();
            }

            if (_areaIndicator != null)
            {
                _areaIndicator.gameObject.SetActive(false);
            }
        }

        #endregion
    }
}
