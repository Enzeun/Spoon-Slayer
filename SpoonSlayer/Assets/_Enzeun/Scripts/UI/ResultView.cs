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
    /// </summary>
    public class ResultView : MonoBehaviour
    {
        #region Result

        [BoxGroup("대상"), SerializeField, Required, LabelText("판")]
        private MatchManager _match;

        [BoxGroup("대상"), SerializeField, Required, LabelText("내 공격")]
        private SpoonAttack _attack;

        [BoxGroup("대상"), SerializeField, Required, LabelText("내 숟가락")]
        private PlayerSpoon _spoon;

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

            SetArguments(_teamHits, _match.Boss.TotalHits);
            SetArguments(_myHits, _attack.HitCount);

            int seconds = Mathf.FloorToInt(_match.ElapsedTime);
            SetArguments(_time, seconds / 60, seconds % 60);

            // 처치했고, 더 올릴 재질이 있을 때만 강화 버튼을 보인다.
            bool canUpgrade = isVictory && _spoon.Data.GetNextMaterial(_spoon.Material) != SpoonMaterial.None;
            _upgradeButton.gameObject.SetActive(canUpgrade);

            _root.SetActive(true);
        }

        private void OnRetryClicked()
        {
            SpoonProgress.Carry(_spoon.Material);
            _match.Restart();
        }

        private void OnUpgradeClicked()
        {
            SpoonProgress.Carry(_spoon.Data.GetNextMaterial(_spoon.Material));
            _match.Restart();
        }

        private static void SetArguments(LocalizeStringEvent target, params object[] args)
        {
            target.StringReference.Arguments = args;
            target.RefreshString();
        }

        #endregion
    }
}
