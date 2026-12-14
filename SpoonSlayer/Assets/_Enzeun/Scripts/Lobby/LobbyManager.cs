using System;
using System.Collections.Generic;
using Enzeun.SO;
using Sirenix.OdinInspector;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 대기실에 있는 사람 한 명의 정보. 각자 자기 것을 호스트에 보내고, 호스트가 목록으로 모두에게 퍼뜨린다.
    /// </summary>
    public struct LobbyMember : INetworkSerializable, IEquatable<LobbyMember>
    {
        public ulong ClientId;
        public FixedString64Bytes Name;
        public int TotalUpgrades;
        public int ClearedBossCount;
        public byte Material;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref TotalUpgrades);
            serializer.SerializeValue(ref ClearedBossCount);
            serializer.SerializeValue(ref Material);
        }

        public bool Equals(LobbyMember other)
        {
            return ClientId == other.ClientId && Name.Equals(other.Name) && TotalUpgrades == other.TotalUpgrades
                && ClearedBossCount == other.ClearedBossCount && Material == other.Material;
        }
    }

    /// <summary>
    /// 대기실(보스 레이드 방). GDD "멀티플레이 > 대기실", "보스 해금과 선택"(확정 2026-12-11):
    /// - 게임 시작 전에 대기실에 모이고, 방장이 "시작"을 누르면 그때 모인 인원으로 판이 시작된다. 판 도중에는 들어올 수 없다.
    /// - 난이도는 방장이 방을 만들 때 정하고, 방이 있는 동안 바뀌지 않는다.
    /// - 대기실에서 각자 스킬 트리를 강화한다.
    /// - 방장이 해금된 보스 중 하나를 고른다. 레이드를 깨고 돌아오면 다음 보스가 기본으로 선택돼 있다.
    /// - 파티 전원이 해금한 보스만 시작할 수 있다. 한 명이라도 잠겨 있으면 누가 막고 있는지 보여 준다.
    /// - 판 도중에 누가 나가면 그 판은 끝나고 모두 대기실로 돌아온다(<see cref="NetworkSession"/>).
    /// </summary>
    public class LobbyManager : NetworkBehaviour
    {
        #region Lobby

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스 목록")]
        private BossRosterData _roster;

        [BoxGroup("참조"), SerializeField, Required, LabelText("숟가락 수치 (재질 계산)")]
        private SpoonData _spoonData;

        /// <summary>대기실 정보(사람 목록·난이도·고른 보스·중단 알림)가 바뀔 때 발생한다. 화면이 다시 그린다.</summary>
        public event Action Changed;

        private NetworkList<LobbyMember> _members;
        private readonly NetworkVariable<GameDifficulty> _difficulty = new NetworkVariable<GameDifficulty>(GameDifficulty.Casual);
        private readonly NetworkVariable<int> _selectedBoss = new NetworkVariable<int>();
        private readonly NetworkVariable<bool> _wasAborted = new NetworkVariable<bool>();

        public BossRosterData Roster => _roster;
        public GameDifficulty Difficulty => _difficulty.Value;
        public int SelectedBossIndex => _selectedBoss.Value;
        public bool WasMatchAborted => _wasAborted.Value;

        private void Awake()
        {
            // NetworkList는 생성자가 아니라 Awake에서 만들어야 한다(NGO 권장).
            _members = new NetworkList<LobbyMember>();
        }

        public override void OnNetworkSpawn()
        {
            _members.OnListChanged += OnMembersChanged;
            _difficulty.OnValueChanged += OnDifficultyChanged;
            _selectedBoss.OnValueChanged += OnSelectedBossChanged;
            _wasAborted.OnValueChanged += OnAbortedChanged;

            if (IsServer)
            {
                GameDifficulty difficulty = RoomSettings.Difficulty;
                if (difficulty == GameDifficulty.None)
                {
                    difficulty = GameDifficulty.Casual;
                    RoomSettings.SetDifficulty(difficulty);
                }

                _difficulty.Value = difficulty;
                _selectedBoss.Value = Mathf.Clamp(RoomSettings.SelectedBossIndex, 0, Mathf.Max(0, _roster.Count - 1));
                if (NetworkSession.Instance != null)
                {
                    _wasAborted.Value = NetworkSession.Instance.ConsumeMatchAborted();
                }

                NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
            }

            PlayerProgress.NodeLevelChanged += OnMyProgressChanged;
            PlayerProgress.BossCleared += OnMyBossCleared;
            SendMyInfo();
            Changed?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            _members.OnListChanged -= OnMembersChanged;
            _difficulty.OnValueChanged -= OnDifficultyChanged;
            _selectedBoss.OnValueChanged -= OnSelectedBossChanged;
            _wasAborted.OnValueChanged -= OnAbortedChanged;
            PlayerProgress.NodeLevelChanged -= OnMyProgressChanged;
            PlayerProgress.BossCleared -= OnMyBossCleared;
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
            }
        }

        public override void OnDestroy()
        {
            _members?.Dispose();
            base.OnDestroy();
        }

        /// <summary>지금 대기실에 있는 사람들(정보를 보낸 사람만).</summary>
        public List<LobbyMember> GetMembers()
        {
            var list = new List<LobbyMember>(_members.Count);
            foreach (LobbyMember member in _members)
            {
                list.Add(member);
            }

            return list;
        }

        private void OnMembersChanged(NetworkListEvent<LobbyMember> change)
        {
            Changed?.Invoke();
        }

        private void OnDifficultyChanged(GameDifficulty prev, GameDifficulty next)
        {
            Changed?.Invoke();
        }

        private void OnSelectedBossChanged(int prev, int next)
        {
            Changed?.Invoke();
        }

        private void OnAbortedChanged(bool prev, bool next)
        {
            Changed?.Invoke();
        }

        #endregion

        #region Members

        private void OnMyProgressChanged(string nodeId, int level)
        {
            SendMyInfo();
        }

        private void OnMyBossCleared(string bossId, int count)
        {
            SendMyInfo();
        }

        private void SendMyInfo()
        {
            if (!IsSpawned)
            {
                return;
            }

            string name = "P" + (NetworkManager.LocalClientId + 1);
            if (NetworkSession.Instance != null)
            {
                name = NetworkSession.Instance.GetLocalPlayerName(NetworkManager.LocalClientId);
            }

            var fixedName = new FixedString64Bytes();
            fixedName.CopyFromTruncated(name);
            int upgrades = PlayerProgress.TotalUpgrades;
            byte material = (byte)_spoonData.ResolveMaterial(upgrades, PlayerProgress.IsBossCleared(_spoonData.FinalBossId));
            ReportMemberRpc(fixedName, upgrades, PlayerProgress.ClearedBossCount, material);
        }

        [Rpc(SendTo.Server)]
        private void ReportMemberRpc(FixedString64Bytes name, int totalUpgrades, int clearedBossCount, byte material, RpcParams rpcParams = default)
        {
            var member = new LobbyMember
            {
                ClientId = rpcParams.Receive.SenderClientId,
                Name = name,
                TotalUpgrades = totalUpgrades,
                ClearedBossCount = clearedBossCount,
                Material = material
            };

            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i].ClientId == member.ClientId)
                {
                    _members[i] = member;
                    return;
                }
            }

            _members.Add(member);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            for (int i = _members.Count - 1; i >= 0; i--)
            {
                if (_members[i].ClientId == clientId)
                {
                    _members.RemoveAt(i);
                }
            }
        }

        #endregion

        #region Boss

        /// <summary>
        /// 이 보스를 해금한 사람인지. 보스는 순서대로 해금되므로 "처음 깬 보스 수 ≥ 보스 번호"면 열려 있다.
        /// </summary>
        public static bool IsBossUnlocked(LobbyMember member, int bossIndex)
        {
            return bossIndex <= member.ClearedBossCount;
        }

        /// <summary>실험용 보스인지(해금 없이 고를 수 있음, 2026-12-15 약점 몰이 실험).</summary>
        private bool IsTestBoss(int bossIndex)
        {
            BossData data = _roster.Get(bossIndex);
            return data != null && data.IsTestBoss;
        }

        /// <summary>방장이 고를 수 있는 보스인지(방장 기준 해금).</summary>
        public bool IsSelectableByHost(int bossIndex)
        {
            if (bossIndex < 0 || bossIndex >= _roster.Count)
            {
                return false;
            }

            foreach (LobbyMember member in _members)
            {
                if (member.ClientId == NetworkManager.ServerClientId)
                {
                    return IsBossUnlocked(member, bossIndex) || IsTestBoss(bossIndex);
                }
            }

            return bossIndex == 0;
        }

        /// <summary>
        /// 고른 보스를 아직 못 연 사람 이름들. 비어 있으면 모두 열었다.
        /// </summary>
        public List<string> GetLockedMemberNames()
        {
            var names = new List<string>();
            foreach (LobbyMember member in _members)
            {
                if (!IsBossUnlocked(member, _selectedBoss.Value) && !IsTestBoss(_selectedBoss.Value))
                {
                    names.Add(member.Name.ToString());
                }
            }

            return names;
        }

        /// <summary>
        /// 시작할 수 있는지: 접속한 모두의 정보가 도착했고, 전원이 고른 보스를 해금했다.
        /// </summary>
        public bool CanStart()
        {
            if (!IsSpawned || _roster.Get(_selectedBoss.Value) == null)
            {
                return false;
            }

            if (_members.Count < NetworkManager.ConnectedClientsIds.Count)
            {
                return false;
            }

            return GetLockedMemberNames().Count == 0;
        }

        /// <summary>보스를 고른다(방장만, 방장이 해금한 보스만).</summary>
        public void SelectBoss(int index)
        {
            if (!IsServer || !IsSelectableByHost(index))
            {
                return;
            }

            _selectedBoss.Value = index;
            RoomSettings.SetSelectedBoss(index);
        }

        /// <summary>레이드를 시작한다(방장만). 전원이 해금했을 때만 된다.</summary>
        public void StartRaid()
        {
            if (!IsServer || !CanStart() || NetworkSession.Instance == null)
            {
                return;
            }

            RoomSettings.SetSelectedBoss(_selectedBoss.Value);
            NetworkSession.Instance.LoadCombatScene(_roster.Get(_selectedBoss.Value));
        }

        #endregion
    }
}
