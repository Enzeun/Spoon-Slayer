using System;
using Cysharp.Threading.Tasks;
using Netcode.Transports.Facepunch;
using Sirenix.OdinInspector;
using Steamworks;
using Steamworks.Data;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
// Facepunch Transport에도 ReadOnly 속성이 있어 Odin 것을 쓰도록 정한다.
using ReadOnlyAttribute = Sirenix.OdinInspector.ReadOnlyAttribute;

namespace Enzeun.Runtime
{
    /// <summary>첫 화면으로 돌아온 이유. 첫 화면이 안내 문구를 고른다.</summary>
    public enum SessionExitReason
    {
        Normal = 0,
        Disconnected = 1,
        /// <summary>판이 진행 중이라 들어가지 못했다(GDD: 판 도중 참가 불가).</summary>
        MatchInProgress = 2,
    }

    /// <summary>
    /// 접속 상태. 0번은 런타임 상태 규칙에 따라 Normal(접속 안 함).
    /// </summary>
    public enum SessionState
    {
        Normal = 0,
        Connecting = 1,
        InGame = 2,
        Failed = 3,
    }

    /// <summary>
    /// 접속 관리. NetworkManager와 같은 오브젝트에 붙어 씬이 바뀌어도 남는다.
    /// 멀티플레이 결정(2026-12-10): NGO + Steam P2P(Facepunch Transport), 호스트 권한.
    /// 개발 중에는 Unity Transport로 같은 PC에서 테스트한다(Multiplayer Play Mode).
    /// - Steam: 호스트가 친구 전용 로비를 만들고, Steam 초대(F1 또는 Shift+Tab)로 친구를 부른다.
    ///   친구가 초대를 수락하면 로비 주인의 Steam ID로 접속한다.
    /// - 프로토타입은 Valve 테스트 앱 ID 480(Spacewar)을 쓴다. 정식 앱 ID가 나오면 인스펙터 값만 바꾼다.
    /// 호스트가 나가거나 연결이 끊기면 첫 화면(빌드 0번 씬)으로 돌아간다.
    /// </summary>
    public class NetworkSession : MonoBehaviour
    {
        #region Session

        [BoxGroup("참조"), SerializeField, Required, LabelText("네트워크 매니저")]
        private NetworkManager _networkManager;

        [BoxGroup("참조"), SerializeField, Required, LabelText("Unity Transport (같은 PC 테스트)")]
        private UnityTransport _unityTransport;

        [BoxGroup("참조"), SerializeField, Required, LabelText("Facepunch Transport (Steam)")]
        private FacepunchTransport _steamTransport;

        [BoxGroup("설정"), SerializeField, LabelText("전투 씬 이름 (보스 설정에 씬이 없을 때)")]
        private string _combatSceneName = "Prototype_Combat";

        [BoxGroup("설정"), SerializeField, LabelText("대기실 씬 이름")]
        private string _lobbySceneName = "Lobby";

        [BoxGroup("설정"), SerializeField, LabelText("Steam 앱 ID (480 = 테스트용 Spacewar)")]
        [Tooltip("Facepunch Transport 인스펙터의 Steam App Id와 같아야 한다.")]
        private uint _steamAppId = 480;

        [BoxGroup("설정"), SerializeField, LabelText("최대 인원"), Range(1, 4)]
        private int _maxPlayers = 4;

        [BoxGroup("설정"), SerializeField, LabelText("같은 PC 테스트 포트")]
        private ushort _localPort = 7777;

        /// <summary>지금 쓰는 세션. 첫 화면에서 만들어지고 씬이 바뀌어도 남는다.</summary>
        public static NetworkSession Instance { get; private set; }

        /// <summary>접속 상태가 바뀔 때만 발생한다(이전, 다음).</summary>
        public event Action<SessionState, SessionState> StateChanged;

        [ShowInInspector, ReadOnly, LabelText("접속 상태")]
        public SessionState State { get; private set; }

        [ShowInInspector, ReadOnly, LabelText("Steam 사용 가능")]
        public bool IsSteamReady { get; private set; }

        /// <summary>Steam 로비 안에 있는지. 있으면 친구 초대를 열 수 있다.</summary>
        public bool HasLobby => _lobby.HasValue;

        private Lobby? _lobby;

