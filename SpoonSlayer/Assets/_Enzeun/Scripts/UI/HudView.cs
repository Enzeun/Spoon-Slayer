using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 전투 HUD. 글자는 모두 Localize String Event로 띄우고, 숫자만 Smart String 인자로 넘긴다.
    /// GDD 원문 규칙(제안): 체력 바 옆에 "남은 숟가락질 약 N회"를 같이 보여 준다. 숫자가 절망적으로 클수록 웃기다.
    /// 지금은 씬에 있는 플레이어 한 명을 직접 연결한다. 2주차에는 내 플레이어가 생길 때 연결한다.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        #region Bind

        [BoxGroup("대상"), SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [BoxGroup("대상"), SerializeField, Required, LabelText("내 플레이어")]
        private PlayerCombatant _player;

        [BoxGroup("대상"), SerializeField, Required, LabelText("내 숟가락")]
        private PlayerSpoon _spoon;

        [BoxGroup("대상"), SerializeField, Required, LabelText("내 공격")]
        private SpoonAttack _attack;

        [BoxGroup("대상"), SerializeField, Required, LabelText("판")]
        private MatchManager _match;

        private void OnEnable()
        {
            _boss.HpChanged += OnBossHpChanged;
            _boss.TotalHitsChanged += OnTotalHitsChanged;
            _boss.StateChanged += OnBossStateChanged;
            _player.Health.HpChanged += OnPlayerHpChanged;
            _player.Health.DownChanged += OnPlayerDownChanged;
            _player.ParrySuccessCountChanged += OnParrySuccessCountChanged;
            _player.ReviveProgressChanged += OnReviveProgressChanged;
            _spoon.MaterialChanged += OnSpoonMaterialChanged;
            _attack.HitCountChanged += OnMyHitCountChanged;
            _match.StateChanged += OnMatchStateChanged;
        }

        private void OnDisable()
        {
            _boss.HpChanged -= OnBossHpChanged;
            _boss.TotalHitsChanged -= OnTotalHitsChanged;
            _boss.StateChanged -= OnBossStateChanged;
            _player.Health.HpChanged -= OnPlayerHpChanged;
            _player.Health.DownChanged -= OnPlayerDownChanged;
            _player.ParrySuccessCountChanged -= OnParrySuccessCountChanged;
            _player.ReviveProgressChanged -= OnReviveProgressChanged;
            _spoon.MaterialChanged -= OnSpoonMaterialChanged;
            _attack.HitCountChanged -= OnMyHitCountChanged;
            _match.StateChanged -= OnMatchStateChanged;
        }

        private void Start()
        {
            // 다른 컴포넌트의 Awake 초기화가 끝난 뒤 현재 값으로 한 번 그린다.
            _bossName.StringReference = _boss.Data.DisplayName;
            RefreshBoss();
            RefreshTotalHits();
            RefreshPlayerHp();
            RefreshMyHits();
            RefreshSpoon();
            _popupGroup.alpha = 0f;
        }

        private void OnBossHpChanged(int prev, int next)
        {
            RefreshBoss();
        }

        private void OnTotalHitsChanged(int prev, int next)
        {
            RefreshTotalHits();
        }

        private void OnPlayerHpChanged(int prev, int next)
        {
            RefreshPlayerHp();
        }

        private void OnMyHitCountChanged(int prev, int next)
        {
            RefreshMyHits();
        }

        private void OnSpoonMaterialChanged(Enzeun.SO.SpoonMaterial prev, Enzeun.SO.SpoonMaterial next)
        {
            RefreshSpoon();
            RefreshBoss();
        }

        private void OnMatchStateChanged(MatchState prev, MatchState next)
        {
            // 결과 화면이 뜨면 HUD는 숨긴다.
            _root.SetActive(next == MatchState.Normal);
        }

        #endregion

        #region Boss

        [BoxGroup("보스"), SerializeField, Required, LabelText("HUD 루트")]
        private GameObject _root;

        [BoxGroup("보스"), SerializeField, Required, LabelText("이름")]
        private LocalizeStringEvent _bossName;

        [BoxGroup("보스"), SerializeField, Required, LabelText("체력 바 (Filled)")]
        private Image _bossHpFill;

        [BoxGroup("보스"), SerializeField, Required, LabelText("남은 숟가락질 {0}")]
        private LocalizeStringEvent _remainingHits;

        [BoxGroup("보스"), SerializeField, Required, LabelText("팀 숟가락질 {0}")]
        private LocalizeStringEvent _totalHits;

        private void RefreshBoss()
        {
            _bossHpFill.fillAmount = (float)_boss.Hp / _boss.MaxHp;

            // 남은 체력을 지금 내 숟가락 1타 데미지로 나눈 값. 그로기·약점 배율은 넣지 않는다.
            int damage = Mathf.Max(1, _spoon.Damage);
            int remaining = Mathf.CeilToInt((float)_boss.Hp / damage);
            SetArgument(_remainingHits, remaining);
        }

        private void RefreshTotalHits()
        {
            SetArgument(_totalHits, _boss.TotalHits);
        }

        #endregion

        #region Player

        [BoxGroup("플레이어"), SerializeField, Required, LabelText("체력 바 (Filled)")]
        private Image _playerHpFill;

        [BoxGroup("플레이어"), SerializeField, Required, LabelText("내 숟가락질 {0}")]
        private LocalizeStringEvent _myHits;

        [BoxGroup("플레이어"), SerializeField, Required, LabelText("숟가락 이름 (재질별 키)")]
        private LocalizeStringEvent _spoonName;

        [BoxGroup("플레이어"), SerializeField, LabelText("재질별 이름 키 (Spoon 테이블, 흙~금 순서)")]
        private string[] _spoonNameKeys = { "spoon.dirt.name", "spoon.bronze.name", "spoon.iron.name", "spoon.silver.name", "spoon.gold.name" };

        private void RefreshPlayerHp()
        {
            _playerHpFill.fillAmount = (float)_player.Health.Hp / _player.Health.MaxHp;
        }

        private void RefreshMyHits()
        {
            SetArgument(_myHits, _attack.HitCount);
        }

        private void RefreshSpoon()
        {
            // SpoonMaterial은 None=0, Dirt=1부터라 1을 뺀 값이 키 순서다.
            int index = (int)_spoon.Material - 1;
            if (index < 0 || index >= _spoonNameKeys.Length)
            {
                return;
            }

            _spoonName.StringReference.SetReference("Spoon", _spoonNameKeys[index]);
        }

        #endregion

        #region Popup

        [BoxGroup("알림"), SerializeField, Required, LabelText("알림 그룹")]
        private CanvasGroup _popupGroup;

        [BoxGroup("알림"), SerializeField, Required, LabelText("알림 문구")]
        private LocalizeStringEvent _popup;

        [BoxGroup("알림 (임시)"), SerializeField, LabelText("보이는 시간(초)"), MinValue(0f)]
        private float _popupHold = 0.8f;

        private Sequence _popupTween;

        private void OnParrySuccessCountChanged(int prev, int next)
        {
            ShowPopup("combat.parry.success");
        }

        private void OnBossStateChanged(BossState prev, BossState next)
        {
            if (next == BossState.Groggy)
            {
                ShowPopup("combat.boss.groggy");
            }
        }

        private void OnPlayerDownChanged(bool prev, bool next)
        {
            if (next)
            {
                ShowPopup("combat.player.down");
            }
        }

        private void OnReviveProgressChanged(int prev, int next)
        {
            // 부활 진행은 쓰러진 본인 화면에 표시하지 않는다. 동료 화면 표시는 2주차.
        }

        private void ShowPopup(string key)
        {
            _popup.StringReference.SetReference("Combat", key);

            if (_popupTween != null && _popupTween.IsActive())
            {
                _popupTween.Kill();
            }

            RectTransform rect = (RectTransform)_popupGroup.transform;
            rect.localScale = Vector3.one * 1.4f;
            _popupGroup.alpha = 1f;
            _popupTween = DOTween.Sequence()
                .Append(rect.DOScale(1f, 0.15f).SetEase(Ease.OutBack))
                .AppendInterval(_popupHold)
                .Append(_popupGroup.DOFade(0f, 0.3f))
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        #endregion

        #region Util

        private static void SetArgument(LocalizeStringEvent target, int value)
        {
            target.StringReference.Arguments = new object[] { value };
            target.RefreshString();
        }

        #endregion
    }
}
