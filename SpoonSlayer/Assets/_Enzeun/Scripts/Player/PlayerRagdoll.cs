using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Enzeun.SO;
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

        [BoxGroup("참조"), SerializeField, LabelText("숨길 1인칭 오브젝트")]
        private GameObject[] _hideWhileFlung;

        [BoxGroup("참조"), SerializeField, LabelText("땅 찾기 레이어")]
        private LayerMask _groundMask = 1;

        [BoxGroup("카메라 (임시)"), SerializeField, LabelText("래그돌 뒤 거리(m)"), MinValue(0f)]
        private float _cameraBackDistance = 7f;

        [BoxGroup("카메라 (임시)"), SerializeField, LabelText("래그돌 위 높이(m)"), MinValue(0f)]
        private float _cameraHeight = 3f;

        /// <summary>날아가는 중인지가 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<bool, bool> FlungChanged;

        [ShowInInspector, ReadOnly, LabelText("날아가는 중")]
        public bool IsFlung { get; private set; }

        /// <summary>지금 떠 있는 래그돌. 없으면 null.</summary>
        public RagdollBody CurrentBody { get; private set; }

        private CharacterController _controller;
        private Vector3 _spawnPosition;
        private CancellationTokenSource _flingCts;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _spawnPosition = transform.position;
            SetRagdollCameraActive(false);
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

            CurrentBody = Instantiate(_ragdollPrefab, transform.position + Vector3.up * 0.9f, transform.rotation);
            CurrentBody.Launch(owner, velocity);

            SetControlEnabled(false);
            AimRagdollCamera(velocity);
            SetFlung(true);

            CancelFling();
            _flingCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            RecoverAsync(_flingCts.Token).Forget();
        }

        private async UniTaskVoid RecoverAsync(CancellationToken ct)
        {
            float startTime = Time.time;
            await UniTask.Delay(TimeSpan.FromSeconds(_data.RagdollMinDuration), cancellationToken: ct);

            // 멈추거나 최대 시간이 지나면 일어난다.
            // 람다: 이번 날아가기의 시작 시각(startTime)을 캡처해야 해서 쓴다.
            await UniTask.WaitUntil(() => IsSettled() || Time.time - startTime >= _data.RagdollMaxDuration, cancellationToken: ct);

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

            if (_ragdollCamera.TryGetComponent(out CinemachineFollow follow))
            {
                follow.FollowOffset = offset;
            }

            _ragdollCamera.Follow = CurrentBody.Pelvis.transform;
            _ragdollCamera.LookAt = CurrentBody.Pelvis.transform;
            _ragdollCamera.transform.position = CurrentBody.Pelvis.position + offset;
            SetRagdollCameraActive(true);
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
