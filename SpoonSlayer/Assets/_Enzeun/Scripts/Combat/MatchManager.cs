using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using MoreMountains.Feedbacks;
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
    /// - 다시 하기는 호스트만 누를 수 있고, 모두의 숟가락 강화를 맞춘 뒤 씬을 다시 불러온다.
    /// </summary>
    public class MatchManager : NetworkBehaviour
    {
        #region Match

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [BoxGroup("참조"), SerializeField, Required, LabelText("보스 자세")]
        private BossVisual _bossVisual;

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

            _bossVisual.FallAsync(destroyCancellationToken).Forget();
            FinishAsync(MatchState.Victory, destroyCancellationToken).Forget();
        }

        private async UniTaskVoid FinishAsync(MatchState result, CancellationToken ct)
        {
            // 슬로우 중에도 같은 시간 뒤에 뜨도록 실제 시간으로 기다린다.
            await UniTask.Delay(TimeSpan.FromSeconds(_resultDelay), DelayType.Realtime, cancellationToken: ct);
            SetPlayerInputEnabled(false);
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

            NetworkManager.OnClientConnectedCallback += OnClientConnected;
            foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
            {
                SpawnPlayer(clientId);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= OnClientConnected;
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

        #region Restart

        [BoxGroup("다시 하기"), SerializeField, LabelText("씬 다시 불러오기까지(실제 초)"), MinValue(0f)]
        [Tooltip("모두가 숟가락 강화 메시지를 받은 뒤 씬을 불러오도록 잠깐 기다린다.")]
        private float _restartDelay = 0.3f;

        /// <summary>다시 하기를 누를 수 있는지. 호스트만 된다.</summary>
        public bool CanRestart => IsServer;

        /// <summary>
        /// 같은 씬을 다시 불러 새 판을 시작한다(호스트만). 숟가락 재질은 <see cref="SpoonProgress"/>로 이어진다.
        /// </summary>
        /// <param name="isUpgrade">모두 숟가락을 한 단계 올리고 시작할지.</param>
        public void Restart(bool isUpgrade)
        {
            if (!IsServer)
            {
                return;
            }

            RestartRpc(isUpgrade);
            LoadSceneAsync(destroyCancellationToken).Forget();
        }

        [Rpc(SendTo.Everyone)]
        private void RestartRpc(bool isUpgrade)
        {
            Time.timeScale = 1f;

            PlayerCombatant local = PlayerCombatant.Local;
            if (local == null)
            {
                return;
            }

            PlayerSpoon spoon = local.Spoon;
            Enzeun.SO.SpoonMaterial next = spoon.Material;
            if (isUpgrade)
            {
                Enzeun.SO.SpoonMaterial upgraded = spoon.Data.GetNextMaterial(spoon.Material);
                if (upgraded != Enzeun.SO.SpoonMaterial.None)
                {
                    next = upgraded;
                }
            }

            SpoonProgress.Carry(next);
        }

        private async UniTaskVoid LoadSceneAsync(CancellationToken ct)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(_restartDelay), DelayType.Realtime, cancellationToken: ct);
            NetworkManager.SceneManager.LoadScene(SceneManager.GetActiveScene().name, LoadSceneMode.Single);
        }

        #endregion
    }
}
