using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 첫 화면(프로토타입용 임시 로비). GDD "이번에 만들지 않는 것: Steam 로비"라서 버튼 몇 개로만 만든다.
    /// - 혼자 하기 / Steam 방 만들기 / 같은 PC 테스트(호스트·참가).
    /// - 친구가 보낸 Steam 초대를 수락하면 이 화면에서 자동으로 접속한다(<see cref="NetworkSession"/>).
    /// - 방을 만들기 전에 난이도를 고른다(GDD 확정 2026-12-11: 방장이 방을 만들 때 정한다). 마지막 선택은 기억한다.
    /// 문구는 모두 UI 테이블 키로 바꾼다.
    /// </summary>
    public class ConnectionMenuView : MonoBehaviour
    {
        #region Menu

        [BoxGroup("버튼"), SerializeField, Required, LabelText("혼자 하기")]
        private Button _soloButton;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("Steam 방 만들기")]
        private Button _steamHostButton;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("같은 PC 호스트 (테스트)")]
        private Button _localHostButton;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("같은 PC 참가 (테스트)")]
        private Button _localJoinButton;

        [BoxGroup("문구"), SerializeField, Required, LabelText("상태 문구")]
        private LocalizeStringEvent _status;

        [BoxGroup("난이도"), SerializeField, LabelText("난이도 버튼 (캐주얼·하드·코리안 순서)")]
        private Button[] _difficultyButtons;

        [BoxGroup("난이도"), SerializeField, LabelText("선택 표시 (버튼과 같은 순서)")]
        private GameObject[] _difficultySelectedMarks;

        private const string DifficultyPrefsKey = "room.difficulty";
        private GameDifficulty _difficulty = GameDifficulty.Casual;

        private NetworkSession _session;

        // 끊겨서 돌아왔으면 다음 접속을 누르기 전까지 "연결이 끊겼습니다"를 보인다.
        private SessionExitReason _exitReason;

        private void OnEnable()
        {
            _soloButton.onClick.AddListener(OnSoloClicked);
            _steamHostButton.onClick.AddListener(OnSteamHostClicked);
            _localHostButton.onClick.AddListener(OnLocalHostClicked);
            _localJoinButton.onClick.AddListener(OnLocalJoinClicked);
            for (int i = 0; i < _difficultyButtons.Length; i++)
            {
                _difficultyButtons[i].onClick.AddListener(OnDifficultyButtonClicked);
            }
        }

        private void OnDisable()
        {
            _soloButton.onClick.RemoveListener(OnSoloClicked);
            _steamHostButton.onClick.RemoveListener(OnSteamHostClicked);
            _localHostButton.onClick.RemoveListener(OnLocalHostClicked);
            _localJoinButton.onClick.RemoveListener(OnLocalJoinClicked);
            for (int i = 0; i < _difficultyButtons.Length; i++)
            {
                _difficultyButtons[i].onClick.RemoveListener(OnDifficultyButtonClicked);
            }

            if (_session != null)
            {
                _session.StateChanged -= OnSessionStateChanged;
                _session = null;
            }
        }

        private void Start()
        {
            // NetworkSession은 같은 씬의 NetworkManager 오브젝트에 있고 Awake에서 Instance가 정해진다.
            // Steam 초기화는 NetworkSession.Start에서 하므로 한 프레임 뒤의 값이 맞지만, 버튼 상태는 상태 이벤트로도 갱신된다.
            _session = NetworkSession.Instance;
            if (_session != null)
            {
                _session.StateChanged += OnSessionStateChanged;
            }

            _exitReason = NetworkSession.ConsumeExitReason();
            _difficulty = (GameDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(DifficultyPrefsKey, (int)GameDifficulty.Casual), 1, 3);
            RefreshDifficulty();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Refresh();
        }

        private void LateUpdate()
        {
            // Steam 준비 여부는 이벤트가 없어서 매 프레임 버튼 상태만 맞춘다(첫 화면에서만 돈다).
            if (_session != null)
            {
                _steamHostButton.interactable = _session.IsSteamReady && IsIdle();
            }
        }

        private void OnSessionStateChanged(SessionState prev, SessionState next)
        {
            if (next == SessionState.Connecting)
            {
                _exitReason = SessionExitReason.Normal;
            }

            Refresh();
        }

        private bool IsIdle()
        {
            return _session.State == SessionState.Normal || _session.State == SessionState.Failed;
        }

        private void Refresh()
        {
            if (_session == null)
            {
                SetStatus("ui.menu.status.error");
                return;
            }

            bool isIdle = IsIdle();
            _soloButton.interactable = isIdle;
            _localHostButton.interactable = isIdle;
            _localJoinButton.interactable = isIdle;

            switch (_session.State)
            {
                case SessionState.Connecting:
                    SetStatus("ui.menu.status.connecting");
                    break;
                case SessionState.Failed:
                    SetStatus("ui.menu.status.failed");
                    break;
                default:
                    if (_exitReason == SessionExitReason.Disconnected)
                    {
                        SetStatus("ui.menu.status.disconnected");
                    }
                    else if (_exitReason == SessionExitReason.MatchInProgress)
                    {
                        SetStatus("ui.menu.status.inmatch");
                    }
                    else
                    {
                        SetStatus("ui.menu.status.idle");
                    }

                    break;
            }
        }

        private void SetStatus(string key)
        {
            _status.StringReference.SetReference("UI", key);
        }

        private void OnSoloClicked()
        {
            RoomSettings.SetDifficulty(_difficulty);
            _session.StartSolo();
        }

        private void OnSteamHostClicked()
        {
            RoomSettings.SetDifficulty(_difficulty);
            _session.StartSteamHost();
        }

        private void OnLocalHostClicked()
        {
            RoomSettings.SetDifficulty(_difficulty);
            _session.StartLocalHost();
        }

        /// <summary>
        /// 난이도 버튼 공통 처리. 어느 버튼이 눌렸는지는 현재 선택된 UI 오브젝트로 찾는다(버튼마다 람다를 만들지 않기 위해).
        /// </summary>
        private void OnDifficultyButtonClicked()
        {
            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem == null)
            {
                return;
            }

            GameObject selected = eventSystem.currentSelectedGameObject;
            for (int i = 0; i < _difficultyButtons.Length; i++)
            {
                if (_difficultyButtons[i].gameObject == selected)
                {
                    _difficulty = (GameDifficulty)(i + 1);
                    PlayerPrefs.SetInt(DifficultyPrefsKey, (int)_difficulty);
                    RefreshDifficulty();
                    return;
                }
            }
        }

        private void RefreshDifficulty()
        {
            int index = (int)_difficulty - 1;
            for (int i = 0; i < _difficultySelectedMarks.Length; i++)
            {
                if (_difficultySelectedMarks[i] != null)
                {
                    _difficultySelectedMarks[i].SetActive(i == index);
                }
            }
        }

        private void OnLocalJoinClicked()
        {
            _session.JoinLocal();
        }

        #endregion
    }
}
