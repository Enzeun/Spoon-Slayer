using System;
using Enzeun.SO;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 스킬 트리 칸 하나의 버튼. 누르면 <see cref="Clicked"/>로 알리고, 상태(열 수 있음·잠김·최대)에 따라 색을 바꾼다.
    /// 이름은 SkillTreeData의 현지화 문자열, 단계 숫자는 "2/5"처럼 숫자만 그린다(문장이 아니라 현지화하지 않는다).
    /// </summary>
    public class SkillNodeView : MonoBehaviour
    {
        #region Node

        [SerializeField, LabelText("칸 ID (SkillTreeData)")]
        private string _nodeId;

        [SerializeField, Required, LabelText("버튼")]
        private Button _button;

        [SerializeField, Required, LabelText("배경")]
        private Image _background;

        [SerializeField, Required, LabelText("이름")]
        private LocalizeStringEvent _name;

        [SerializeField, Required, LabelText("단계 숫자")]
        private TMP_Text _level;

        [SerializeField, Required, LabelText("선택 표시")]
        private GameObject _selectedMark;

        [SerializeField, LabelText("열 수 있음 색")]
        private Color _availableColor = new Color(0.95f, 0.72f, 0.25f);

        [SerializeField, LabelText("조각 부족 색")]
        private Color _poorColor = new Color(0.55f, 0.45f, 0.3f);

        [SerializeField, LabelText("잠김 색")]
        private Color _lockedColor = new Color(0.22f, 0.22f, 0.25f);

        [SerializeField, LabelText("최대 단계 색")]
        private Color _maxedColor = new Color(0.45f, 0.8f, 0.45f);

        /// <summary>이 칸을 눌렀다.</summary>
        public event Action<SkillNodeView> Clicked;

        public string NodeId => _nodeId;
        public SkillNode Node { get; private set; }

        private void OnEnable()
        {
            _button.onClick.AddListener(OnButtonClicked);
        }

        private void OnDisable()
        {
            _button.onClick.RemoveListener(OnButtonClicked);
        }

        private void OnButtonClicked()
        {
            Clicked?.Invoke(this);
        }

        /// <summary>트리 데이터에서 내 칸을 찾아 이름을 연결한다. 없으면 숨긴다.</summary>
        public void Bind(SkillTreeData tree)
        {
            Node = tree.FindNode(_nodeId);
            gameObject.SetActive(Node != null);
            if (Node != null)
            {
                _name.StringReference = Node.DisplayName;
            }
        }

        public void Refresh(SkillTreeData tree, bool isSelected)
        {
            if (Node == null)
            {
                return;
            }

            int level = PlayerProgress.GetLevel(Node.Id);
            _level.text = level + "/" + Node.MaxLevel;
            _selectedMark.SetActive(isSelected);

            switch (PlayerProgress.CheckUpgrade(tree, Node))
            {
                case SkillUpgradeCheck.Normal:
                    _background.color = _availableColor;
                    break;
                case SkillUpgradeCheck.NotEnoughCurrency:
                    _background.color = _poorColor;
                    break;
                case SkillUpgradeCheck.MaxLevel:
                    _background.color = _maxedColor;
                    break;
                default:
                    _background.color = _lockedColor;
                    break;
            }
        }

        #endregion
    }
}
