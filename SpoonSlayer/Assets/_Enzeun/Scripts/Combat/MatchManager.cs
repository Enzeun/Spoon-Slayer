using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using Unity.Cinemachine;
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
    /// - 전원이 다운되면 실패(제안).
    /// </summary>
    public class MatchManager : MonoBehaviour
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
            if (IsEnding)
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
            var readers = FindObjectsByType<PlayerInputReader>(FindObjectsSortMode.None);
            for (int i = 0; i < readers.Length; i++)
            {
                readers[i].enabled = isEnabled;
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

        /// <summary>
        /// 같은 씬을 다시 불러 새 판을 시작한다. 숟가락 재질은 <see cref="SpoonProgress"/>로 이어진다.
        /// </summary>
        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        #endregion
    }
}
