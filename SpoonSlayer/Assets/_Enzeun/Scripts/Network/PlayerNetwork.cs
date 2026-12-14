using System.Collections.Generic;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 플레이어 네트워크 창구. 호스트 권한 구조지만 내 몸에 관한 것은 내 컴퓨터가 정한다(CLAUDE.md 멀티플레이 규칙).
    /// - 이동: NetworkTransform(주인 권한)이 위치·좌우 회전을 보낸다.
    /// - 체력·다운: 주인이 NetworkVariable에 쓰고, 다른 사람은 받아서 보여 준다.
    /// - 날아가기: 주인이 시작 위치·속도를 보내면 다른 사람 화면에서도 같은 궤적으로 래그돌이 날아간다. 골반 위치만 가끔 맞춘다.
    /// - 부활 타격: 동료 화면에서 내 래그돌을 때리면 나(주인)에게 알려 준다.
    /// 다른 사람의 플레이어는 입력·카메라·1인칭 손을 끄고, 대신 몸(임시 캡슐)을 보인다.
    /// </summary>
    public class PlayerNetwork : NetworkBehaviour
    {
        #region Ownership

        [BoxGroup("참조"), SerializeField, Required, LabelText("전투 창구")]
        private PlayerCombatant _combatant;

        [BoxGroup("참조"), SerializeField, Required, LabelText("입력 (프리팹에서 꺼 둠)")]
        private PlayerInputReader _input;

        [BoxGroup("참조"), SerializeField, Required, LabelText("이동 충돌체")]
        private CharacterController _controller;

        [BoxGroup("참조"), SerializeField, LabelText("내 것일 때만 켤 동작")]
        private Behaviour[] _localOnlyBehaviours;

        [BoxGroup("참조"), SerializeField, LabelText("내 것일 때만 보일 오브젝트 (1인칭 카메라·손)")]
        private GameObject[] _localOnlyObjects;

        [BoxGroup("참조"), SerializeField, Required, LabelText("다른 사람에게 보일 몸")]
        private GameObject _remoteBody;

        public override void OnNetworkSpawn()
        {
            _combatant.MarkOwnership(IsOwner);
            _combatant.Ragdoll.FlungChanged += OnFlungChanged;

            if (IsOwner)
            {
                SetupLocal();
            }
            else
            {
                SetupRemote();
            }
        }

        public override void OnNetworkDespawn()
        {
            _combatant.Ragdoll.FlungChanged -= OnFlungChanged;
            _combatant.Health.HpChanged -= OnLocalHpChanged;
            _combatant.Health.DownChanged -= OnLocalDownChanged;
            _combatant.Attack.HitCountChanged -= OnLocalHitCountChanged;
            _combatant.FlungCountChanged -= OnLocalFlungCountChanged;
            _hp.OnValueChanged -= OnRemoteHealthChanged;
            _isDown.OnValueChanged -= OnRemoteDownChanged;
            _maxHp.OnValueChanged -= OnRemoteMaxHpChanged;
        }

        private void SetupLocal()
        {
            _remoteBody.SetActive(false);
            _input.enabled = true;

            FixedString64Bytes displayName = default;
            displayName.CopyFromTruncated(BuildLocalName());
            _displayName.Value = displayName;

            // 최대 체력은 모두 같다(2026-12-15: 버티는 횟수는 난이도와 "한 대 더 버티기"가 피해량으로 정한다). 남에게도 최대치를 알린다.
            PlayerStats stats = _combatant.Growth.Stats;
            _combatant.Health.SetMaxHp(_combatant.Health.BaseMaxHp, true);
            _maxHp.Value = _combatant.Health.MaxHp;
            _groggyDurationBonus.Value = stats.GroggyDurationBonus;

            _hp.Value = _combatant.Health.Hp;
            _isDown.Value = _combatant.Health.IsDown;
            _combatant.Health.HpChanged += OnLocalHpChanged;
            _combatant.Health.DownChanged += OnLocalDownChanged;

            _hitCount.Value = _combatant.Attack.HitCount;
            _flungCount.Value = _combatant.FlungCount;
            _combatant.Attack.HitCountChanged += OnLocalHitCountChanged;
            _combatant.FlungCountChanged += OnLocalFlungCountChanged;
        }

        private void SetupRemote()
        {
            // 입력은 프리팹에서 꺼져 있다. 켰다 끄면 OnDisable이 내 커서 잠금을 풀어 버리므로 건드리지 않는다.
            _controller.enabled = false;
            for (int i = 0; i < _localOnlyBehaviours.Length; i++)
            {
                if (_localOnlyBehaviours[i] != null)
                {
                    _localOnlyBehaviours[i].enabled = false;
                }
            }

            for (int i = 0; i < _localOnlyObjects.Length; i++)
            {
                if (_localOnlyObjects[i] != null)
                {
                    _localOnlyObjects[i].SetActive(false);
                }
            }

            _remoteBody.SetActive(!_combatant.Ragdoll.IsFlung);
            _hp.OnValueChanged += OnRemoteHealthChanged;
            _isDown.OnValueChanged += OnRemoteDownChanged;
            _maxHp.OnValueChanged += OnRemoteMaxHpChanged;
            _combatant.Health.SetMaxHp(_maxHp.Value, false);
            _combatant.Health.ApplyRemoteState(_hp.Value, _isDown.Value);
        }

        #endregion

        #region Name

        private readonly NetworkVariable<FixedString64Bytes> _displayName = new NetworkVariable<FixedString64Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>화면에 보일 이름(Steam 닉네임 또는 "P번호"). 주인이 정해 보낸다.</summary>
        public string DisplayName => _displayName.Value.ToString();

        private string BuildLocalName()
        {
            if (NetworkSession.Instance != null)
            {
                return NetworkSession.Instance.GetLocalPlayerName(OwnerClientId);
            }

            return "P" + (OwnerClientId + 1);
        }

        /// <summary>
        /// 클라이언트 ID로 플레이어 이름을 찾는다. 이미 나간 사람이면 "P번호".
        /// </summary>
        public static string FindDisplayName(ulong clientId)
        {
            IReadOnlyList<PlayerCombatant> players = PlayerCombatant.All;
            for (int i = 0; i < players.Count; i++)
            {
                PlayerNetwork network = players[i].Network;
                if (network != null && network.IsSpawned && network.OwnerClientId == clientId)
                {
                    return network.DisplayName;
                }
            }

            return "P" + (clientId + 1);
        }

        #endregion

        #region Health

        private readonly NetworkVariable<int> _hp = new NetworkVariable<int>(
            100, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private readonly NetworkVariable<bool> _isDown = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private readonly NetworkVariable<int> _maxHp = new NetworkVariable<int>(
            100, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private readonly NetworkVariable<float> _groggyDurationBonus = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>이 사람의 "그로기 지속" 성장(초). 보스가 파티 중 가장 큰 값을 쓴다.</summary>
        public float GroggyDurationBonus => _groggyDurationBonus.Value;

        private void OnRemoteMaxHpChanged(int prev, int next)
        {
            _combatant.Health.SetMaxHp(next, false);
        }

        private void OnLocalHpChanged(int prev, int next)
        {
            _hp.Value = next;
        }

        private void OnLocalDownChanged(bool prev, bool next)
        {
            _isDown.Value = next;
        }

        private void OnRemoteHealthChanged(int prev, int next)
        {
            _combatant.Health.ApplyRemoteState(next, _isDown.Value);
        }

        private void OnRemoteDownChanged(bool prev, bool next)
        {
            _combatant.Health.ApplyRemoteState(_hp.Value, next);
        }

        #endregion

        #region Stats

        // 결과 화면 "오늘의 범인"용 개인 기록. 주인이 세고, 모두가 같은 숫자를 본다.
        private readonly NetworkVariable<int> _hitCount = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private readonly NetworkVariable<int> _flungCount = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private readonly NetworkVariable<int> _blamedCount = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>숟가락으로 보스를 때린 횟수.</summary>
        public int HitCount => _hitCount.Value;

        /// <summary>날아간 횟수(발 구르기 실패·볼링).</summary>
        public int FlungCount => _flungCount.Value;

        /// <summary>그로기 실패의 범인으로 지목된 횟수.</summary>
        public int BlamedCount => _blamedCount.Value;

        /// <summary>
        /// 범인으로 지목됐다. 범인 알림은 모두에게 가지만, 숫자는 주인만 올린다.
        /// </summary>
        public void IncreaseBlamedCount()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            _blamedCount.Value = _blamedCount.Value + 1;
        }

        private void OnLocalHitCountChanged(int prev, int next)
        {
            _hitCount.Value = next;
        }

        private void OnLocalFlungCountChanged(int prev, int next)
        {
            _flungCount.Value = next;
        }

        #endregion

        #region RemoteHit

        [BoxGroup("남의 타격 소리"), SerializeField, LabelText("타격 소리 피드백 (Feel, 3D)")]
        private MMF_Player _remoteHitFeedbacks;

        /// <summary>
        /// 내가 보스를 맞혔다. 다른 사람 화면에서 맞은 자리에 3D 타격 소리를 낸다.
        /// 소리만이라 잃어도 되므로 Unreliable로 보낸다(최대 초당 타수 상한만큼).
        /// </summary>
        public void SendHitSound(Vector3 hitPoint)
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            HitSoundRpc(hitPoint);
        }

        [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable)]
        private void HitSoundRpc(Vector3 hitPoint)
        {
            if (_remoteHitFeedbacks == null)
            {
                return;
            }

            _remoteHitFeedbacks.PlayFeedbacks(hitPoint);
        }

        #endregion

        #region Fling

        [BoxGroup("날아가기 동기화"), SerializeField, LabelText("골반 위치 보내는 간격(초)"), MinValue(0.05f)]
        private float _pelvisSendInterval = 0.2f;

        [BoxGroup("날아가기 동기화"), SerializeField, LabelText("이만큼 벌어지면 맞춤(m)"), MinValue(0f)]
        private float _pelvisSnapDistance = 2f;

        private float _nextPelvisSendTime;

        private void Update()
        {
            if (!IsSpawned || !IsOwner || !_combatant.Ragdoll.IsFlung)
            {
                return;
            }

            RagdollBody body = _combatant.Ragdoll.CurrentBody;
            if (body == null || Time.time < _nextPelvisSendTime)
            {
                return;
            }

            _nextPelvisSendTime = Time.time + _pelvisSendInterval;
            PelvisRpc(body.Pelvis.position);
        }

        private void OnFlungChanged(bool prev, bool next)
        {
            if (!IsOwner)
            {
                // 다른 사람의 플레이어: 래그돌이 떠 있는 동안 캡슐 몸을 숨긴다.
                _remoteBody.SetActive(!next);
                return;
            }

            if (next)
            {
                _nextPelvisSendTime = Time.time + _pelvisSendInterval;
                FlingRpc(_combatant.Ragdoll.LastFlingStart, _combatant.Ragdoll.LastFlingVelocity);
            }
            else
            {
                RecoverRpc();
            }
        }

        [Rpc(SendTo.NotOwner)]
        private void FlingRpc(Vector3 start, Vector3 velocity)
        {
            _combatant.Ragdoll.FlingRemote(_combatant, start, velocity);
        }

        [Rpc(SendTo.NotOwner, Delivery = RpcDelivery.Unreliable)]
        private void PelvisRpc(Vector3 pelvisPosition)
        {
            _combatant.Ragdoll.CorrectRemotePelvis(pelvisPosition, _pelvisSnapDistance);
        }

        [Rpc(SendTo.NotOwner)]
        private void RecoverRpc()
        {
            _combatant.Ragdoll.RecoverRemote();
        }

        #endregion

        #region Revive

        /// <summary>
        /// 내 화면에서 쓰러진 동료(이 플레이어)의 래그돌을 때렸다. 주인에게 알린다.
        /// </summary>
        /// <param name="hitReduction">때린 사람의 "숟가락 심폐소생" 성장(줄여 주는 필요 타수).</param>
        public void RequestReviveHit(Vector3 hitDirection, int hitReduction)
        {
            // 때린 내 화면에서는 바로 튀게 하고(내 타격 연출은 로컬 즉시), 다른 사람에게는 알린다.
            _combatant.Ragdoll.BounceFromRevive(hitDirection);
            ReviveBounceRpc(hitDirection);
            ReviveHitRpc(hitReduction);
        }

        [Rpc(SendTo.NotMe)]
        private void ReviveBounceRpc(Vector3 hitDirection)
        {
            _combatant.Ragdoll.BounceFromRevive(hitDirection);
        }

        [Rpc(SendTo.Owner)]
        private void ReviveHitRpc(int hitReduction)
        {
            _combatant.ReceiveReviveHit(hitReduction);
        }

        #endregion
    }
}
