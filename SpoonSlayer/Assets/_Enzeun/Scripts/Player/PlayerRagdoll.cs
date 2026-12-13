using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Enzeun.SO;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using Unity.Cinemachine;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 패링 실패로 날아가기. GDD 원문 규칙:
    /// - 실패하면 래그돌로 멀리 날아간다. 날아가는 거리와 모습이 과장될수록 좋다.
    /// - 날아간 플레이어는 다시 달려온다.
    /// 날아가는 동안 1인칭 조작을 끄고, 래그돌 몸을 따라가는 카메라로 넘어간다(Cinemachine 블렌드).
    /// 다운 상태면 부활할 때까지 래그돌로 누워 있는다.
    /// </summary>
    public class PlayerRagdoll : MonoBehaviour
    {
        #region Ragdoll

        /// <summary>래그돌 카메라가 켜졌을 때 우선순위. 1인칭(10)보다 높아야 한다.</summary>
        private const int RagdollCameraPriority = 20;

        [BoxGroup("참조"), SerializeField, Required, LabelText("플레이어 수치")]
        private PlayerData _data;

        [BoxGroup("참조"), SerializeField, Required, LabelText("래그돌 프리팹")]
        private RagdollBody _ragdollPrefab;

        [BoxGroup("참조"), SerializeField, Required, LabelText("래그돌 카메라")]
        private CinemachineCamera _ragdollCamera;

        [BoxGroup("참조"), SerializeField, Required, LabelText("체력")]
        private PlayerHealth _health;

        [BoxGroup("참조"), SerializeField, Required, LabelText("끌 동작들")]
        private Behaviour[] _disableWhileFlung;

        [BoxGroup("참조"), SerializeField, Required, LabelText("입력")]
        private PlayerInputReader _input;

        [BoxGroup("참조"), SerializeField, LabelText("숨길 1인칭 오브젝트")]
        private GameObject[] _hideWhileFlung;

        [BoxGroup("참조"), SerializeField, LabelText("땅 찾기 레이어")]
        private LayerMask _groundMask = 1;

        [BoxGroup("피드백 (Feel)"), SerializeField, LabelText("날아갈 때 (비명 등, 모두에게)")]
        private MMF_Player _flingFeedbacks;

        [BoxGroup("피드백 (Feel)"), SerializeField, LabelText("부활 타격으로 튈 때 (모두에게)")]
        private MMF_Player _reviveBounceFeedbacks;

        [BoxGroup("카메라 (임시)"), SerializeField, LabelText("래그돌 뒤 거리(m)"), MinValue(0f)]
        private float _cameraBackDistance = 7f;

        [BoxGroup("카메라 (임시)"), SerializeField, LabelText("래그돌 위 높이(m)"), MinValue(0f)]
        private float _cameraHeight = 3f;

        [BoxGroup("카메라 (임시)"), SerializeField, LabelText("시야 회전 최소 각도(도)"), Range(-89f, 89f)]
        [Tooltip("날아가는 동안 마우스로 래그돌 주위를 돌려 볼 수 있다. 음수면 아래에서 올려다볼 수 있다.")]
        private float _orbitMinPitch = -10f;

        [BoxGroup("카메라 (임시)"), SerializeField, LabelText("시야 회전 최대 각도(도)"), Range(-89f, 89f)]
        private float _orbitMaxPitch = 80f;

        /// <summary>날아가는 중인지가 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<bool, bool> FlungChanged;

        [ShowInInspector, ReadOnly, LabelText("날아가는 중")]
        public bool IsFlung { get; private set; }

        /// <summary>지금 떠 있는 래그돌. 없으면 null.</summary>
        public RagdollBody CurrentBody { get; private set; }

        /// <summary>마지막으로 날아간 시작 위치. 다른 사람 화면에 같은 곳에서 날리기 위해 보낸다.</summary>
        public Vector3 LastFlingStart { get; private set; }

        /// <summary>마지막으로 날아간 초기 속도. 다른 사람 화면에 같은 궤적으로 날리기 위해 보낸다.</summary>
        public Vector3 LastFlingVelocity { get; private set; }

        private CharacterController _controller;
        private Vector3 _spawnPosition;
        private CancellationTokenSource _flingCts;
        private CinemachineFollow _ragdollFollow;
        private float _orbitYaw;
        private float _orbitPitch;
        private float _orbitDistance;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _spawnPosition = transform.position;
            _ragdollCamera.TryGetComponent(out _ragdollFollow);
            SetRagdollCameraActive(false);
        }

        private void Update()
        {
            if (IsFlung)
            {
                OrbitRagdollCamera();
            }
        }

        private void OnDestroy()
        {
            CancelFling();
        }

        /// <summary>
        /// 래그돌로 날린다. 이미 날아가는 중이면 무시한다.
        /// </summary>
        public void Fling(PlayerCombatant owner, Vector3 velocity)
        {
            if (IsFlung)
            {
                return;
            }

            LastFlingStart = transform.position;
            LastFlingVelocity = velocity;
            CurrentBody = Instantiate(_ragdollPrefab, transform.position + Vector3.up * 0.9f, transform.rotation);
            CurrentBody.Launch(owner, velocity);
            PlayFeedbacks(_flingFeedbacks, CurrentBody.Pelvis.position);

            SetControlEnabled(false);
            AimRagdollCamera(velocity);
            SetFlung(true);

            // 성장 "빨리 일어나기": 일어나는 최대 시간을 줄인다(내 플레이어만 여기로 온다).
            _recoverTimeMultiplier = owner != null && owner.Growth != null ? owner.Growth.Stats.RecoverTimeMultiplier : 1f;

            CancelFling();
            _flingCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            RecoverAsync(_flingCts.Token).Forget();
        }

        private float _recoverTimeMultiplier = 1f;

        /// <summary>
        /// 다른 사람의 플레이어: 주인이 보낸 시작 위치·속도로 래그돌만 날린다. 카메라·조작·일어나기는 건드리지 않는다.
        /// </summary>
        public void FlingRemote(PlayerCombatant owner, Vector3 start, Vector3 velocity)
        {
            if (IsFlung)
            {
                return;
            }

            LastFlingStart = start;
            LastFlingVelocity = velocity;
            CurrentBody = Instantiate(_ragdollPrefab, start + Vector3.up * 0.9f, transform.rotation);
            CurrentBody.Launch(owner, velocity);
            PlayFeedbacks(_flingFeedbacks, CurrentBody.Pelvis.position);
            SetFlung(true);
        }

        /// <summary>
        /// 다른 사람의 플레이어: 주인 화면의 골반 위치와 많이 벌어졌으면 래그돌 전체를 옮겨 맞춘다.
        /// 팔다리는 각자 계산한다(GDD 동기화 원칙).
        /// </summary>
        public void CorrectRemotePelvis(Vector3 pelvisPosition, float snapDistance)
        {
            if (CurrentBody == null)
            {
                return;
            }

            Vector3 offset = pelvisPosition - CurrentBody.Pelvis.position;
            if (offset.sqrMagnitude < snapDistance * snapDistance)
            {
                return;
            }

            CurrentBody.Shift(offset);
        }

        /// <summary>
        /// 다른 사람의 플레이어: 주인이 일어났다고 알려 오면 래그돌을 지운다.
        /// </summary>
        public void RecoverRemote()
        {
            if (CurrentBody != null)
            {
                Destroy(CurrentBody.gameObject);
                CurrentBody = null;
            }

            SetFlung(false);
        }

        /// <summary>
        /// 쓰러진 래그돌이 부활 타격을 맞아 통통 튄다(GDD 제안: 과격한 부활). 래그돌이 없으면 무시한다.
        /// </summary>
        public void BounceFromRevive(Vector3 hitDirection)
        {
            if (CurrentBody == null)
            {
                return;
            }

            Vector3 push = Vector3.ProjectOnPlane(hitDirection, Vector3.up).normalized * _data.ReviveBouncePushSpeed;
            CurrentBody.Bounce(push, _data.ReviveBounceUpSpeed, _data.ReviveBounceSpin);
            PlayFeedbacks(_reviveBounceFeedbacks, CurrentBody.Pelvis.position);
        }

        private static void PlayFeedbacks(MMF_Player feedbacks, Vector3 position)
        {
            if (feedbacks != null)
            {
                feedbacks.PlayFeedbacks(position);
            }
        }

        private async UniTaskVoid RecoverAsync(CancellationToken ct)
        {
            float startTime = Time.time;
            await UniTask.Delay(TimeSpan.FromSeconds(_data.RagdollMinDuration), cancellationToken: ct);

            // 멈추거나 최대 시간이 지나면 일어난다.
            // 람다: 이번 날아가기의 시작 시각(startTime)을 캡처해야 해서 쓴다.
            float maxDuration = Mathf.Max(_data.RagdollMinDuration, _data.RagdollMaxDuration * _recoverTimeMultiplier);
            await UniTask.WaitUntil(() => IsSettled() || Time.time - startTime >= maxDuration, cancellationToken: ct);

            // 다운이면 부활할 때까지 누워 있는다.
            await UniTask.WaitUntil(IsNotDown, cancellationToken: ct);

            Recover();
        }

        private bool IsNotDown()
        {
            return !_health.IsDown;
        }

        private bool IsSettled()
        {
            if (CurrentBody == null)
            {
                return true;
            }

            return CurrentBody.Pelvis.linearVelocity.magnitude <= _data.RagdollSettleSpeed;
        }

        private void Recover()
        {
            Vector3 position = _spawnPosition;
            if (CurrentBody != null)
            {
                position = FindStandPosition(CurrentBody.Pelvis.position);
                Destroy(CurrentBody.gameObject);
                CurrentBody = null;
            }

            // CharacterController가 켜져 있으면 위치를 덮어쓰므로 잠깐 끄고 옮긴다.
            _controller.enabled = false;
            transform.position = position;
            _controller.enabled = true;

            SetControlEnabled(true);
            SetRagdollCameraActive(false);
            SetFlung(false);
        }

        private Vector3 FindStandPosition(Vector3 pelvisPosition)
        {
            if (pelvisPosition.y < _data.KillHeight)
            {
                return _spawnPosition;
            }

            Vector3 origin = pelvisPosition + Vector3.up * 2f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 50f, _groundMask, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }

            return _spawnPosition;
        }

        private void SetControlEnabled(bool isEnabled)
        {
            for (int i = 0; i < _disableWhileFlung.Length; i++)
            {
                if (_disableWhileFlung[i] != null)
                {
                    _disableWhileFlung[i].enabled = isEnabled;
                }
            }

            if (_hideWhileFlung == null)
            {
                return;
            }

            for (int i = 0; i < _hideWhileFlung.Length; i++)
            {
                if (_hideWhileFlung[i] != null)
                {
                    _hideWhileFlung[i].SetActive(isEnabled);
                }
            }
        }

        private void AimRagdollCamera(Vector3 velocity)
        {
            Vector3 flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (flat.sqrMagnitude < 0.01f)
            {
                flat = transform.forward;
            }

            // 날아가는 방향 옆·뒤에서 비춰서 "멀리 날아가는" 모습이 보이게 한다.
            Vector3 side = Vector3.Cross(Vector3.up, flat.normalized);
            Vector3 offset = (-flat.normalized + side * 0.8f).normalized * _cameraBackDistance + Vector3.up * _cameraHeight;

            // 처음 비추는 방향을 궤도 각도로 바꿔 두면, 이후 마우스 입력으로 그 자리에서부터 돌릴 수 있다.
            _orbitDistance = offset.magnitude;
            _orbitYaw = Quaternion.LookRotation(-offset).eulerAngles.y;
            _orbitPitch = Mathf.Clamp(Mathf.Asin(offset.y / _orbitDistance) * Mathf.Rad2Deg, _orbitMinPitch, _orbitMaxPitch);
            ApplyOrbitOffset();

            _ragdollCamera.Follow = CurrentBody.Pelvis.transform;
            _ragdollCamera.LookAt = CurrentBody.Pelvis.transform;
            _ragdollCamera.transform.position = CurrentBody.Pelvis.position + offset;
            SetRagdollCameraActive(true);
        }

        /// <summary>
        /// 날아가는 동안 마우스로 래그돌 주위를 돌려 본다. 1인칭 시점(PlayerLook)은 꺼져 있고 입력 의도만 읽는다.
        /// </summary>
        private void OrbitRagdollCamera()
        {
            Vector2 look = _input.Intent.Look * (_data.LookSensitivity * GameSettings.MouseSensitivity);
            if (look == Vector2.zero)
            {
                return;
            }

            _orbitYaw += look.x;
            // 마우스를 위로 올리면 위를 보도록 카메라는 아래로 내려간다.
            _orbitPitch = Mathf.Clamp(_orbitPitch - look.y, _orbitMinPitch, _orbitMaxPitch);
            ApplyOrbitOffset();
        }

        private void ApplyOrbitOffset()
        {
            if (_ragdollFollow == null)
            {
                return;
            }

            // pitch가 양수면 위에서 내려다본다. 오프셋은 "래그돌에서 카메라까지" 방향이다.
            _ragdollFollow.FollowOffset = Quaternion.Euler(_orbitPitch, _orbitYaw, 0f) * Vector3.back * _orbitDistance;
        }

        private void SetRagdollCameraActive(bool isActive)
        {
            _ragdollCamera.gameObject.SetActive(isActive);
            PrioritySettings priority = _ragdollCamera.Priority;
            priority.Value = RagdollCameraPriority;
            _ragdollCamera.Priority = priority;
        }

        private void SetFlung(bool isFlung)
        {
            if (IsFlung == isFlung)
            {
                return;
            }

            bool prev = IsFlung;
            IsFlung = isFlung;
            FlungChanged?.Invoke(prev, isFlung);
        }

        private void CancelFling()
        {
            if (_flingCts == null)
            {
                return;
            }

            _flingCts.Cancel();
            _flingCts.Dispose();
            _flingCts = null;
        }

        #endregion
    }
}
