using DG.Tweening;
using Enzeun.SO;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 화면 중앙 위 공격 경고 문구 "{0}의 공격이 다가옵니다!" (GDD "시야 밖 공격 단서" (3), 사용자 아이디어 2026-12-15).
    /// 기획 원문 규칙:
    /// - "어려움(정보는 있었는데 못 피함)"은 두고 "억울함(정보가 안 보임)"은 없앤다.
    /// - 연타 중에는 글을 잘 안 읽으므로 바닥 범위 원·방향 있는 소리와 함께 쓴다. 보스 톤에 맞게 문구는 진지하게.
    /// - 난이도마다 켜는 방식을 고른다(DifficultyData.AttackWarning): 안 띄움 / 내 화면 밖 공격만 / 매번.
    /// 각자 자기 화면 기준으로 판단한다(네트워크 없음).
    /// </summary>
    public class AttackWarningView : MonoBehaviour
    {
        #region AttackWarning

        [BoxGroup("대상"), SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [BoxGroup("대상"), SerializeField, Required, LabelText("보스 패턴")]
        private BossStompPattern _pattern;

        [BoxGroup("화면"), SerializeField, Required, LabelText("묶음 (투명도)")]
        private CanvasGroup _group;

        [BoxGroup("화면"), SerializeField, Required, LabelText("문구")]
        private TMP_Text _text;

        [BoxGroup("문구"), SerializeField, LabelText("서식 ({0} = 보스 이름)")]
        private LocalizedString _format = new LocalizedString("Combat", "combat.boss.attackwarning");

        [BoxGroup("연출"), SerializeField, LabelText("나타나는 시간(초)"), MinValue(0f)]
        private float _fadeIn = 0.12f;

        [BoxGroup("연출"), SerializeField, LabelText("머무는 시간(초)"), MinValue(0f)]
        private float _hold = 1.1f;

        [BoxGroup("연출"), SerializeField, LabelText("사라지는 시간(초)"), MinValue(0f)]
        private float _fadeOut = 0.35f;

        [BoxGroup("연출"), SerializeField, LabelText("화면 밖 판정 여유 (화면 비율)"), Range(0f, 0.3f)]
        [Tooltip("충돌 지점이 화면 가장자리에서 이만큼 안쪽에 있어야 '보인다'로 친다.")]
        private float _screenMargin = 0.05f;

        private Sequence _tween;

        private void Awake()
        {
            _group.alpha = 0f;
        }

        private void OnEnable()
        {
            _pattern.StrikeRaised += OnStrikeRaised;
        }

        private void OnDisable()
        {
            _pattern.StrikeRaised -= OnStrikeRaised;
        }

        private void OnStrikeRaised(Vector3 impactPoint)
        {
            DifficultyData difficulty = _boss.Difficulty;
            if (difficulty == null || _boss.Data == null)
            {
                return;
            }

            AttackWarningMode mode = difficulty.AttackWarning;
            if (mode == AttackWarningMode.None)
            {
                return;
            }

            if (mode == AttackWarningMode.OffScreenOnly && IsOnScreen(impactPoint))
            {
                return;
            }

            Show();
        }

        private bool IsOnScreen(Vector3 worldPoint)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return false;
            }

            Vector3 v = cam.WorldToViewportPoint(worldPoint);
            if (v.z <= 0f)
            {
                return false;
            }

            return v.x >= _screenMargin && v.x <= 1f - _screenMargin && v.y >= _screenMargin && v.y <= 1f - _screenMargin;
        }

        private void Show()
        {
            _format.Arguments = new object[] { _boss.Data.DisplayName.GetLocalizedString() };
            _text.text = _format.GetLocalizedString();

            if (_tween != null && _tween.IsActive())
            {
                _tween.Kill();
            }

            _tween = DOTween.Sequence()
                .Append(_group.DOFade(1f, _fadeIn))
                .AppendInterval(_hold)
                .Append(_group.DOFade(0f, _fadeOut))
                .SetLink(gameObject);
        }

        [Button("경고 띄워 보기 (테스트, Play 중)"), BoxGroup("테스트")]
        private void DebugShow()
        {
            if (Application.isPlaying && _boss.Data != null)
            {
                Show();
            }
        }

        #endregion
    }
}