        /// <summary>
        /// 내 플레이어 이름. Steam이 켜져 있으면 Steam 닉네임, 아니면 "P번호"(클라이언트 ID + 1).
        /// "P번호"는 문장이 아니라 식별 기호라 현지화하지 않는다.
        /// </summary>
        public string GetLocalPlayerName(ulong clientId)
        {
            if (IsSteamReady && SteamClient.IsValid)
            {
                return SteamClient.Name;
            }

            return "P" + (clientId + 1);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // 첫 화면으로 돌아왔을 때 이전 세션이 남아 있으면 새로 만든 쪽을 지운다.
                Destroy(gameObject);
                return;
            }

            Instance = this;
            State = SessionState.Normal;
        }

        private void Start()
        {
            InitSteam();
            _networkManager.OnClientDisconnectCallback += OnClientDisconnect;
            _networkManager.OnTransportFailure += OnTransportFailure;

            // 판 도중에는 들어올 수 없다(GDD 대기실, 확정 2026-12-11). 호스트가 접속마다 허락을 정한다.
            _networkManager.NetworkConfig.ConnectionApproval = true;
            _networkManager.ConnectionApprovalCallback = ApproveConnection;
            HandleCommandLine();
        }

        /// <summary>
        /// 테스트용 실행 인자. 빌드를 두 개 띄워 같은 PC에서 접속해 볼 때 쓴다.
        /// -localhost: 같은 PC 호스트로 바로 시작, -localjoin: 같은 PC 참가로 바로 시작.
        /// </summary>
        private void HandleCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-localhost")
                {
                    StartLocalHost();
                    return;
                }

                if (args[i] == "-localjoin")
                {
                    JoinLocal();
                    return;
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance != this)
            {
                return;
            }

            Instance = null;
            if (_networkManager != null)
            {
                _networkManager.OnClientDisconnectCallback -= OnClientDisconnect;
                _networkManager.OnTransportFailure -= OnTransportFailure;
                if (_networkManager.ConnectionApprovalCallback == ApproveConnection)
                {
                    _networkManager.ConnectionApprovalCallback = null;
                }
            }

