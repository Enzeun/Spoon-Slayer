using DG.Tweening;
using Enzeun.SO;
using MoreMountains.Feedbacks;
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
    /// 내 플레이어는 네트워크로 생성되므로, <see cref="PlayerCombatant.LocalChanged"/>를 보고 생길 때 연결한다.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        #region Bind

        [BoxGroup("대상"), SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [BoxGroup("대상"), SerializeField, Required, LabelText("판")]
        private MatchManager _match;

        [ShowInInspector, ReadOnly, LabelText("연결된 내 플레이어")]
        private PlayerCombatant _player;

        private bool _isStarted;

        private void OnEnable()
        {
            _boss.HpChanged += OnBossHpChanged;
            _boss.TotalHitsChanged += OnTotalHitsChanged;
            _boss.StateChanged += OnBossStateChanged;
            _boss.GroggyChanged += OnGroggyChanged;
            _boss.EnragedChanged += OnEnragedChanged;
            _boss.DataResolved += OnBossDataResolved;
            _boss.PhaseChanged += OnBossPhaseChanged;
            _match.StateChanged += OnMatchStateChanged;
            _stomp.ParryBlamed += OnParryBlamed;
            PlayerCombatant.LocalChanged += OnLocalPlayerChanged;
            BindPlayer(PlayerCombatant.Local);
        }

        private void OnDisable()
        {
            _boss.HpChanged -= OnBossHpChanged;
            _boss.TotalHitsChanged -= OnTotalHitsChanged;
            _boss.StateChanged -= OnBossStateChanged;
            _boss.GroggyChanged -= OnGroggyChanged;
            _boss.EnragedChanged -= OnEnragedChanged;
            _boss.DataResolved -= OnBossDataResolved;
            _boss.PhaseChanged -= OnBossPhaseChanged;
            _match.StateChanged -= OnMatchStateChanged;
            _stomp.ParryBlamed -= OnParryBlamed;
            PlayerCombatant.LocalChanged -= OnLocalPlayerChanged;
            BindPlayer(null);
        }

        private void Start()
        {
            // 다른 컴포넌트의 Awake 초기화가 끝난 뒤 현재 값으로 한 번 그린다.
            _isStarted = true;
            _bossName.StringReference = _boss.Data.DisplayName;
            RefreshAll();
            _popupGroup.alpha = 0f;
            _blameGroup.alpha = 0f;
            if (_bossLineGroup != null)
            {
                _bossLineGroup.alpha = 0f;
            }

            ShowBossLine(_boss.Data.IntroLine, _introLineDelay);
        }

        /// <summary>변형 보스(같은 씬을 쓰는 다른 보스)면 접속 직후 이름이 바뀐다.</summary>
        private void OnBossDataResolved(BossData data)
        {
            _bossName.StringReference = data.DisplayName;
        }

        private void OnLocalPlayerChanged(PlayerCombatant prev, PlayerCombatant next)
        {
            BindPlayer(next);
        }

        /// <summary>
        /// 내 플레이어 이벤트를 옮겨 단다. 이전 플레이어 구독은 반드시 풀어 대칭을 맞춘다.
        /// </summary>
        private void BindPlayer(PlayerCombatant next)
        {
            if (_player == next)
            {
                return;
            }

            if (_player != null)
            {
                _player.Health.HpChanged -= OnPlayerHpChanged;
                _player.Health.DownChanged -= OnPlayerDownChanged;
                _player.ParrySuccessCountChanged -= OnParrySuccessCountChanged;
                _player.ReviveProgressChanged -= OnReviveProgressChanged;
                _player.Spoon.MaterialChanged -= OnSpoonMaterialChanged;
                _player.Attack.HitCountChanged -= OnMyHitCountChanged;
            }

            _player = next;

            if (_player != null)
            {
                _player.Health.HpChanged += OnPlayerHpChanged;
                _player.Health.DownChanged += OnPlayerDownChanged;
                _player.ParrySuccessCountChanged += OnParrySuccessCountChanged;
                _player.ReviveProgressChanged += OnReviveProgressChanged;
                _player.Spoon.MaterialChanged += OnSpoonMaterialChanged;
                _player.Attack.HitCountChanged += OnMyHitCountChanged;
            }

            // Start 전에는 Localize 컴포넌트가 준비되지 않았을 수 있어 Start에서 한 번에 그린다.
            if (_isStarted)
            {
                RefreshAll();
            }
        }

        private void RefreshAll()
        {
            RefreshBoss();
            RefreshTotalHits();
            RefreshPlayerHp();
            RefreshMyHits();
            RefreshSpoon();
            RefreshGroggy();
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

            // 남은 체력을 지금 내 1타 데미지(성장 포함)로 나눈 값. 그로기·약점 배율은 넣지 않는다.
            // 내 플레이어가 아직 없으면 1로 센다.
            int damage = 1;
            if (_player != null)
            {
                damage = Mathf.Max(1, _player.Attack.BaseDamage);
            }

            int remaining = Mathf.CeilToInt((float)_boss.Hp / damage);
            SetArgument(_remainingHits, remaining);
        }

        private void RefreshTotalHits()
        {
            SetArgument(_totalHits, _boss.TotalHits);
        }

        #endregion

        #region Groggy

        [BoxGroup("그로기 수치"), SerializeField, Required, LabelText("그로기 바 (Filled)")]
        private Image _groggyFill;

        [BoxGroup("그로기 수치"), SerializeField, LabelText("쌓이는 중 색")]
        private Color _groggyColor = new Color(1f, 0.78f, 0.2f);

        [BoxGroup("그로기 수치"), SerializeField, LabelText("그로기 중 색")]
        private Color _groggyActiveColor = new Color(1f, 0.35f, 0.15f);

        private void OnGroggyChanged(float prev, float next)
        {
            RefreshGroggy();
        }

        private void RefreshGroggy()
        {
            // 그로기 중에는 바를 가득 채운 채 색만 바꾼다(끝나면 0으로 돌아간다).
            bool isGroggy = _boss.State == BossState.Groggy;
            _groggyFill.fillAmount = isGroggy ? 1f : _boss.Groggy / _boss.GroggyMax;
            _groggyFill.color = isGroggy ? _groggyActiveColor : _groggyColor;
        }

        private void OnEnragedChanged(bool prev, bool next)
        {
            if (next)
            {
                ShowPopup("combat.boss.enrage");
            }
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
            if (_player == null)
            {
                _playerHpFill.fillAmount = 1f;
                return;
            }

            _playerHpFill.fillAmount = (float)_player.Health.Hp / _player.Health.MaxHp;
        }

        private void RefreshMyHits()
        {
            int hits = 0;
            if (_player != null)
            {
                hits = _player.Attack.HitCount;
            }

            SetArgument(_myHits, hits);
        }

        private void RefreshSpoon()
        {
            if (_player == null)
            {
                return;
            }

            // SpoonMaterial은 None=0, Dirt=1부터라 1을 뺀 값이 키 순서다.
            int index = (int)_player.Spoon.Material - 1;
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

            RefreshGroggy();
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

        #region Blame

        [BoxGroup("실패 범인 (제안)"), SerializeField, Required, LabelText("패링 판정")]
        private BossStompPattern _stomp;

        [BoxGroup("실패 범인 (제안)"), SerializeField, Required, LabelText("범인 그룹")]
        private CanvasGroup _blameGroup;

        [BoxGroup("실패 범인 (제안)"), SerializeField, Required, LabelText("실패 문구 {0} (패링 실패마다)")]
        private LocalizeStringEvent _blame;

        [BoxGroup("실패 범인 (제안)"), SerializeField, LabelText("보이는 시간(초)"), MinValue(0f)]
        private float _blameHold = 1.6f;

        [BoxGroup("실패 범인 (제안)"), SerializeField, LabelText("뜰 때 피드백 (Feel)")]
        private MMF_Player _blameFeedbacks;

        private Sequence _blameTween;

        private void OnParryBlamed(ulong[] failedClientIds)
        {
            // 이름은 사람마다 다른 값이라 목록만 쉼표로 잇고, 문장은 Smart String {0} 하나로 만든다.
            string[] names = new string[failedClientIds.Length];
            for (int i = 0; i < failedClientIds.Length; i++)
            {
                names[i] = PlayerNetwork.FindDisplayName(failedClientIds[i]);
            }

            // 문구 오브젝트는 꺼진 채 저장돼 있다. 인자 없이 켜지면 Smart String 서식 에러가 나므로 인자를 넣은 뒤 켠다.
            _blame.StringReference.Arguments = new object[] { string.Join(", ", names) };
            _blame.gameObject.SetActive(true);
            _blame.RefreshString();

            if (_blameFeedbacks != null)
            {
                _blameFeedbacks.PlayFeedbacks();
            }

            if (_blameTween != null && _blameTween.IsActive())
            {
                _blameTween.Kill();
            }

            RectTransform rect = (RectTransform)_blameGroup.transform;
            rect.localScale = Vector3.one * 1.6f;
            _blameGroup.alpha = 1f;
            _blameTween = DOTween.Sequence()
                .Append(rect.DOScale(1f, 0.2f).SetEase(Ease.OutBack))
                .Join(rect.DOShakeAnchorPos(0.4f, 12f, 20))
                .AppendInterval(_blameHold)
                .Append(_blameGroup.DOFade(0f, 0.3f))
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        #endregion

        #region BossLine

        [BoxGroup("보스 대사 (선택)"), SerializeField, LabelText("대사 그룹")]
        private CanvasGroup _bossLineGroup;

        [BoxGroup("보스 대사 (선택)"), SerializeField, LabelText("대사 문구")]
        private LocalizeStringEvent _bossLine;

        [BoxGroup("보스 대사 (선택)"), SerializeField, LabelText("등장 대사까지(초)"), MinValue(0f)]
        private float _introLineDelay = 1.5f;

        [BoxGroup("보스 대사 (선택)"), SerializeField, LabelText("보이는 시간(초)"), MinValue(0f)]
        private float _bossLineHold = 3.5f;

        private Sequence _bossLineTween;

        private void OnBossPhaseChanged(int prev, int next)
        {
            if (next >= 2)
            {
                ShowBossLine(_boss.Data.PhaseTwoLine, 0f);
            }
        }

        /// <summary>
        /// 보스 대사를 화면 아래에 잠깐 띄운다. 보스는 진지하게 연기한다(GDD 톤). 대사가 비어 있거나 UI가 없으면 아무것도 안 한다.
        /// </summary>
        private void ShowBossLine(UnityEngine.Localization.LocalizedString line, float delay)
        {
            if (_bossLine == null || _bossLineGroup == null || line == null || line.IsEmpty)
            {
                return;
            }

            if (_bossLineTween != null && _bossLineTween.IsActive())
            {
                _bossLineTween.Kill();
            }

            _bossLine.StringReference = line;
            _bossLine.gameObject.SetActive(true);
            _bossLineGroup.alpha = 0f;
            _bossLineTween = DOTween.Sequence()
                .AppendInterval(delay)
                .Append(_bossLineGroup.DOFade(1f, 0.4f))
                .AppendInterval(_bossLineHold)
                .Append(_bossLineGroup.DOFade(0f, 0.6f))
                .SetLink(gameObject);
        }

        #endregion

        #region Util

        /// <summary>
        /// 숫자 인자를 넣고 다시 그린다. 값이 같으면 건너뛴다(보스 타격마다 불려서 Smart String 서식 비용을 줄인다).
        /// </summary>
        private static void SetArgument(LocalizeStringEvent target, int value)
        {
            var arguments = target.StringReference.Arguments;
            if (arguments != null && arguments.Count == 1 && arguments[0] is int current && current == value)
            {
                return;
            }

            target.StringReference.Arguments = new object[] { value };
            target.RefreshString();
        }

        #endregion
    }
}
