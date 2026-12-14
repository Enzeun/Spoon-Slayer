using DG.Tweening;
using Enzeun.SO;
using MoreMountains.Feedbacks;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 대기실의 스킬 트리 창. GDD "성장 시스템"(확정 2026-12-11):
    /// - 시작 칸에서 가지를 따라 칸을 하나씩 연다. 앞 칸을 열어야 다음 칸을 열 수 있다.
    /// - 5T → 1T. 보스를 처음 깰 때마다 다음 Tier가 열린다. 보상이 있어도 잠긴 Tier는 못 연다.
    /// - 연 칸의 수가 숟가락 외형(재질)을 정한다.
    /// 칸을 누르면 아래 상세 칸에 이름·설명·단계·비용이 나오고, "강화" 버튼으로 연다.
    /// </summary>
    public class SkillTreeView : MonoBehaviour
    {
        #region Tree

        [BoxGroup("참조"), SerializeField, Required, LabelText("스킬 트리")]
        private SkillTreeData _tree;

        [BoxGroup("참조"), SerializeField, Required, LabelText("숟가락 수치")]
        private SpoonData _spoonData;

        [BoxGroup("화면"), SerializeField, Required, LabelText("창 루트")]
        private GameObject _root;

        [BoxGroup("화면"), SerializeField, Required, LabelText("닫기 버튼")]
        private Button _closeButton;

        [BoxGroup("화면"), SerializeField, LabelText("칸 버튼들")]
        private SkillNodeView[] _nodeViews;

        [BoxGroup("요약"), SerializeField, Required, LabelText("보유 조각 {0}")]
        private LocalizeStringEvent _currency;

        [BoxGroup("요약"), SerializeField, Required, LabelText("열린 Tier {0}")]
        private LocalizeStringEvent _openTier;

        [BoxGroup("요약"), SerializeField, Required, LabelText("숟가락 이름 (재질별 키)")]
        private LocalizeStringEvent _spoonName;

        [BoxGroup("요약"), SerializeField, Required, LabelText("다음 재질까지 {0}")]
        private LocalizeStringEvent _spoonProgress;

        [BoxGroup("상세"), SerializeField, Required, LabelText("상세 루트")]
        private GameObject _detailRoot;

        [BoxGroup("상세"), SerializeField, Required, LabelText("이름")]
        private LocalizeStringEvent _detailName;

        [BoxGroup("상세"), SerializeField, Required, LabelText("설명 {0}")]
        private LocalizeStringEvent _detailDesc;

        [BoxGroup("상세"), SerializeField, Required, LabelText("단계 {0}/{1}")]
        private LocalizeStringEvent _detailLevel;

        [BoxGroup("상세"), SerializeField, Required, LabelText("상태 (비용·잠김 이유)")]
        private LocalizeStringEvent _detailState;

        [BoxGroup("상세"), SerializeField, Required, LabelText("강화 버튼")]
        private Button _upgradeButton;

        [BoxGroup("상세"), SerializeField, LabelText("강화 피드백 (Feel, 선택)")]
        private MMF_Player _upgradeFeedbacks;

        [BoxGroup("화면"), SerializeField, LabelText("재질 이름 키 (Spoon 테이블, 흙~금 순서)")]
        private string[] _spoonNameKeys = { "spoon.dirt.name", "spoon.bronze.name", "spoon.iron.name", "spoon.silver.name", "spoon.gold.name", "spoon.dragon.name" };

        private SkillNodeView _selected;

        /// <summary>창이 열려 있는지.</summary>
        public bool IsOpen => _root.activeSelf;

        private void Awake()
        {
            for (int i = 0; i < _nodeViews.Length; i++)
            {
                _nodeViews[i].Bind(_tree);
            }

            _root.SetActive(false);
        }

        private void OnEnable()
        {
            _closeButton.onClick.AddListener(Close);
            _upgradeButton.onClick.AddListener(OnUpgradeClicked);
            for (int i = 0; i < _nodeViews.Length; i++)
            {
                _nodeViews[i].Clicked += OnNodeClicked;
            }

            PlayerProgress.CurrencyChanged += OnCurrencyChanged;
            PlayerProgress.NodeLevelChanged += OnNodeLevelChanged;
        }

        private void OnDisable()
        {
            _closeButton.onClick.RemoveListener(Close);
            _upgradeButton.onClick.RemoveListener(OnUpgradeClicked);
            for (int i = 0; i < _nodeViews.Length; i++)
            {
                _nodeViews[i].Clicked -= OnNodeClicked;
            }

            PlayerProgress.CurrencyChanged -= OnCurrencyChanged;
            PlayerProgress.NodeLevelChanged -= OnNodeLevelChanged;
        }

        public void Open()
        {
            if (_selected == null && _nodeViews.Length > 0)
            {
                _selected = _nodeViews[0];
            }

            // Smart String 인자를 먼저 넣고 켠다(인자 없이 켜지면 서식 에러).
            RefreshAll();
            _root.SetActive(true);

            RectTransform rect = (RectTransform)_root.transform;
            rect.localScale = Vector3.one * 0.92f;
            rect.DOScale(1f, 0.18f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(_root);
        }

        public void Close()
        {
            _root.SetActive(false);
        }

        private void OnNodeClicked(SkillNodeView view)
        {
            _selected = view;
            RefreshAll();
        }

        private void OnCurrencyChanged(int prev, int next)
        {
            if (IsOpen)
            {
                RefreshAll();
            }
        }

        private void OnNodeLevelChanged(string nodeId, int level)
        {
            if (IsOpen)
            {
                RefreshAll();
            }
        }

        private void OnUpgradeClicked()
        {
            if (_selected == null || _selected.Node == null)
            {
                return;
            }

            if (!PlayerProgress.TryUpgrade(_tree, _selected.Node))
            {
                return;
            }

            if (_upgradeFeedbacks != null)
            {
                _upgradeFeedbacks.PlayFeedbacks();
            }

            RectTransform rect = (RectTransform)_selected.transform;
            rect.DOKill(true);
            rect.DOPunchScale(Vector3.one * 0.15f, 0.25f, 8).SetUpdate(true).SetLink(_selected.gameObject);
        }

        #endregion

        #region Refresh

        private void RefreshAll()
        {
            for (int i = 0; i < _nodeViews.Length; i++)
            {
                _nodeViews[i].Refresh(_tree, _nodeViews[i] == _selected);
            }

            SetArguments(_currency, PlayerProgress.Currency);
            SetArguments(_openTier, PlayerProgress.GetOpenTier(_tree));
            RefreshSpoon();
            RefreshDetail();
        }

        private void RefreshSpoon()
        {
            int upgrades = PlayerProgress.TotalUpgrades;
            SpoonMaterial material = _spoonData.ResolveMaterial(upgrades, PlayerProgress.IsBossCleared(_spoonData.FinalBossId));
            int index = (int)material - 1;
            if (index >= 0 && index < _spoonNameKeys.Length)
            {
                _spoonName.StringReference.SetReference("Spoon", _spoonNameKeys[index]);
            }

            int next = _spoonData.GetNextRequiredUpgrades(material);
            if (next < 0)
            {
                _spoonProgress.StringReference.SetReference("UI", "ui.skill.spoon.max");
                _spoonProgress.StringReference.Arguments = null;
                _spoonProgress.RefreshString();
                return;
            }

            _spoonProgress.StringReference.Arguments = new object[] { next - upgrades };
            _spoonProgress.StringReference.SetReference("UI", "ui.skill.spoon.next");
            _spoonProgress.RefreshString();
        }

        private void RefreshDetail()
        {
            if (_selected == null || _selected.Node == null)
            {
                _detailRoot.SetActive(false);
                return;
            }

            SkillNode node = _selected.Node;
            int level = PlayerProgress.GetLevel(node.Id);
            _detailRoot.SetActive(true);
            _detailName.StringReference = node.DisplayName;

            // 설명은 Smart String {0} = 1단계 효과(퍼센트 능력은 100을 곱해 보인다).
            // 키를 바꾸는 순간 새로 그리므로 인자를 먼저 넣는다(인자 없이 그리면 서식 에러).
            node.Description.Arguments = new object[] { GetDisplayValue(node) };
            _detailDesc.StringReference = node.Description;
            SetArguments(_detailLevel, level, node.MaxLevel);

            SkillUpgradeCheck check = PlayerProgress.CheckUpgrade(_tree, node);
            _upgradeButton.interactable = check == SkillUpgradeCheck.Normal;
            switch (check)
            {
                case SkillUpgradeCheck.MaxLevel:
                    SetState("ui.skill.state.max");
                    break;
                case SkillUpgradeCheck.TierLocked:
                    SetState("ui.skill.state.tier", node.Levels[level].Tier);
                    break;
                case SkillUpgradeCheck.NeedPrevious:
                    SkillNode required = _tree.FindNode(node.RequiredNodeId);
                    SetState("ui.skill.state.previous", node.RequiredLevel);
                    if (required != null)
                    {
                        // 앞 칸 이름은 문장 안에 넣지 않고, 선택 표시로 대신한다(조각난 문장을 만들지 않기 위해).
                        HighlightNode(required.Id);
                    }

                    break;
                default:
                    SetState("ui.skill.state.cost", node.Levels[level].Cost);
                    break;
            }
        }

        private void HighlightNode(string nodeId)
        {
            for (int i = 0; i < _nodeViews.Length; i++)
            {
                if (_nodeViews[i].NodeId == nodeId)
                {
                    RectTransform rect = (RectTransform)_nodeViews[i].transform;
                    rect.DOKill(true);
                    rect.DOPunchScale(Vector3.one * 0.1f, 0.3f, 6).SetUpdate(true).SetLink(_nodeViews[i].gameObject);
                }
            }
        }

        private void SetState(string key, params object[] args)
        {
            // 키를 바꾸는 순간 새로 그리므로 인자를 먼저 넣는다(인자 없이 그리면 서식 에러).
            _detailState.StringReference.Arguments = args;
            _detailState.StringReference.SetReference("UI", key);
            _detailState.RefreshString();
        }

        /// <summary>설명 {0}에 넣을 1단계 효과량. 비율 능력은 퍼센트 숫자로 바꾼다.</summary>
        private static object GetDisplayValue(SkillNode node)
        {
            switch (node.Stat)
            {
                case SkillStat.WeakpointDamage:
                case SkillStat.GroggyGain:
                case SkillStat.GroggyDamage:
                case SkillStat.FastRecover:
                case SkillStat.JumpHeight:
                case SkillStat.Breakfall:
                case SkillStat.DiveCounter:
                case SkillStat.MoveSpeed:
                case SkillStat.Jackpot:
                case SkillStat.Counter:
                    return Mathf.RoundToInt(node.ValuePerLevel * 100f);
                case SkillStat.GroggyDuration:
                case SkillStat.Reach:
                    return node.ValuePerLevel;
                default:
                    return Mathf.RoundToInt(node.ValuePerLevel);
            }
        }

        private static void SetArguments(LocalizeStringEvent target, params object[] args)
        {
            target.StringReference.Arguments = args;
            target.RefreshString();
        }

        #endregion

        #region DebugTest

        [Button("조각 +500 (테스트)"), BoxGroup("테스트")]
        private void DebugAddCurrency()
        {
            PlayerProgress.AddCurrency(500);
        }

        [Button("보스 처치 기록 +1 (테스트, Tier 하나 더 열림)"), BoxGroup("테스트")]
        private void DebugClearBoss()
        {
            PlayerProgress.MarkBossCleared("debug_" + PlayerProgress.ClearedBossCount);
        }

        [Button("성장 기록 모두 지우기 (테스트, 되돌릴 수 없음)"), BoxGroup("테스트")]
        private void DebugResetProgress()
        {
            PlayerProgress.ResetAll();
        }

        #endregion
    }
}
