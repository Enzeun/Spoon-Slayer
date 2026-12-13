using System;
using System.Collections.Generic;
using Enzeun.SO;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 대기실 사람 목록의 한 줄.
    /// </summary>
    [Serializable]
    public class LobbyMemberRow
    {
        [SerializeField, Required, LabelText("줄 루트")]
        private GameObject _root;

        [SerializeField, Required, LabelText("이름 (닉네임이라 현지화 안 함)")]
        private TMP_Text _name;

        [SerializeField, Required, LabelText("숟가락 재질 이름")]
        private LocalizeStringEvent _material;

        [SerializeField, Required, LabelText("정보 {0}=강화 {1}=깬 보스")]
        private LocalizeStringEvent _info;

        [SerializeField, Required, LabelText("방장 표시")]
        private GameObject _hostMark;

        public GameObject Root => _root;
        public TMP_Text Name => _name;
        public LocalizeStringEvent Material => _material;
        public LocalizeStringEvent Info => _info;
        public GameObject HostMark => _hostMark;
    }

    /// <summary>
    /// 대기실 화면(처음에는 단순한 메뉴, GDD 제안). 사람 목록·난이도·보스 선택·시작(방장만)·스킬 트리·초대·나가기.
    /// 글자는 모두 Localize String Event로 띄운다. 닉네임만 그대로 쓴다.
    /// </summary>
    public class LobbyView : MonoBehaviour
    {
        #region Lobby

        [BoxGroup("참조"), SerializeField, Required, LabelText("대기실")]
        private LobbyManager _lobby;

        [BoxGroup("참조"), SerializeField, Required, LabelText("난이도 (캐주얼·하드·코리안)")]
        private DifficultyData[] _difficulties;

        [BoxGroup("참조"), SerializeField, Required, LabelText("스킬 트리 창")]
        private SkillTreeView _skillTree;

        [BoxGroup("화면"), SerializeField, Required, LabelText("화면 내용 루트 (꺼진 채 저장, 인자를 넣은 뒤 켬)")]
        private GameObject _contentRoot;

        [BoxGroup("방"), SerializeField, Required, LabelText("난이도 이름")]
        private LocalizeStringEvent _difficultyName;

        [BoxGroup("방"), SerializeField, Required, LabelText("보유 조각 {0}")]
        private LocalizeStringEvent _currency;

        [BoxGroup("방"), SerializeField, Required, LabelText("판 중단 알림 (꺼진 채 저장)")]
        private GameObject _abortedNotice;

        [BoxGroup("사람"), SerializeField, LabelText("사람 줄 (최대 4)")]
        private LobbyMemberRow[] _rows;

        [BoxGroup("보스"), SerializeField, LabelText("보스 버튼 (보스 목록 순서)")]
        private Button[] _bossButtons;

        [BoxGroup("보스"), SerializeField, LabelText("보스 이름 (버튼과 같은 순서)")]
        private LocalizeStringEvent[] _bossNames;

        [BoxGroup("보스"), SerializeField, LabelText("선택 표시 (버튼과 같은 순서)")]
        private GameObject[] _bossSelectedMarks;

        [BoxGroup("보스"), SerializeField, Required, LabelText("잠김 알림 {0}=이름들 (꺼진 채 저장)")]
        private LocalizeStringEvent _lockedNotice;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("시작 (방장만)")]
        private Button _startButton;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("방장 기다리는 중 문구")]
        private GameObject _waitingForHost;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("스킬 트리 열기")]
        private Button _skillTreeButton;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("친구 초대 (Steam 방일 때만)")]
        private Button _inviteButton;

        [BoxGroup("버튼"), SerializeField, Required, LabelText("나가기 (첫 화면으로)")]
        private Button _leaveButton;

        [BoxGroup("화면"), SerializeField, LabelText("재질 이름 키 (Spoon 테이블, 흙~금 순서)")]
        private string[] _spoonNameKeys = { "spoon.dirt.name", "spoon.bronze.name", "spoon.iron.name", "spoon.silver.name", "spoon.gold.name", "spoon.dragon.name" };

        private void OnEnable()
        {
            _lobby.Changed += Refresh;
            PlayerProgress.CurrencyChanged += OnCurrencyChanged;
            _startButton.onClick.AddListener(OnStartClicked);
            _skillTreeButton.onClick.AddListener(OnSkillTreeClicked);
            _inviteButton.onClick.AddListener(OnInviteClicked);
            _leaveButton.onClick.AddListener(OnLeaveClicked);
            for (int i = 0; i < _bossButtons.Length; i++)
            {
                _bossButtons[i].onClick.AddListener(OnBossButtonClicked);
            }
        }

        private void OnDisable()
        {
            _lobby.Changed -= Refresh;
            PlayerProgress.CurrencyChanged -= OnCurrencyChanged;
            _startButton.onClick.RemoveListener(OnStartClicked);
            _skillTreeButton.onClick.RemoveListener(OnSkillTreeClicked);
            _inviteButton.onClick.RemoveListener(OnInviteClicked);
            _leaveButton.onClick.RemoveListener(OnLeaveClicked);
            for (int i = 0; i < _bossButtons.Length; i++)
            {
                _bossButtons[i].onClick.RemoveListener(OnBossButtonClicked);
            }
        }

        private void Start()
        {
            // 대기실에서는 마우스로 메뉴를 누른다.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            for (int i = 0; i < _bossNames.Length; i++)
            {
                BossData boss = _lobby.Roster.Get(i);
                if (boss != null)
                {
                    _bossNames[i].StringReference = boss.DisplayName;
                }

                _bossButtons[i].gameObject.SetActive(boss != null);
            }

            Refresh();

            // Smart String 인자를 넣은 뒤에 켠다(인자 없이 켜지면 서식 에러).
            _contentRoot.SetActive(true);
        }

        private void Update()
        {
            // 시작 가능 여부는 접속 인원이 바뀔 때도 달라져서 가볍게 매 프레임 맞춘다(대기실에서만 돈다).
            _startButton.interactable = _lobby.IsHost && _lobby.CanStart();
            _inviteButton.gameObject.SetActive(NetworkSession.Instance != null && NetworkSession.Instance.HasLobby);
        }

        private void OnCurrencyChanged(int prev, int next)
        {
            Refresh();
        }

        private void Refresh()
        {
            DifficultyData difficulty = FindDifficulty(_lobby.Difficulty);
            if (difficulty != null)
            {
                _difficultyName.StringReference = difficulty.DisplayName;
            }

            SetArguments(_currency, PlayerProgress.Currency);
            _abortedNotice.SetActive(_lobby.WasMatchAborted);
            RefreshMembers();
            RefreshBosses();

            bool isHost = _lobby.IsHost;
            _startButton.gameObject.SetActive(isHost);
            _waitingForHost.SetActive(!isHost);
        }

        private void RefreshMembers()
        {
            List<LobbyMember> members = _lobby.GetMembers();
            for (int i = 0; i < _rows.Length; i++)
            {
                LobbyMemberRow row = _rows[i];
                bool hasMember = i < members.Count;
                if (!hasMember)
                {
                    row.Root.SetActive(false);
                    continue;
                }

                LobbyMember member = members[i];
                row.Name.text = member.Name.ToString();
                row.HostMark.SetActive(member.ClientId == Unity.Netcode.NetworkManager.ServerClientId);

                int index = member.Material - 1;
                if (index >= 0 && index < _spoonNameKeys.Length)
                {
                    row.Material.StringReference.SetReference("Spoon", _spoonNameKeys[index]);
                }

                SetArguments(row.Info, member.TotalUpgrades, member.ClearedBossCount);

                // Smart String 인자를 넣은 뒤에 켠다(새로 들어온 사람 줄이 인자 없이 켜지지 않게).
                row.Root.SetActive(true);
            }
        }

        private void RefreshBosses()
        {
            for (int i = 0; i < _bossButtons.Length; i++)
            {
                _bossButtons[i].interactable = _lobby.IsHost && _lobby.IsSelectableByHost(i);
                if (i < _bossSelectedMarks.Length)
                {
                    _bossSelectedMarks[i].SetActive(i == _lobby.SelectedBossIndex);
                }
            }

            // 고른 보스를 못 연 사람이 있으면 누가 막고 있는지 보여 준다(GDD 제안).
            List<string> locked = _lobby.GetLockedMemberNames();
            if (locked.Count == 0)
            {
                _lockedNotice.gameObject.SetActive(false);
                return;
            }

            // Smart String 인자를 넣은 뒤에 켠다(인자 없이 켜지면 서식 에러).
            SetArguments(_lockedNotice, string.Join(", ", locked));
            _lockedNotice.gameObject.SetActive(true);
        }

        private DifficultyData FindDifficulty(GameDifficulty difficulty)
        {
            for (int i = 0; i < _difficulties.Length; i++)
            {
                if (_difficulties[i] != null && _difficulties[i].Difficulty == difficulty)
                {
                    return _difficulties[i];
                }
            }

            return null;
        }

        private void OnStartClicked()
        {
            _lobby.StartRaid();
        }

        private void OnSkillTreeClicked()
        {
            _skillTree.Open();
        }

        private void OnInviteClicked()
        {
            if (NetworkSession.Instance != null)
            {
                NetworkSession.Instance.OpenInviteOverlay();
            }
        }

        private void OnLeaveClicked()
        {
            if (NetworkSession.Instance != null)
            {
                NetworkSession.Instance.ReturnToMenu();
            }
        }

        /// <summary>
        /// 보스 버튼 공통 처리. 어느 버튼인지는 현재 선택된 UI 오브젝트로 찾는다(버튼마다 람다를 만들지 않기 위해).
        /// </summary>
        private void OnBossButtonClicked()
        {
            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem == null)
            {
                return;
            }

            GameObject selected = eventSystem.currentSelectedGameObject;
            for (int i = 0; i < _bossButtons.Length; i++)
            {
                if (_bossButtons[i].gameObject == selected)
                {
                    _lobby.SelectBoss(i);
                    return;
                }
            }
        }

        private static void SetArguments(LocalizeStringEvent target, params object[] args)
        {
            target.StringReference.Arguments = args;
            target.RefreshString();
        }

        #endregion
    }
}
