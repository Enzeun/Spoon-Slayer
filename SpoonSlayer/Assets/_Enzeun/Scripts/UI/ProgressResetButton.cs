using System.Threading;
using Cysharp.Threading.Tasks;
using Enzeun.SO;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 첫 화면의 "진행도 삭제" 버튼. 강화·조각·보스 처치 기록(PlayerProgress 저장 파일)을 처음 상태로 되돌린다.
    /// 실수로 지우지 않게 두 번 눌러야 한다: 첫 클릭은 확인 문구로 바뀌고, 정해진 시간 안에 한 번 더 누르면 지운다.
    /// 세션 밖(첫 화면)에만 두므로 다른 플레이어에게 영향이 없다.
    /// </summary>
    public class ProgressResetButton : MonoBehaviour
    {
        #region ProgressReset

        [BoxGroup("화면"), SerializeField, Required, LabelText("버튼")]
        private Button _button;

        [BoxGroup("화면"), SerializeField, Required, LabelText("버튼 문구")]
        private TMP_Text _text;

        [BoxGroup("수치"), SerializeField, LabelText("확인 대기 시간 (초)"), MinValue(0.5f)]
        private float _confirmSeconds = 3f;

        [BoxGroup("수치"), SerializeField, LabelText("완료 문구 표시 시간 (초)"), MinValue(0.5f)]
        private float _doneSeconds = 2f;

        [BoxGroup("문구"), SerializeField, LabelText("기본")]
        private LocalizedString _idleString = new LocalizedString("UI", "ui.menu.resetprogress");

        [BoxGroup("문구"), SerializeField, LabelText("확인 요청")]
        private LocalizedString _confirmString = new LocalizedString("UI", "ui.menu.resetprogress.confirm");

        [BoxGroup("문구"), SerializeField, LabelText("지움")]
        private LocalizedString _doneString = new LocalizedString("UI", "ui.menu.resetprogress.done");

        private enum ResetStep
        {
            Normal,
            Confirm,
            Done,
        }

        [ShowInInspector, ReadOnly, LabelText("단계")]
        private ResetStep _step;

        private CancellationTokenSource _cts;

        private void OnEnable()
        {
            _button.onClick.AddListener(OnClicked);
            _idleString.StringChanged += OnIdleChanged;
            _confirmString.StringChanged += OnConfirmChanged;
            _doneString.StringChanged += OnDoneChanged;
            SetStep(ResetStep.Normal);
        }

        private void OnDisable()
        {
            _button.onClick.RemoveListener(OnClicked);
            _idleString.StringChanged -= OnIdleChanged;
            _confirmString.StringChanged -= OnConfirmChanged;
            _doneString.StringChanged -= OnDoneChanged;
            CancelWait();
        }

        private void OnClicked()
        {
            if (_step == ResetStep.Confirm)
            {
                ResetProgress();
                SetStep(ResetStep.Done);
                WaitThenIdleAsync(_doneSeconds).Forget();
                return;
            }

            SetStep(ResetStep.Confirm);
            WaitThenIdleAsync(_confirmSeconds).Forget();
        }

        private static void ResetProgress()
        {
            PlayerProgress.ResetAll();
            SpoonProgress.Carry(SpoonMaterial.None);
            // 고른 보스가 다시 잠긴 보스를 가리키지 않게 첫 보스로 돌린다.
            RoomSettings.SetSelectedBoss(0);
#if UNITY_EDITOR
            Debug.Log("[ProgressResetButton] : 진행도를 지웠습니다.");
#endif
        }

        private async UniTaskVoid WaitThenIdleAsync(float seconds)
        {
            CancelWait();
            _cts = new CancellationTokenSource();
            CancellationToken ct = _cts.Token;
            bool canceled = await UniTask.Delay(System.TimeSpan.FromSeconds(seconds), cancellationToken: ct).SuppressCancellationThrow();
            if (canceled)
            {
                return;
            }

            SetStep(ResetStep.Normal);
        }

        private void CancelWait()
        {
            if (_cts == null)
            {
                return;
            }

            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
        }

        private void SetStep(ResetStep step)
        {
            _step = step;
            switch (step)
            {
                case ResetStep.Confirm:
                    _text.text = _confirmString.GetLocalizedString();
                    break;
                case ResetStep.Done:
                    _text.text = _doneString.GetLocalizedString();
                    break;
                default:
                    _text.text = _idleString.GetLocalizedString();
                    break;
            }

            // 지운 직후에는 잠깐 못 누르게 해서 연타로 다시 확인 단계에 들어가지 않게 한다.
            _button.interactable = step != ResetStep.Done;
        }

        private void OnIdleChanged(string value)
        {
            if (_step == ResetStep.Normal)
            {
                _text.text = value;
            }
        }

        private void OnConfirmChanged(string value)
        {
            if (_step == ResetStep.Confirm)
            {
                _text.text = value;
            }
        }

        private void OnDoneChanged(string value)
        {
            if (_step == ResetStep.Done)
            {
                _text.text = value;
            }
        }

        #endregion
    }
}
