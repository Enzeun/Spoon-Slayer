using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 결과 화면. GDD 원문 규칙:
    /// - 결과 화면에 팀 전체 숟가락질 횟수와 개인 기록. 예: "숟가락질 48,213회 끝에 쓰러뜨렸다".
    /// - 보상을 받고 대기실로 돌아간다. 강화는 대기실에서 한다(2026-12-11 확정).
    /// - 실패해도 깎은 체력 비율만큼 보상을 받는다. 보스를 처음 깨면 새 Tier가 열린다.
    /// 멀티플레이: "대기실로" 버튼은 호스트에게만 보이고, 다른 사람에게는 "호스트를 기다리는 중"을 보인다.
    /// </summary>
    public class ResultView : MonoBehaviour
    {
        #region Result

        [BoxGroup("대상"), SerializeField, Required, LabelText("판")]
        private MatchManager _match;

        [BoxGroup("화면"), SerializeField, Required, LabelText("결과 루트")]
        private GameObject _root;

        [BoxGroup("화면"), SerializeField, Required, LabelText("제목")]
        private LocalizeStringEvent _title;

        [BoxGroup("화면"), SerializeField, Required, LabelText("팀 기록 {0}")]
        private LocalizeStringEvent _teamHits;

        [BoxGroup("화면"), SerializeField, Required, LabelText("개인 기록 {0}")]
        private LocalizeStringEvent _myHits;

        [BoxGroup("화면"), SerializeField, Required, LabelText("걸린 시간 {0}:{1}")]
        private LocalizeStringEvent _time;

        [BoxGroup("화면"), SerializeField, Required, LabelText("대기실로 버튼")]
        private Button _retryButton;

        [BoxGroup("화면"), SerializeField, LabelText("(안 씀) 강화하고 다시 하기 버튼")]
        [Tooltip("2026-12-12부터 강화는 대기실 스킬 트리에서 한다. 씬 연결을 깨지 않으려고 필드만 남겨 두고 숨긴다.")]
        private Button _upgradeButton;

        [BoxGroup("보상"), SerializeField, Required, LabelText("보상 {0}=받은 양 {1}=보유")]
        private LocalizeStringEvent _reward;

        [BoxGroup("보상"), SerializeField, Required, LabelText("새 Tier 해금 문구 (꺼진 채 저장)")]
        private GameObject _tierUnlocked;

        [BoxGroup("화면"), SerializeField, Required, LabelText("호스트 기다리는 중 문구")]
        private GameObject _waitingForHost;

        private void Awake()
        {
            _root.SetActive(false);
        }

        private void OnEnable()
        {
            _match.StateChanged += OnMatchStateChanged;
            _retryButton.onClick.AddListener(OnRetryClicked);
        }

        private void OnDisable()
        {
            _match.StateChanged -= OnMatchStateChanged;
            _retryButton.onClick.RemoveListener(OnRetryClicked);
        }

        private void OnMatchStateChanged(MatchState prev, MatchState next)
        {
            if (next == MatchState.Normal)
            {
                return;
            }

            bool isVictory = next == MatchState.Victory;
            if (isVictory)
            {
                _title.StringReference.SetReference("UI", "ui.result.victory");
                _teamHits.StringReference.SetReference("UI", "ui.result.teamhits");
            }
            else
            {
                _title.StringReference.SetReference("UI", "ui.result.defeat");
                _teamHits.StringReference.SetReference("UI", "ui.result.teamhits.defeat");
            }

            PlayerCombatant local = PlayerCombatant.Local;
            int myHits = 0;
            if (local != null)
            {
                myHits = local.Attack.HitCount;
            }

            SetArguments(_teamHits, _match.Boss.TotalHits);
            SetArguments(_myHits, myHits);

            int seconds = Mathf.FloorToInt(_match.ElapsedTime);
            SetArguments(_time, seconds / 60, seconds % 60);

            // 보상은 MatchManager가 결과 직전에 저장해 두었다.
            SetArguments(_reward, _match.LastReward, PlayerProgress.Currency);
            // 마지막 보스를 처음 잡으면 Tier 대신 용수저(특별 보상). 문구 오브젝트 하나를 같이 쓰고 키만 바꾼다.
            bool isFinal = _match.Boss.Data.IsFinalBoss;
            if (_match.IsFirstClear)
            {
                LocalizeStringEvent unlocked = _tierUnlocked.GetComponent<LocalizeStringEvent>();
                if (unlocked != null)
                {
                    string key = isFinal ? "ui.result.dragonspoon" : "ui.result.tierunlocked";
                    unlocked.StringReference.SetReference("UI", key);
                }
            }

            _tierUnlocked.SetActive(_match.IsFirstClear);

            // 호스트만 대기실로 돌아가기를 누른다.
            bool canReturn = _match.CanReturnToLobby;
            _retryButton.gameObject.SetActive(canReturn);
            if (_upgradeButton != null)
            {
                _upgradeButton.gameObject.SetActive(false);
            }

            _waitingForHost.SetActive(!canReturn);

            ShowAwards();
            _root.SetActive(true);
        }

        private void OnRetryClicked()
        {
            _match.ReturnToLobby();
        }

        private static void SetArguments(LocalizeStringEvent target, params object[] args)
        {
            target.StringReference.Arguments = args;
            target.RefreshString();
        }

        #endregion

        #region Awards

        private enum AwardType
        {
            Normal,
            Blamed,
            Flung,
            Hits,
        }

        [BoxGroup("오늘의 범인"), SerializeField, Required, LabelText("제목 오브젝트")]
        private GameObject _awardsTitle;

        [BoxGroup("오늘의 범인"), SerializeField, Required, LabelText("범인상 {0}=이름 {1}=횟수")]
        private LocalizeStringEvent _blamedAward;

        [BoxGroup("오늘의 범인"), SerializeField, Required, LabelText("비행상 {0}=이름 {1}=횟수")]
        private LocalizeStringEvent _flungAward;

        [BoxGroup("오늘의 범인"), SerializeField, Required, LabelText("숟가락상 {0}=이름 {1}=횟수")]
        private LocalizeStringEvent _hitsAward;

        /// <summary>
        /// 범인(지목 횟수)·비행(날아간 횟수)·숟가락(타격 횟수) 1등을 보인다. 공동 1등은 이름을 이어 쓰고, 아무도 0이면 그 줄을 숨긴다.
        /// </summary>
        private void ShowAwards()
        {
            bool anyShown = false;
            anyShown |= ShowAward(_blamedAward, AwardType.Blamed);
            anyShown |= ShowAward(_flungAward, AwardType.Flung);
            anyShown |= ShowAward(_hitsAward, AwardType.Hits);
            _awardsTitle.SetActive(anyShown);
        }

        private bool ShowAward(LocalizeStringEvent line, AwardType type)
        {
            int best = 0;
            List<string> names = new List<string>();
            IReadOnlyList<PlayerCombatant> players = PlayerCombatant.All;
            for (int i = 0; i < players.Count; i++)
            {
                PlayerNetwork network = players[i].Network;
                if (network == null || !network.IsSpawned)
                {
                    continue;
                }

                int value = GetStat(network, type);
                if (value > best)
                {
                    best = value;
                    names.Clear();
                    names.Add(network.DisplayName);
                }
                else if (value == best && value > 0)
                {
                    names.Add(network.DisplayName);
                }
            }

            if (best <= 0)
            {
                line.gameObject.SetActive(false);
                return false;
            }

            // Smart String 인자를 넣은 뒤에 켠다(인자 없이 켜지면 서식 에러).
            SetArguments(line, string.Join(", ", names), best);
            line.gameObject.SetActive(true);
            return true;
        }

        private static int GetStat(PlayerNetwork network, AwardType type)
        {
            switch (type)
            {
                case AwardType.Blamed:
                    return network.BlamedCount;
                case AwardType.Flung:
                    return network.FlungCount;
                case AwardType.Hits:
                    return network.HitCount;
                default:
                    return 0;
            }
        }

        #endregion
    }
}
