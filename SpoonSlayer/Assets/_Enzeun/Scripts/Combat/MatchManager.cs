using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using MoreMountains.Feedbacks;
using Enzeun.SO;
using Sirenix.OdinInspector;
using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 판 결과. 0번은 런타임 상태 규칙에 따라 Normal(진행 중).
    /// </summary>
    public enum MatchState
    {
        Normal = 0,
        Victory = 1,
        Defeat = 2,
    }

    /// <summary>
    /// 한 판의 흐름: 진행 → 처치(슬로우·클로즈업) → 결과, 또는 전원 다운 → 실패.
    /// GDD 원문 규칙:
    /// - 마지막 한 방은 슬로우와 클로즈업. 결과 화면에 팀 전체 숟가락질 횟수와 개인 기록.
    /// - 전원이 다운되면 실패(제안). 혼자일 때 자동 부활(PlayerData)이 켜져 있으면 실패하지 않는다.
    /// 멀티플레이:
    /// - 호스트가 접속한 사람마다 플레이어를 만든다(씬을 다시 불러도 다시 만든다).
    /// - 승패는 동기화된 보스 상태·플레이어 다운으로 각자 화면에서 판단한다(같은 값을 보므로 결과가 같다).
    /// - 판이 끝나면 호스트가 대기실로 돌아간다. 보상은 각자 자기 컴퓨터에서 받아 저장한다(개인 기록).
    /// </summary>
    public class MatchManager : NetworkBehaviour
    {
        #region Match

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스 몸")]
        private BossBody _bossBody;

        [BoxGroup("처치 연출"), SerializeField, Required, LabelText("클로즈업 카메라")]
        private CinemachineCamera _closeUpCamera;

        [BoxGroup("처치 연출"), SerializeField, LabelText("처치 피드백 (Feel, 슬로우 등)")]
        private MMF_Player _bossDeathFeedbacks;

        [BoxGroup("처치 연출"), SerializeField, LabelText("결과 화면까지(실제 초) (임시)"), MinValue(0f)]
        private float _resultDelay = 3.5f;

        /// <summary>판 상태가 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<MatchState, MatchState> StateChanged;

        [ShowInInspector, ReadOnly, LabelText("판 상태")]
        public MatchState State { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("걸린 시간(초)")]
        public float ElapsedTime { get; private set; }

        /// <summary>처치 연출이 시작됐는지. 결과 화면이 뜨기 전에도 true다.</summary>
        public bool IsEnding { get; private set; }

        public BossController Boss => _boss;

        private void Awake()
        {
            State = MatchState.Normal;
            _closeUpCamera.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            _boss.StateChanged += OnBossStateChanged;
        }

        private void OnDisable()
        {
            _boss.StateChanged -= OnBossStateChanged;
        }

        private void Update()
        {
            if (IsEnding || !IsSpawned)
            {
                return;
            }

            ElapsedTime += Time.deltaTime;
            if (AreAllPlayersDown())
            {
                IsEnding = true;
                FinishAsync(MatchState.Defeat, destroyCancellationToken).Forget();
            }
        }

        private void OnBossStateChanged(BossState prev, BossState next)
        {
            if (next != BossState.Dead || IsEnding)
            {
                return;
            }

            IsEnding = true;
            _closeUpCamera.gameObject.SetActive(true);
            if (_bossDeathFeedbacks != null)
            {
                _bossDeathFeedbacks.PlayFeedbacks();
            }

            _bossBody.FallAsync(destroyCancellationToken).Forget();
            FinishAsync(MatchState.Victory, destroyCancellationToken).Forget();
        }

        private async UniTaskVoid FinishAsync(MatchState result, CancellationToken ct)
        {
            // 슬로우 중에도 같은 시간 뒤에 뜨도록 실제 시간으로 기다린다.
            await UniTask.Delay(TimeSpan.FromSeconds(_resultDelay), DelayType.Realtime, cancellationToken: ct);
            SetPlayerInputEnabled(false);
            GrantReward(result);
            SetState(result);
        }

        private static bool AreAllPlayersDown()
        {
            var players = PlayerCombatant.All;
            if (players.Count == 0)
            {
                return false;
            }

            // 혼자일 때는 자동 부활로 일어나므로 패배로 보지 않는다.
            if (players.Count == 1 && players[0].UsesSoloAutoRevive)
            {
                return false;
            }

            for (int i = 0; i < players.Count; i++)
            {
                if (!players[i].Health.IsDown)
                {
                    return false;
                }
            }

            return true;
        }

        private static void SetPlayerInputEnabled(bool isEnabled)
        {
            // 입력을 끄면 PlayerInputReader가 커서도 풀어 준다(결과 화면 버튼용).
            // 내 플레이어의 입력만 건드린다. 다른 사람 것은 처음부터 꺼져 있다.
            PlayerCombatant local = PlayerCombatant.Local;
            if (local == null)
            {
                return;
            }

            PlayerInputReader reader = local.GetComponent<PlayerInputReader>();
            if (reader != null)
            {
                reader.enabled = isEnabled;
            }
        }

        private void SetState(MatchState next)
        {
            if (State == next)
            {
                return;
            }

            MatchState prev = State;
            State = next;
            StateChanged?.Invoke(prev, next);
        }

        #endregion

        #region Spawn

        [BoxGroup("플레이어 생성"), SerializeField, Required, LabelText("플레이어 프리팹")]
        private NetworkObject _playerPrefab;

        [BoxGroup("플레이어 생성"), SerializeField, Required, LabelText("시작 위치들")]
        private Transform[] _spawnPoints;

        private int _spawnCount;

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            // 플레이어는 모두가 이 씬을 다 불러온 뒤에 만든다. 대기실에서 넘어올 때 클라이언트가 아직 불러오는 중에 만들면
            // 그 생성 메시지를 놓쳐 클라이언트 화면이 멈춘다(2026-12-14 Steam 친구 테스트 버그).
            NetworkManager.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= OnClientConnected;
                if (NetworkManager.SceneManager != null)
                {
                    NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
                }
            }
        }

        /// <summary>이 씬을 모두 불러왔을 때(호스트에서만). 불러오기를 끝낸 사람마다 플레이어를 만든다.</summary>
        private void OnLoadEventCompleted(string sceneName, LoadSceneMode loadSceneMode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
        {
            if (sceneName != gameObject.scene.name)
            {
                return;
            }

            foreach (ulong clientId in clientsCompleted)
            {
                SpawnPlayer(clientId);
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            SpawnPlayer(clientId);
        }

        private void SpawnPlayer(ulong clientId)
        {
            // 이전 씬에서 넘어온 플레이어가 남아 있으면 다시 만들지 않는다.
            if (NetworkManager.SpawnManager.GetPlayerNetworkObject(clientId) != null)
            {
                return;
            }

            Transform point = _spawnPoints[_spawnCount % _spawnPoints.Length];
            _spawnCount++;

            NetworkObject player = Instantiate(_playerPrefab, point.position, point.rotation);
            // 씬을 다시 불러오면 플레이어도 같이 지우고 새로 만든다(상태 초기화를 따로 짜지 않기 위해).
            player.SpawnAsPlayerObject(clientId, destroyWithScene: true);
        }

        #endregion

        #region Lobby

        /// <summary>대기실로 돌아가기를 누를 수 있는지. 호스트만 된다.</summary>
        public bool CanReturnToLobby => IsServer;

        /// <summary>
        /// 대기실로 돌아간다(호스트만). GDD(확정 2026-12-11): 판이 끝나면 대기실로 돌아가고, 다시 하기·강화는 대기실에서 한다.
        /// </summary>
        public void ReturnToLobby()
        {
            if (!IsServer || NetworkSession.Instance == null)
            {
                return;
            }

            ReturnToLobbyRpc();
            NetworkSession.Instance.LoadLobbyScene();
        }

        [Rpc(SendTo.Everyone)]
        private void ReturnToLobbyRpc()
        {
            // 처치 슬로우가 남아 있지 않게 되돌린다.
            Time.timeScale = 1f;
        }

        #endregion

        #region Reward

        /// <summary>이번 판에 받은 보상(숟가락 조각). 결과 화면이 보여 준다.</summary>
        public int LastReward { get; private set; }

        /// <summary>이번 판에서 이 보스를 처음 깼는지(새 Tier·다음 보스 해금).</summary>
        public bool IsFirstClear { get; private set; }

        /// <summary>
        /// 각자 자기 컴퓨터에서 보상을 받는다(개인 기록). GDD(확정 2026-12-11):
        /// - 이긴 판: 보스 처치 보상. 이미 깬 보스도 줄지 않는다.
        /// - 진 판: 보스 체력을 깎은 비율만큼.
        /// - 중간에 나간 판은 보상이 없다(이 함수까지 오지 않는다).
        /// 난이도 보상 배율은 GDD 미결정이라 임시값(DifficultyData).
        /// </summary>
        private void GrantReward(MatchState result)
        {
            BossData data = _boss.Data;
            float multiplier = _boss.Difficulty != null ? _boss.Difficulty.RewardMultiplier : 1f;
            float ratio = 1f;
            if (result != MatchState.Victory)
            {
                ratio = 1f - (float)_boss.Hp / _boss.MaxHp;
            }

            LastReward = Mathf.FloorToInt(data.ClearReward * multiplier * Mathf.Clamp01(ratio));
            // 실험용 보스는 처음 깸 기록·다음 보스 선택에 넣지 않는다(2026-12-15).
            IsFirstClear = result == MatchState.Victory && !data.IsTestBoss && PlayerProgress.MarkBossCleared(data.BossId);
            PlayerProgress.AddCurrency(LastReward);

            // 깨고 대기실로 돌아가면 다음 보스가 기본으로 선택돼 있다(GDD 확정). 목록 끝이면 대기실이 마지막 보스로 자른다.
            if (IsServer && result == MatchState.Victory && !data.IsTestBoss)
            {
                RoomSettings.SetSelectedBoss(RoomSettings.SelectedBossIndex + 1);
            }

#if UNITY_EDITOR
            Debug.Log($"[MatchManager] : 보상 {LastReward}, 처음 깸 {IsFirstClear}, 보유 {PlayerProgress.Currency}");
#endif
        }

        #endregion
    }
}
