using System.Collections.Generic;
using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 결과 화면. GDD 원문 규칙:
    /// - 결과 화면에 팀 전체 숟가락질 횟수와 개인 기록. 예: "숟가락질 48,213회 끝에 쓰러뜨렸다".
    /// - 보상으로 숟가락을 강화하고 로비로 돌아간다. (프로토타입: 처치하면 한 단계 강화 버튼, 로비 대신 다시 하기)
    /// 강화 재화·비용은 GDD 미결정이라, 지금은 처치하면 공짜로 한 단계 오른다.
    /// 멀티플레이: 다시 하기 버튼은 호스트에게만 보이고, 다른 사람에게는 "호스트를 기다리는 중"을 보인다.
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

        [BoxGroup("화면"), SerializeField, Required, LabelText("다시 하기 버튼")]
        private Button _retryButton;

        [BoxGroup("화면"), SerializeField, Required, LabelText("강화하고 다시 하기 버튼")]
        private Button _upgradeButton;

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
            _upgradeButton.onClick.AddListener(OnUpgradeClicked);
        }

        private void OnDisable()
        {
            _match.StateChanged -= OnMatchStateChanged;
            _retryButton.onClick.RemoveListener(OnRetryClicked);
            _upgradeButton.onClick.RemoveListener(OnUpgradeClicked);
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

            // 호스트만 다시 하기를 고른다. 처치했고, 더 올릴 재질이 있을 때만 강화 버튼을 보인다.
            bool canRestart = _match.CanRestart;
            bool canUpgrade = canRestart && isVictory && local != null
                && local.Spoon.Data.GetNextMaterial(local.Spoon.Material) != SpoonMaterial.None;
            _retryButton.gameObject.SetActive(canRestart);
            _upgradeButton.gameObject.SetActive(canUpgrade);
            _waitingForHost.SetActive(!canRestart);

            ShowAwards();
            _root.SetActive(true);
        }

        private void OnRetryClicked()
        {
            _match.Restart(false);
        }

        private void OnUpgradeClicked()
        {
            _match.Restart(true);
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