            UnsubscribeSteam();
        }

        private void OnApplicationQuit()
        {
            LeaveLobby();
            if (SteamClient.IsValid)
            {
                SteamClient.Shutdown();
            }
        }

        private void Update()
        {
            // 접속 전에도 초대 수락 같은 Steam 콜백을 받아야 한다. 접속 중에는 Transport도 부르지만 두 번 불러도 괜찮다.
            if (IsSteamReady && SteamClient.IsValid)
            {
                SteamClient.RunCallbacks();
            }

            // 친구 초대 단축키. 메뉴성 기능이라 전투 입력(PlayerIntent)을 거치지 않는다.
            if (HasLobby && Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            {
                OpenInviteOverlay();
            }
        }

        private void SetState(SessionState next)
        {
            if (State == next)
            {
                return;
            }

            SessionState prev = State;
            State = next;
            StateChanged?.Invoke(prev, next);
        }

        #endregion

        #region Local

        /// <summary>혼자 하기. 내 PC 안에서만 호스트를 연다.</summary>
        public void StartSolo()
        {
            StartLocalHost();
        }

        /// <summary>같은 PC 테스트용 호스트(Multiplayer Play Mode 가상 플레이어가 참가).</summary>
        public void StartLocalHost()
        {
            if (State == SessionState.Connecting || State == SessionState.InGame)
            {
                return;
            }

            UseTransport(_unityTransport);
            _unityTransport.SetConnectionData("127.0.0.1", _localPort);
            StartHostAndLoad();
        }

        /// <summary>같은 PC 테스트용 참가.</summary>
        public void JoinLocal()
        {
            if (State == SessionState.Connecting || State == SessionState.InGame)
            {
                return;
            }

            UseTransport(_unityTransport);
            _unityTransport.SetConnectionData("127.0.0.1", _localPort);
            StartClient();
        }

        private void UseTransport(NetworkTransport transport)
        {
            _networkManager.NetworkConfig.NetworkTransport = transport;
        }

        private void StartHostAndLoad()
        {
            SetState(SessionState.Connecting);
            if (!_networkManager.StartHost())
            {
                SetState(SessionState.Failed);
                return;
            }

            SetState(SessionState.InGame);
            LoadLobbyScene();
        }

        private void StartClient()
        {
            SetState(SessionState.Connecting);
            if (!_networkManager.StartClient())
            {
                SetState(SessionState.Failed);
                return;
            }

            // 실제 접속 성공은 씬 동기화로 확인된다. 실패하면 끊김 콜백으로 첫 화면에 돌아간다.
            SetState(SessionState.InGame);
        }

        #endregion

        #region Steam

        private bool _isSteamSubscribed;

        private void InitSteam()
        {
            try
            {
                if (!SteamClient.IsValid)
                {
                    SteamClient.Init(_steamAppId, false);
                }

                IsSteamReady = SteamClient.IsValid;
            }
            catch (Exception e)
            {
                IsSteamReady = false;
                Debug.LogWarning($"[NetworkSession] : Steam을 시작하지 못했다. Steam이 켜져 있는지 확인. {e.Message}");
            }

            if (IsSteamReady && !_isSteamSubscribed)
            {
                SteamFriends.OnGameLobbyJoinRequested += OnGameLobbyJoinRequested;
                _isSteamSubscribed = true;
            }
        }

        private void UnsubscribeSteam()
        {
            if (!_isSteamSubscribed)
            {
                return;
            }

            SteamFriends.OnGameLobbyJoinRequested -= OnGameLobbyJoinRequested;
            _isSteamSubscribed = false;
        }

        /// <summary>Steam 방 만들기: 친구 전용 로비를 만들고 호스트로 시작한다.</summary>
        public void StartSteamHost()
        {
            if (!IsSteamReady || State == SessionState.Connecting || State == SessionState.InGame)
            {
                return;
            }

            StartSteamHostAsync().Forget();
        }

        private async UniTaskVoid StartSteamHostAsync()
        {
            SetState(SessionState.Connecting);
            Lobby? lobby = await SteamMatchmaking.CreateLobbyAsync(_maxPlayers);
            if (!lobby.HasValue)
            {
                Debug.LogWarning("[NetworkSession] : Steam 로비를 만들지 못했다.");
                SetState(SessionState.Failed);
                return;
            }

            _lobby = lobby;
            Lobby created = lobby.Value;
            created.SetFriendsOnly();
            created.SetJoinable(true);

            UseTransport(_steamTransport);
            SetState(SessionState.Normal);
            StartHostAndLoad();
        }

        /// <summary>Steam 친구 초대 창을 연다. 로비가 있을 때만 된다.</summary>
        public void OpenInviteOverlay()
        {
            if (!_lobby.HasValue)
            {
                return;
            }

            SteamFriends.OpenGameInviteOverlay(_lobby.Value.Id);
        }

        private void OnGameLobbyJoinRequested(Lobby lobby, SteamId friendId)
        {
            if (State == SessionState.Connecting || State == SessionState.InGame)
            {
                return;
            }

            JoinSteamAsync(lobby).Forget();
        }

        private async UniTaskVoid JoinSteamAsync(Lobby lobby)
        {
            SetState(SessionState.Connecting);
            RoomEnter result = await lobby.Join();
            if (result != RoomEnter.Success)
            {
                Debug.LogWarning($"[NetworkSession] : Steam 로비에 들어가지 못했다. {result}");
                SetState(SessionState.Failed);
                return;
            }

            _lobby = lobby;
            _steamTransport.targetSteamId = lobby.Owner.Id;
            UseTransport(_steamTransport);
            SetState(SessionState.Normal);
            StartClient();
        }

        private void LeaveLobby()
        {
            if (!_lobby.HasValue)
            {
                return;
            }

            _lobby.Value.Leave();
            _lobby = null;
        }

        #endregion

        #region Scene

        /// <summary>거절 이유 문자열(현지화하지 않는 내부 기호). 첫 화면이 보고 안내 문구를 고른다.</summary>
        private const string RejectInMatch = "in_match";
        private const string RejectFull = "full";

        /// <summary>지금 대기실 씬에 있는지(호스트 기준). 대기실에서만 새 사람을 받는다.</summary>
        public bool IsInLobbyScene => SceneManager.GetActiveScene().name == _lobbySceneName;

        /// <summary>누가 나가서 판이 중단되고 대기실로 돌아왔는지. 대기실이 한 번 읽고 지운다.</summary>
        public bool WasMatchAborted { get; private set; }

        public bool ConsumeMatchAborted()
        {
            bool value = WasMatchAborted;
            WasMatchAborted = false;
            return value;
        }

        /// <summary>대기실로 간다(호스트만). 모두 같이 넘어간다.</summary>
        public void LoadLobbyScene()
        {
            if (!_networkManager.IsServer)
            {
                return;
            }

            Time.timeScale = 1f;
            _networkManager.SceneManager.LoadScene(_lobbySceneName, LoadSceneMode.Single);
        }

        /// <summary>
        /// 보스 레이드를 시작한다(호스트만). 이때 모인 인원으로 인원 보정을 정한다.
        /// </summary>
        public void LoadCombatScene(Enzeun.SO.BossData boss)
        {
            if (!_networkManager.IsServer)
            {
                return;
            }

            RoomSettings.SetMatchPlayerCount(_networkManager.ConnectedClientsIds.Count);
            string sceneName = _combatSceneName;
            if (boss != null && !string.IsNullOrEmpty(boss.SceneName))
            {
                sceneName = boss.SceneName;
            }

            _networkManager.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            // 호스트 자신은 항상 받는다.
            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                response.Approved = true;
                response.CreatePlayerObject = false;
                return;
            }

            // 호스트가 아직 첫 화면에서 대기실로 넘어가는 중이어도 받는다.
            bool isWaitingRoom = IsInLobbyScene || SceneManager.GetActiveScene().buildIndex == 0;
            if (!isWaitingRoom)
            {
                response.Approved = false;
                response.Reason = RejectInMatch;
                return;
            }

            if (_networkManager.ConnectedClientsIds.Count >= _maxPlayers)
            {
                response.Approved = false;
                response.Reason = RejectFull;
                return;
            }

            response.Approved = true;
            response.CreatePlayerObject = false;
        }

        #endregion

        #region Disconnect

        /// <summary>
        /// 마지막으로 첫 화면에 돌아온 이유. 세션 오브젝트는 돌아올 때 지워지므로 정적 값으로 넘긴다.
        /// 첫 화면이 <see cref="ConsumeExitReason"/>로 한 번 읽고 지운다.
        /// </summary>
        public static SessionExitReason LastExitReason { get; private set; }

        private bool _isLeaving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LastExitReason = SessionExitReason.Normal;
        }

        /// <summary>돌아온 이유를 읽고 Normal로 되돌린다.</summary>
        public static SessionExitReason ConsumeExitReason()
        {
            SessionExitReason reason = LastExitReason;
            LastExitReason = SessionExitReason.Normal;
            return reason;
        }

        private void OnClientDisconnect(ulong clientId)
        {
            // 호스트는 다른 사람이 나가도 방을 유지한다. 판 도중이면 그 판은 끝나고 모두 대기실로 돌아간다(GDD 확정 2026-12-11).
            if (_networkManager.IsServer && clientId != _networkManager.LocalClientId)
            {
                if (!IsInLobbyScene)
                {
                    WasMatchAborted = true;
                    LoadLobbyScene();
                }

                return;
            }

            // 판 도중이라 거절당했으면 그 이유를 첫 화면에 보인다.
            SessionExitReason reason = SessionExitReason.Disconnected;
            if (_networkManager.DisconnectReason == RejectInMatch)
            {
                reason = SessionExitReason.MatchInProgress;
            }

            LeaveToMenu(reason);
        }

        private void OnTransportFailure()
        {
            LeaveToMenu(SessionExitReason.Disconnected);
        }

        /// <summary>
        /// 내가 골라서 나간다(ESC 메뉴 "첫 화면으로"). 접속을 끊고 첫 화면으로 돌아간다.
        /// </summary>
        public void ReturnToMenu()
        {
            LeaveToMenu(SessionExitReason.Normal);
        }

        /// <summary>
        /// 접속을 끊고 첫 화면으로 돌아간다. NetworkManager는 씬이 바뀌어도 남으므로 지우고 첫 화면이 새로 만든다.
        /// Shutdown 중에 끊김 콜백이 다시 들어와도 한 번만 처리한다.
        /// </summary>
        private void LeaveToMenu(SessionExitReason reason)
        {
            if (_isLeaving)
            {
                return;
            }

            _isLeaving = true;
            LastExitReason = reason;
            LeaveLobby();
            UnsubscribeSteam();
            Time.timeScale = 1f;

            if (_networkManager.IsListening)
            {
                _networkManager.Shutdown();
            }

            Instance = null;
            Destroy(_networkManager.gameObject);
            SceneManager.LoadScene(0);
        }

        #endregion
    }
}
