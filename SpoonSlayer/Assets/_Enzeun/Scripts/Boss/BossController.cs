using System;
using Enzeun.SO;
using Sirenix.OdinInspector;
using Unity.Netcode;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 보스 상태. 0번은 런타임 상태 규칙에 따라 Normal.
    /// </summary>
    public enum BossState
    {
        Normal = 0,
        Stomping = 1,
        Groggy = 2,
        Dead = 3,
    }

    /// <summary>
    /// 보스 체력·그로기 수치·상태의 유일한 주인. 보스 체력은 여기서만 바뀐다(CLAUDE.md 멀티플레이 규칙).
    /// 호스트만 값을 바꾸고, NetworkVariable로 모두에게 퍼진다. 클라이언트는 <see cref="RequestHit"/>으로 요청만 보낸다.
    /// 데미지 숫자는 각자 화면에서 <see cref="CalculateDamage"/>로 먼저 계산해 바로 보여 준다.
    /// 프로토타입 신뢰 모델: 클라이언트가 계산한 데미지를 그대로 받는다(친구끼리 협동이라 검증 생략).
    /// GDD 원문 규칙(2026-12-11):
    /// - 난이도는 방장이 정하고 모두에게 같게 적용된다. 인원 보정(체력·그로기)은 판이 시작될 때 한 번만 정한다.
    /// - 그로기 수치: 패링 1번 = 100(성장 배율), 타격 1번 = 조금. 마지막 패링 뒤 일정 시간이 지나면 계속 줄어든다.
    ///   최대치가 차면 그로기, 끝나면 0. 하드·코리안은 패링 실패 시 깎인다.
    /// - 발악: 체력이 일정 비율 이하가 되면 공격이 잦아진다(BossStompPattern이 본다).
    /// </summary>
    public class BossController : NetworkBehaviour
    {
        #region Health

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스 설정")]
        private BossData _data;

        [BoxGroup("참조"), SerializeField, Required, LabelText("전투 수치")]
        private CombatData _combatData;

        [BoxGroup("참조"), SerializeField, Required, LabelText("난이도 (캐주얼·하드·코리안)")]
        private DifficultyData[] _difficulties;

        [BoxGroup("참조"), SerializeField, LabelText("보스 목록 (변형 보스용)")]
        [Tooltip("대기실에서 고른 보스가 이 씬을 쓰는 보스면 그 설정으로 바꾼다(같은 씬을 쓰는 변형 보스). 비면 위 '보스 설정' 그대로.")]
        private BossRosterData _roster;

        /// <summary>보스 설정이 정해졌을 때(네트워크 접속 직후) 발생한다. 변형 보스면 이름·색이 바뀐다.</summary>
        public event Action<BossData> DataResolved;

        private readonly NetworkVariable<int> _bossIndex = new NetworkVariable<int>(-1);

        /// <summary>체력이 바뀔 때만 발생한다(이전, 다음). 모든 컴퓨터에서 발생한다.</summary>
        public event Action<int, int> HpChanged;

        /// <summary>팀 전체 숟가락질 횟수가 바뀔 때만 발생한다(이전, 다음). 모든 컴퓨터에서 발생한다.</summary>
        public event Action<int, int> TotalHitsChanged;

        private readonly NetworkVariable<int> _hp = new NetworkVariable<int>();
        private readonly NetworkVariable<int> _maxHp = new NetworkVariable<int>(1);
        private readonly NetworkVariable<int> _totalHits = new NetworkVariable<int>();
        private readonly NetworkVariable<GameDifficulty> _difficulty = new NetworkVariable<GameDifficulty>(GameDifficulty.Casual);
        private readonly NetworkVariable<int> _playerCount = new NetworkVariable<int>(1);

        [ShowInInspector, ReadOnly, LabelText("현재 체력")]
        public int Hp { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("최대 체력 (인원 보정 후)")]
        public int MaxHp => Mathf.Max(1, _maxHp.Value);

        [ShowInInspector, ReadOnly, LabelText("팀 숟가락질 횟수")]
        public int TotalHits { get; private set; }

        public BossData Data => _data;
        public bool IsDead => State == BossState.Dead;

        /// <summary>판이 시작될 때의 인원(인원 보정 기준).</summary>
        public int PlayerCount => Mathf.Max(1, _playerCount.Value);

        /// <summary>이 판의 난이도 수치. 모든 컴퓨터에서 같은 값이다.</summary>
        [ShowInInspector, ReadOnly, LabelText("난이도")]
        public DifficultyData Difficulty => FindDifficulty(_difficulty.Value);

        private void Awake()
        {
            // 네트워크가 붙기 전에도 HUD가 그릴 수 있게 기본값을 넣어 둔다.
            Hp = _data.MaxHp;
            TotalHits = 0;
            State = BossState.Normal;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                GameDifficulty difficulty = RoomSettings.Difficulty;
                if (difficulty == GameDifficulty.None)
                {
                    difficulty = GameDifficulty.Casual;
                }

                // 인원은 판이 시작될 때 한 번만 정한다(대기실에서 시작한 인원).
                _bossIndex.Value = FindRosterIndex(RoomSettings.SelectedBossIndex);
                ResolveData(_bossIndex.Value);

                int players = Mathf.Max(RoomSettings.MatchPlayerCount, NetworkManager.ConnectedClientsIds.Count);
                _difficulty.Value = difficulty;
                _playerCount.Value = players;
                _maxHp.Value = Mathf.Max(1, Mathf.RoundToInt(_data.MaxHp * _combatData.GetHpScale(players)));
                _hp.Value = _maxHp.Value;
                _totalHits.Value = 0;
                _state.Value = BossState.Normal;
                _groggy.Value = 0f;
                _isEnraged.Value = false;
                _phase.Value = 1;
                _openLeg.Value = 0;
                HerdHits = 0;
                _lastParryTime = Time.time;

#if UNITY_EDITOR
                Debug.Log($"[BossController] : {difficulty}, {players}명, 체력 {_maxHp.Value}, 그로기 최대 {GroggyMax:0}");
#endif
            }
            else
            {
                ResolveData(_bossIndex.Value);
            }

            _hp.OnValueChanged += OnHpValueChanged;
            _totalHits.OnValueChanged += OnTotalHitsValueChanged;
            _state.OnValueChanged += OnStateValueChanged;
            _groggy.OnValueChanged += OnGroggyValueChanged;
            _isEnraged.OnValueChanged += OnEnragedValueChanged;
            _phase.OnValueChanged += OnPhaseValueChanged;
            _openLeg.OnValueChanged += OnOpenLegValueChanged;

            // 늦게 들어온 사람도 현재 값으로 맞춘다. 최대 체력이 정해진 뒤라 체력 바가 맞게 그려진다.
            ApplyHp(_hp.Value, true);
            ApplyTotalHits(_totalHits.Value);
            ApplyState(_state.Value);
            ApplyGroggy(_groggy.Value, true);
            ApplyEnraged(_isEnraged.Value);
            ApplyPhase(_phase.Value);
            ApplyOpenLeg(_openLeg.Value, true);
        }

        public override void OnNetworkDespawn()
        {
            _hp.OnValueChanged -= OnHpValueChanged;
            _totalHits.OnValueChanged -= OnTotalHitsValueChanged;
            _state.OnValueChanged -= OnStateValueChanged;
            _groggy.OnValueChanged -= OnGroggyValueChanged;
            _isEnraged.OnValueChanged -= OnEnragedValueChanged;
            _phase.OnValueChanged -= OnPhaseValueChanged;
            _openLeg.OnValueChanged -= OnOpenLegValueChanged;
        }

        /// <summary>
        /// 대기실에서 고른 보스 번호가 이 씬을 쓰는 보스면 그 번호, 아니면 -1(씬에 넣어 둔 설정을 쓴다).
        /// </summary>
        private int FindRosterIndex(int selected)
        {
            BossData data = _roster != null ? _roster.Get(selected) : null;
            if (data == null || data.SceneName != gameObject.scene.name)
            {
                return -1;
            }

            return selected;
        }

        private void ResolveData(int rosterIndex)
        {
            BossData data = _roster != null ? _roster.Get(rosterIndex) : null;
            if (data != null)
            {
                _data = data;
            }

            DataResolved?.Invoke(_data);
        }

        private DifficultyData FindDifficulty(GameDifficulty difficulty)
        {
            for (int i = 0; i < _difficulties.Length; i++)
            {
                if (_difficulties[i] != null && _difficulties[i].Difficulty == difficulty)
                {
                    return _difficulties[i];
                }
            }

            return _difficulties.Length > 0 ? _difficulties[0] : null;
        }

        /// <summary>
        /// 부위·상태(그로기)·내 성장을 반영한 실제 데미지. 표시용 예측과 실제 적용이 같은 식을 쓴다.
        /// 약점(배율 1보다 큰 부위)은 성장 "약점 데미지"만큼, 그로기 중에는 "그로기 데미지"만큼 더 들어간다.
        /// </summary>
        public int CalculateDamage(int baseDamage, BossHitbox hitbox, PlayerStats stats)
        {
            float multiplier = 1f;
            if (hitbox != null)
            {
                multiplier *= hitbox.DamageMultiplier;
                if (hitbox.DamageMultiplier > 1f)
                {
                    multiplier *= 1f + stats.WeakpointBonus;
                }
            }

            if (State == BossState.Groggy)
            {
                multiplier *= _combatData.GroggyDamageMultiplier * (1f + stats.GroggyDamageBonus);
            }

            return Mathf.Max(1, Mathf.RoundToInt(baseDamage * multiplier));
        }

        /// <summary>
        /// 타격 요청. 내 화면에서 계산한 데미지를 호스트에 보낸다.
        /// </summary>
        public void RequestHit(int damage)
        {
            if (!IsSpawned)
            {
                return;
            }

            HitRpc(damage);
        }

        [Rpc(SendTo.Server)]
        private void HitRpc(int damage)
        {
            ApplyHit(damage);
        }

        /// <summary>
        /// 실제로 체력을 깎는다. 호스트에서만 실행된다. 타격마다 그로기 수치도 조금 쌓인다.
        /// </summary>
        private void ApplyHit(int damage)
        {
            if (IsDead || damage <= 0)
            {
                return;
            }

            _totalHits.Value = _totalHits.Value + 1;
            if (IsHerdMode && State == BossState.Normal)
            {
                HerdHits++;
            }

            _hp.Value = Mathf.Clamp(_hp.Value - damage, 0, MaxHp);
            // 타격 그로기는 인원 보정을 하지 않는다. 여럿이 하면 연타로 조금 더 빨리 차는 협동 어드밴티지(2026-12-14 사용자 결정).
            AddGroggy(_combatData.HitGroggy);

            if (_hp.Value <= 0)
            {
                SetState(BossState.Dead);
                return;
            }

            DifficultyData difficulty = Difficulty;
            if (!_isEnraged.Value && difficulty != null && _hp.Value <= MaxHp * difficulty.EnrageHpRatio)
            {
                _isEnraged.Value = true;
            }

            if (_phase.Value == 1 && _data.FlightPhaseHpRatio > 0f && _hp.Value <= MaxHp * _data.FlightPhaseHpRatio)
            {
                _phase.Value = 2;
            }
        }

        private void OnHpValueChanged(int prev, int next)
        {
            ApplyHp(next, false);
        }

        private void OnTotalHitsValueChanged(int prev, int next)
        {
            ApplyTotalHits(next);
        }

        private void ApplyHp(int hp, bool isForced)
        {
            if (Hp == hp && !isForced)
            {
                return;
            }

            int prev = Hp;
            Hp = hp;
            HpChanged?.Invoke(prev, hp);
        }

        private void ApplyTotalHits(int totalHits)
        {
            if (TotalHits == totalHits)
            {
                return;
            }

            int prev = TotalHits;
            TotalHits = totalHits;
            TotalHitsChanged?.Invoke(prev, totalHits);
        }

        #endregion

        #region State

        /// <summary>상태가 바뀔 때만 발생한다(이전, 다음). 모든 컴퓨터에서 발생한다.</summary>
        public event Action<BossState, BossState> StateChanged;

        private readonly NetworkVariable<BossState> _state = new NetworkVariable<BossState>();

        [ShowInInspector, ReadOnly, LabelText("현재 상태")]
        public BossState State { get; private set; }

        /// <summary>
        /// 패턴·그로기 처리가 상태를 바꿀 때 쓴다. 호스트에서만 효과가 있고, 죽은 뒤에는 바뀌지 않는다.
        /// </summary>
        public void SetState(BossState next)
        {
            if (!IsServer || _state.Value == next || _state.Value == BossState.Dead)
            {
                return;
            }

            _state.Value = next;
        }

        private void OnStateValueChanged(BossState prev, BossState next)
        {
            ApplyState(next);
        }

        private void ApplyState(BossState next)
        {
            if (State == next)
            {
                return;
            }

            BossState prev = State;
            State = next;
            StateChanged?.Invoke(prev, next);
        }

        #endregion

        #region Groggy

        /// <summary>그로기 수치가 바뀔 때 발생한다(이전, 다음). 모든 컴퓨터에서 발생한다.</summary>
        public event Action<float, float> GroggyChanged;

        private readonly NetworkVariable<float> _groggy = new NetworkVariable<float>();

        private float _lastParryTime;

        [ShowInInspector, ReadOnly, LabelText("그로기 수치")]
        public float Groggy { get; private set; }

        /// <summary>그로기 최대치(난이도 × 인원 보정).</summary>
        public float GroggyMax
        {
            get
            {
                DifficultyData difficulty = Difficulty;
                float max = difficulty != null ? difficulty.GroggyMax : 400f;
                return Mathf.Max(1f, max * _combatData.GetGroggyMaxScale(PlayerCount));
            }
        }

        /// <summary>최대치가 찼는지. 호스트의 패턴이 보고 그로기를 시작한다.</summary>
        public bool IsGroggyFull => _groggy.Value >= GroggyMax;

        /// <summary>
        /// 패링 성공 1번. 쌓이는 양 = 기본(100) × 그 사람의 그로기 배율 × 인원 배율. 호스트에서만.
        /// </summary>
        public void AddParryGroggy(float gainMultiplier)
        {
            if (!IsServer)
            {
                return;
            }

            _lastParryTime = Time.time;
            float gain = _combatData.ParryGroggy * Mathf.Max(0f, gainMultiplier) * _combatData.GetGroggyGainScale(PlayerCount);
            AddGroggy(gain);
        }

        /// <summary>
        /// 패링 실패 1번. 1인 기준 최대치 × 난이도 비율 × 인원별 쌓이는 양 배율만큼 깎는다(캐주얼 10%·하드 30%).
        /// 성공과 같은 인원 배율을 써서, 몇 명이든 "이 성공률을 넘으면 오른다"가 1명일 때와 같다(2026-12-14).
        /// 비율이 1 이상(코리안)이면 인원과 상관없이 0으로 초기화한다. 호스트에서만.
        /// </summary>
        public void ApplyParryFail()
        {
            DifficultyData difficulty = Difficulty;
            if (!IsServer || difficulty == null || difficulty.ParryFailPenaltyRatio <= 0f)
            {
                return;
            }

            if (difficulty.ParryFailPenaltyRatio >= 1f)
            {
                AddGroggy(-GroggyMax);
                return;
            }

            float penalty = difficulty.ParryFailPenaltyRatio * difficulty.GroggyMax * _combatData.GetGroggyGainScale(PlayerCount);
            AddGroggy(-penalty);
        }

        /// <summary>그로기가 끝나면 0으로 돌린다. 호스트에서만.</summary>
        public void ResetGroggy()
        {
            if (!IsServer)
            {
                return;
            }

            _groggy.Value = 0f;
            _lastParryTime = Time.time;
        }

        private void AddGroggy(float amount)
        {
            // 그로기 중·죽은 뒤에는 쌓지 않는다(끝나면 0으로 돌아간다).
            if (!IsServer || State == BossState.Groggy || IsDead)
            {
                return;
            }

            _groggy.Value = Mathf.Clamp(_groggy.Value + amount, 0f, GroggyMax);
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || State == BossState.Groggy || IsDead || _groggy.Value <= 0f)
            {
                return;
            }

            if (Time.time < _lastParryTime + _combatData.GroggyDecayDelay)
            {
                return;
            }

            DifficultyData difficulty = Difficulty;
            float decay = difficulty != null ? difficulty.GroggyDecayPerSecond : 15f;
            decay *= _combatData.GetGroggyDecayScale(PlayerCount);
            _groggy.Value = Mathf.Max(0f, _groggy.Value - decay * Time.deltaTime);
        }

        private void OnGroggyValueChanged(float prev, float next)
        {
            ApplyGroggy(next, false);
        }

        private void ApplyGroggy(float value, bool isForced)
        {
            if (Mathf.Approximately(Groggy, value) && !isForced)
            {
                return;
            }

            float prev = Groggy;
            Groggy = value;
            GroggyChanged?.Invoke(prev, value);
        }

        #endregion

        #region Enrage

        /// <summary>발악 상태가 바뀔 때만 발생한다(이전, 다음). 모든 컴퓨터에서 발생한다.</summary>
        public event Action<bool, bool> EnragedChanged;

        private readonly NetworkVariable<bool> _isEnraged = new NetworkVariable<bool>();

        [ShowInInspector, ReadOnly, LabelText("발악")]
        public bool IsEnraged { get; private set; }

        private void OnEnragedValueChanged(bool prev, bool next)
        {
            ApplyEnraged(next);
        }

        private void ApplyEnraged(bool next)
        {
            if (IsEnraged == next)
            {
                return;
            }

            bool prev = IsEnraged;
            IsEnraged = next;
            EnragedChanged?.Invoke(prev, next);
        }

        #endregion

        #region Phase

        /// <summary>페이즈가 바뀔 때만 발생한다(이전, 다음). 모든 컴퓨터에서 발생한다. 1부터.</summary>
        public event Action<int, int> PhaseChanged;

        private readonly NetworkVariable<int> _phase = new NetworkVariable<int>(1);

        [ShowInInspector, ReadOnly, LabelText("페이즈")]
        public int Phase { get; private set; } = 1;

        private void OnPhaseValueChanged(int prev, int next)
        {
            ApplyPhase(next);
        }

        private void ApplyPhase(int next)
        {
            if (Phase == next)
            {
                return;
            }

            int prev = Phase;
            Phase = next;
            PhaseChanged?.Invoke(prev, next);
        }

        #endregion

        #region Herd

        /// <summary>열린(보호막 없는) 다리가 바뀔 때만 발생한다(이전, 다음). 모든 컴퓨터에서 발생한다.</summary>
        public event Action<int, int> OpenLegChanged;

        private readonly NetworkVariable<int> _openLeg = new NetworkVariable<int>();

        /// <summary>약점 몰이 모드인지(2026-12-15 실험, BossData).</summary>
        public bool IsHerdMode => _data != null && _data.HerdMode;

        [ShowInInspector, ReadOnly, LabelText("열린 다리")]
        public int OpenLeg { get; private set; } = -1;

        /// <summary>열린 다리를 연 뒤 팀이 때린 횟수(호스트만 센다).</summary>
        [ShowInInspector, ReadOnly, LabelText("열린 다리 타수 (호스트)")]
        public int HerdHits { get; private set; }

        /// <summary>팀 타수가 차서 열린 다리를 들 때인지(호스트).</summary>
        public bool IsHerdLiftReady => IsHerdMode && HerdHits >= _data.GetHerdHitsToLift(PlayerCount);

        /// <summary>
        /// 이 부위가 보호막에 막히는지. 약점 몰이 모드에서는 열린 다리만 맞는다. 그로기 중에는 어디든 맞는다.
        /// </summary>
        public bool IsShielded(BossHitbox hitbox)
        {
            if (!IsHerdMode || State == BossState.Groggy)
            {
                return false;
            }

            return hitbox == null || hitbox.LegIndex != OpenLeg;
        }

        /// <summary>보호막을 다른 다리로 옮긴다(호스트만). 지금 열린 다리는 고르지 않는다.</summary>
        public void MoveOpenLeg(int legCount)
        {
            if (!IsServer || legCount <= 0)
            {
                return;
            }

            int next = 0;
            if (legCount > 1)
            {
                next = UnityEngine.Random.Range(0, legCount - 1);
                if (next >= _openLeg.Value)
                {
                    next++;
                }
            }

            _openLeg.Value = next;
            HerdHits = 0;
        }

        private void OnOpenLegValueChanged(int prev, int next)
        {
            ApplyOpenLeg(next, false);
        }

        private void ApplyOpenLeg(int next, bool isForced)
        {
            if (OpenLeg == next && !isForced)
            {
                return;
            }

            int prev = OpenLeg;
            OpenLeg = next;
            OpenLegChanged?.Invoke(prev, next);
        }

        #endregion

        #region DebugTest

        [Button("2페이즈로 (테스트, 호스트)"), BoxGroup("테스트")]
        private void DebugPhaseTwo()
        {
            if (!Application.isPlaying || !IsServer)
            {
                return;
            }

            _hp.Value = Mathf.Min(_hp.Value, Mathf.FloorToInt(MaxHp * Mathf.Max(0.01f, _data.FlightPhaseHpRatio)));
            _phase.Value = 2;
        }

        [Button("체력 10%만 남기기 (테스트, 호스트)"), BoxGroup("테스트")]
        private void DebugSetLowHp()
        {
            if (!Application.isPlaying || !IsServer)
            {
                return;
            }

            _hp.Value = Mathf.CeilToInt(MaxHp * 0.1f);
            _isEnraged.Value = true;
        }

        [Button("그로기 수치 채우기 (테스트, 호스트)"), BoxGroup("테스트")]
        private void DebugFillGroggy()
        {
            if (!Application.isPlaying || !IsServer)
            {
                return;
            }

            _lastParryTime = Time.time;
            _groggy.Value = GroggyMax;
        }

        #endregion
    }
}
