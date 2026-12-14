using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 레드 드래곤 몸(임시 프리미티브). GDD: 최종 보스, 2페이즈 비행·브레스, 비늘이 떨어진 가슴이 약점.
    /// 2026-12-12 구현 판단(작업메모 2026-12-12):
    /// - 1페이즈: 앞발 내려찍기(패링, 바위 거인과 같은 규칙), 꼬리 휩쓸기(점프로 피함), 브레스(노린 자리, 도망).
    /// - 2페이즈(체력 비율 이하): 날아올라 때릴 수 없다. 급강하(패링하면 그로기 크게)로 내려와 잠깐 땅에 머문 뒤 다시 난다.
    ///   그로기가 차면 땅으로 추락해 가슴(약점)이 손 높이로 내려온다.
    /// - 코리안만: 하늘 높이 올라가 맵 전체 불바다. 엄폐물(BossCover) 뒤에 숨어야 산다.
    /// 모든 동작은 서버가 정한 시각에 맞춰 각자 트윈으로 재생한다(같은 시각·같은 목표라 모두 같은 자리에 있다).
    /// 애니메이션 모델로 바꿀 때: 이 클래스의 트윈 자리에 Animator 재생을 넣고, 충돌 시각에 클립 충돌 프레임이 오게 재생 시작을 당긴다.
    /// </summary>
    public class DragonBody : BossBody
    {
        #region Parts

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [BoxGroup("참조"), SerializeField, Required, LabelText("몸 (움직이는 기준점)")]
        [Tooltip("날기·급강하·추락은 이 오브젝트를 옮긴다. 히트박스는 모두 이 아래에 둔다.")]
        private Transform _body;

        [BoxGroup("참조"), SerializeField, LabelText("앞발 (내려찍기)")]
        private BossLeg[] _frontLegs;

        [BoxGroup("참조"), SerializeField, Required, LabelText("꼬리 기준점 (Y축 회전)")]
        private Transform _tail;

        [BoxGroup("참조"), SerializeField, Required, LabelText("꼬리 끝 (빛 전조 자리)")]
        private Transform _tailTip;

        [BoxGroup("참조"), SerializeField, Required, LabelText("목 기준점 (X축 회전)")]
        private Transform _neck;

        [BoxGroup("참조"), SerializeField, Required, LabelText("입 (빛 전조 자리)")]
        private Transform _mouth;

        [BoxGroup("참조"), SerializeField, LabelText("날개 기준점 (Z축 회전, 왼·오)")]
        private Transform[] _wings;

        [BoxGroup("참조"), SerializeField, Required, LabelText("불꽃 (구체, 콜라이더 없이)")]
        private Transform _fire;

        [BoxGroup("동작 (임시)"), SerializeField, LabelText("나는 높이(m)"), MinValue(0f)]
        private float _flyHeight = 16f;

        [BoxGroup("동작 (임시)"), SerializeField, LabelText("불바다 높이(m)"), MinValue(0f)]
        private float _wipeHeight = 26f;

        [BoxGroup("동작 (임시)"), SerializeField, LabelText("날아오르는 시간(초)"), MinValue(0.1f)]
        private float _takeOffDuration = 2f;

        [BoxGroup("동작 (임시)"), SerializeField, LabelText("앞발 드는 높이(m)"), MinValue(0f)]
        private float _legRaiseHeight = 5f;

        [BoxGroup("동작 (임시)"), SerializeField, LabelText("꼬리 당기는 각도(도)")]
        private float _tailWindUpAngle = 70f;

        [BoxGroup("동작 (임시)"), SerializeField, LabelText("꼬리 휘두르는 각도(도)")]
        private float _tailSwingAngle = -150f;

        [BoxGroup("동작 (임시)"), SerializeField, LabelText("그로기 때 몸이 내려가는 깊이(m)"), MinValue(0f)]
        [Tooltip("가슴(약점)이 손 높이로 내려오게 맞춘다.")]
        private float _kneelDepth = 3.5f;

        [BoxGroup("동작 (임시)"), SerializeField, LabelText("그로기 때 숙이는 각도(도)")]
        private float _kneelPitch = 18f;

        [BoxGroup("동작 (임시)"), SerializeField, LabelText("날갯짓 각도(도)"), MinValue(0f)]
        private float _flapAngle = 35f;

        [BoxGroup("동작 (임시)"), SerializeField, LabelText("날갯짓 주기(초)"), MinValue(0.1f)]
        private float _flapPeriod = 0.9f;

        private Vector3 _bodyBasePosition;
        private Quaternion _bodyBaseRotation;
        private Vector3[] _legBasePositions;
        private Quaternion _tailBaseRotation;
        private Quaternion _neckBaseRotation;
        private Quaternion[] _wingBaseRotations;
        private Vector3 _fireBaseScale;
        private int _activeLeg;
        private Tween _bodyTween;
        private Tween _limbTween;
        private Sequence _flapTween;
        private Tween _fireTween;
        private CancellationTokenSource _takeOffCts;
        private bool _isGroundHold;

        /// <summary>지금 날고 있는지(2페이즈에서 땅에 내려와 있지 않음).</summary>
        [ShowInInspector, ReadOnly, LabelText("나는 중")]
        public bool IsFlying { get; private set; }

        public override int StrikePointCount => _frontLegs.Length;

        private void Awake()
        {
            _bodyBasePosition = _body.localPosition;
            _bodyBaseRotation = _body.localRotation;
            _legBasePositions = new Vector3[_frontLegs.Length];
            for (int i = 0; i < _frontLegs.Length; i++)
            {
                _legBasePositions[i] = _frontLegs[i].Leg.localPosition;
            }

            _tailBaseRotation = _tail.localRotation;
            _neckBaseRotation = _neck.localRotation;
            _wingBaseRotations = new Quaternion[_wings.Length];
            for (int i = 0; i < _wings.Length; i++)
            {
                _wingBaseRotations[i] = _wings[i].localRotation;
            }

            _fireBaseScale = _fire.localScale;
            _fire.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            CancelTakeOff();
        }

        #endregion

        #region Strike

        public override byte PickStrikePoint(BossAttackPattern pattern)
        {
            return (byte)Random.Range(0, Mathf.Max(1, _frontLegs.Length));
        }

        public override Vector3 GetImpactPoint(BossStrike strike)
        {
            switch (strike.Pattern)
            {
                case BossAttackPattern.Sweep:
                case BossAttackPattern.Wipe:
                    return GroundUnder(_body.position);
                case BossAttackPattern.Breath:
                case BossAttackPattern.Dive:
                    return strike.TargetPosition;
                default:
                    return _frontLegs[ClampLeg(strike.PointIndex)].ImpactPoint.position;
            }
        }

        public override Transform GetFlashAnchor(BossStrike strike)
        {
            switch (strike.Pattern)
            {
                case BossAttackPattern.Sweep:
                    return _tailTip;
                case BossAttackPattern.Breath:
                case BossAttackPattern.Wipe:
                    return _mouth;
                default:
                    return _frontLegs[ClampLeg(strike.PointIndex)].Leg;
            }
        }

        public override void PrepareStrike(BossStrike strike)
        {
            _activeLeg = ClampLeg(strike.PointIndex);
        }

        public override UniTask RaiseAsync(BossStrike strike, float duration, CancellationToken ct)
        {
            switch (strike.Pattern)
            {
                case BossAttackPattern.Sweep:
                    return PlayLimb(_tail.DOLocalRotateQuaternion(_tailBaseRotation * Quaternion.Euler(0f, _tailWindUpAngle, 0f), duration).SetEase(Ease.OutQuad), ct);
                case BossAttackPattern.Breath:
                {
                    // 목표를 바라보며 고개를 든다. 날고 있으면 그 자리에서 맴돈다.
                    FaceTowards(strike.TargetPosition, duration);
                    return PlayLimb(_neck.DOLocalRotateQuaternion(_neckBaseRotation * Quaternion.Euler(-25f, 0f, 0f), duration).SetEase(Ease.OutQuad), ct);
                }
                case BossAttackPattern.Dive:
                {
                    // 목표 바로 위 하늘로 날아간다.
                    CancelTakeOff();
                    SetFlying(true);
                    FaceTowards(strike.TargetPosition, duration * 0.5f);
                    Vector3 above = _body.parent.InverseTransformPoint(strike.TargetPosition) + Vector3.up * (_bodyBasePosition.y + _flyHeight);
                    return PlayBody(_body.DOLocalMove(above, duration).SetEase(Ease.InOutSine), ct);
                }
                case BossAttackPattern.Wipe:
                {
                    CancelTakeOff();
                    SetFlying(true);
                    Vector3 high = _bodyBasePosition + Vector3.up * _wipeHeight;
                    return PlayBody(_body.DOLocalMove(high, duration).SetEase(Ease.InOutSine), ct);
                }
                default:
                    return MoveLegAsync(_legRaiseHeight, duration, Ease.OutQuad, ct);
            }
        }

        public override async UniTask FeintAsync(BossStrike strike, float duration, CancellationToken ct)
        {
            await MoveLegAsync(_legRaiseHeight * 0.4f, duration * 0.45f, Ease.InQuad, ct);
            await MoveLegAsync(_legRaiseHeight, duration * 0.55f, Ease.OutQuad, ct);
        }

        public override async UniTask SlamAsync(BossStrike strike, float duration, CancellationToken ct)
        {
            switch (strike.Pattern)
            {
                case BossAttackPattern.Sweep:
                {
                    await PlayLimb(_tail.DOLocalRotateQuaternion(_tailBaseRotation * Quaternion.Euler(0f, _tailSwingAngle, 0f), duration).SetEase(Ease.InQuad), ct);
                    _limbTween = _tail.DOLocalRotateQuaternion(_tailBaseRotation, 0.8f).SetEase(Ease.InOutSine).SetLink(gameObject);
                    return;
                }
                case BossAttackPattern.Breath:
                {
                    await PlayLimb(_neck.DOLocalRotateQuaternion(_neckBaseRotation * Quaternion.Euler(20f, 0f, 0f), duration).SetEase(Ease.InQuad), ct);
                    PlayFire(strike.TargetPosition, strike.Radius);
                    _limbTween = _neck.DOLocalRotateQuaternion(_neckBaseRotation, 0.8f).SetEase(Ease.InOutSine).SetLink(gameObject);
                    return;
                }
                case BossAttackPattern.Dive:
                {
                    Vector3 landed = _body.parent.InverseTransformPoint(strike.TargetPosition) + Vector3.up * _bodyBasePosition.y;
                    await PlayBody(_body.DOLocalMove(landed, duration).SetEase(Ease.InQuad), ct);
                    SetFlying(false);
                    ScheduleTakeOff(_boss.Data.DiveLandedDuration);
                    return;
                }
                case BossAttackPattern.Wipe:
                {
                    PlayFire(GroundUnder(_body.position), 60f);
                    await UniTask.Delay(System.TimeSpan.FromSeconds(duration), cancellationToken: ct);

                    // 불바다 뒤에는 원래 나는 높이로 돌아온다.
                    PlayBody(_body.DOLocalMove(_bodyBasePosition + Vector3.up * _flyHeight, 1.5f).SetEase(Ease.InOutSine), ct).Forget();
                    return;
                }
                default:
                    await MoveLegAsync(0f, duration, Ease.InQuad, ct);
                    return;
            }
        }

        public override void ResetPose()
        {
            KillLimb();
            for (int i = 0; i < _frontLegs.Length; i++)
            {
                _frontLegs[i].Leg.localPosition = _legBasePositions[i];
            }

            _tail.localRotation = _tailBaseRotation;
            _neck.localRotation = _neckBaseRotation;
        }

        private int ClampLeg(int index)
        {
            return Mathf.Clamp(index, 0, _frontLegs.Length - 1);
        }

        private UniTask MoveLegAsync(float height, float duration, Ease ease, CancellationToken ct)
        {
            Transform leg = _frontLegs[_activeLeg].Leg;
            return PlayLimb(leg.DOLocalMove(_legBasePositions[_activeLeg] + Vector3.up * height, Mathf.Max(0.02f, duration)).SetEase(ease), ct);
        }

        /// <summary>몸을 목표 쪽으로 돌린다(Y축만). 머리는 몸의 앞(+Z)이다.</summary>
        private void FaceTowards(Vector3 worldTarget, float duration)
        {
            Vector3 flat = Vector3.ProjectOnPlane(worldTarget - _body.position, Vector3.up);
            if (flat.sqrMagnitude < 0.01f)
            {
                return;
            }

            Quaternion world = Quaternion.LookRotation(flat.normalized, Vector3.up);
            Quaternion local = Quaternion.Inverse(_body.parent.rotation) * world;
            _body.DOLocalRotateQuaternion(local, Mathf.Max(0.05f, duration)).SetEase(Ease.InOutSine).SetLink(gameObject);
        }

        private Vector3 GroundUnder(Vector3 position)
        {
            return new Vector3(position.x, _boss.transform.position.y, position.z);
        }

        private void PlayFire(Vector3 center, float radius)
        {
            if (_fireTween != null && _fireTween.IsActive())
            {
                _fireTween.Kill();
            }

            _fire.position = center;
            _fire.gameObject.SetActive(true);
            _fire.localScale = Vector3.zero;
            Vector3 size = Vector3.one * radius * 2f;
            _fireTween = DOTween.Sequence()
                .Append(_fire.DOScale(size, 0.15f).SetEase(Ease.OutQuad))
                .AppendInterval(0.35f)
                .Append(_fire.DOScale(Vector3.zero, 0.4f).SetEase(Ease.InQuad))
                .OnComplete(HideFire)
                .SetLink(gameObject);
        }

        private void HideFire()
        {
            _fire.gameObject.SetActive(false);
            _fire.localScale = _fireBaseScale;
        }

        private UniTask PlayLimb(Tween tween, CancellationToken ct)
        {
            KillLimb();
            _limbTween = tween.SetLink(gameObject);
            return _limbTween.ToUniTask(cancellationToken: ct);
        }

        private void KillLimb()
        {
            if (_limbTween != null && _limbTween.IsActive())
            {
                _limbTween.Kill();
            }
        }

        private UniTask PlayBody(Tween tween, CancellationToken ct)
        {
            if (_bodyTween != null && _bodyTween.IsActive())
            {
                _bodyTween.Kill();
            }

            _bodyTween = tween.SetLink(gameObject);
            return _bodyTween.ToUniTask(cancellationToken: ct);
        }

        #endregion

        #region Pose

        public override UniTask KneelAsync(CancellationToken ct)
        {
            // 그로기: 날고 있었으면 그 자리 땅으로 추락한다. 가슴이 손 높이로 내려온다.
            CancelTakeOff();
            SetFlying(false);
            ResetPose();
            Vector3 position = _body.localPosition;
            Vector3 target = new Vector3(position.x, _bodyBasePosition.y - _kneelDepth, position.z);
            Quaternion rotation = Quaternion.Euler(0f, _body.localEulerAngles.y, 0f) * Quaternion.Euler(_kneelPitch, 0f, 0f);
            float duration = _boss.Data.KneelDuration * (IsHigh() ? 2f : 1f);
            Sequence sequence = DOTween.Sequence()
                .Join(_body.DOLocalMove(target, duration).SetEase(Ease.InQuad))
                .Join(_body.DOLocalRotateQuaternion(rotation, duration).SetEase(Ease.InQuad));
            return PlayBody(sequence, ct);
        }

        public override async UniTask StandUpAsync(CancellationToken ct)
        {
            Vector3 position = _body.localPosition;
            Vector3 target = new Vector3(position.x, _bodyBasePosition.y, position.z);
            Quaternion rotation = Quaternion.Euler(0f, _body.localEulerAngles.y, 0f);
            float duration = _boss.Data.KneelDuration * 1.5f;
            Sequence sequence = DOTween.Sequence()
                .Join(_body.DOLocalMove(target, duration).SetEase(Ease.OutQuad))
                .Join(_body.DOLocalRotateQuaternion(rotation, duration).SetEase(Ease.OutQuad));
            await PlayBody(sequence, ct);
            if (_boss.Phase >= 2 && !_boss.IsDead)
            {
                ScheduleTakeOff(0.5f);
            }
        }

        public override UniTask FallAsync(CancellationToken ct)
        {
            CancelTakeOff();
            SetFlying(false);
            ResetPose();
            Vector3 position = _body.localPosition;
            Vector3 target = new Vector3(position.x, _bodyBasePosition.y - _kneelDepth, position.z);
            Quaternion rotation = Quaternion.Euler(0f, _body.localEulerAngles.y, 0f) * Quaternion.Euler(10f, 0f, 75f);
            Sequence sequence = DOTween.Sequence()
                .Join(_body.DOLocalMove(target, 2.5f).SetEase(Ease.InCubic))
                .Join(_body.DOLocalRotateQuaternion(rotation, 2.5f).SetEase(Ease.InCubic));
            return PlayBody(sequence, ct);
        }

        /// <summary>
        /// 2페이즈 착지(2026-12-15): 붙잡으면 그 자리 땅으로 내려와 이륙하지 않는다. 놓으면 바로 날아오른다.
        /// </summary>
        public override void SetGroundHold(bool isHolding)
        {
            if (_isGroundHold == isHolding)
            {
                return;
            }

            _isGroundHold = isHolding;
            if (!isHolding)
            {
                if (_boss.Phase >= 2 && !_boss.IsDead && _boss.State != BossState.Groggy)
                {
                    ScheduleTakeOff(0f);
                }

                return;
            }

            CancelTakeOff();
            if (!IsFlying || _boss.State == BossState.Groggy)
            {
                return;
            }

            SetFlying(false);
            Vector3 position = _body.localPosition;
            Vector3 target = new Vector3(position.x, _bodyBasePosition.y, position.z);
            PlayBody(_body.DOLocalMove(target, _takeOffDuration).SetEase(Ease.InOutSine), destroyCancellationToken).SuppressCancellationThrow().Forget();
        }

        public override void OnPhaseChanged(int prev, int next)
        {
            if (next >= 2 && !_boss.IsDead && _boss.State != BossState.Groggy)
            {
                ScheduleTakeOff(0f);
            }
        }

        private bool IsHigh()
        {
            return _body.localPosition.y > _bodyBasePosition.y + 2f;
        }

        /// <summary><paramref name="delay"/>초 뒤 지금 자리에서 나는 높이로 올라간다. 공격·그로기가 시작되면 취소된다.</summary>
        private void ScheduleTakeOff(float delay)
        {
            CancelTakeOff();
            _takeOffCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            TakeOffAsync(delay, _takeOffCts.Token).Forget();
        }

        private async UniTaskVoid TakeOffAsync(float delay, CancellationToken ct)
        {
            if (delay > 0f)
            {
                await UniTask.Delay(System.TimeSpan.FromSeconds(delay), cancellationToken: ct).SuppressCancellationThrow();
            }

            if (ct.IsCancellationRequested || _boss.IsDead || _boss.State == BossState.Groggy || _isGroundHold)
            {
                return;
            }

            SetFlying(true);
            Vector3 position = _body.localPosition;
            Vector3 target = new Vector3(position.x, _bodyBasePosition.y + _flyHeight, position.z);
            await PlayBody(_body.DOLocalMove(target, _takeOffDuration).SetEase(Ease.InOutSine), ct).SuppressCancellationThrow();
        }

        private void CancelTakeOff()
        {
            if (_takeOffCts == null)
            {
                return;
            }

            _takeOffCts.Cancel();
            _takeOffCts.Dispose();
            _takeOffCts = null;
        }

        private void SetFlying(bool isFlying)
        {
            if (IsFlying == isFlying)
            {
                return;
            }

            IsFlying = isFlying;
            if (_flapTween != null && _flapTween.IsActive())
            {
                _flapTween.Kill();
            }

            for (int i = 0; i < _wings.Length; i++)
            {
                _wings[i].localRotation = _wingBaseRotations[i];
            }

            if (!isFlying || _wings.Length == 0)
            {
                return;
            }

            // 날갯짓: 왼쪽·오른쪽 날개를 반대 방향으로 위아래로 흔든다.
            _flapTween = DOTween.Sequence().SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
            for (int i = 0; i < _wings.Length; i++)
            {
                float sign = i % 2 == 0 ? 1f : -1f;
                Quaternion up = _wingBaseRotations[i] * Quaternion.Euler(0f, 0f, _flapAngle * sign);
                _flapTween.Join(_wings[i].DOLocalRotateQuaternion(up, _flapPeriod * 0.5f).SetEase(Ease.InOutSine));
            }
        }

        #endregion
    }
}
