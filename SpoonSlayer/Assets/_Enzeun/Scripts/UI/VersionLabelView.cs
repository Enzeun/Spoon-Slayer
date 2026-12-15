using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 첫 화면 구석의 버전 표시("데모 v0.1"). 피드백을 받을 때 어느 빌드인지 구분하려고 둔다.
    /// 버전 값은 Player Settings의 Version(Application.version). 정식 출시 전에는 0.1로 고정한다(2026-12-15 사용자 결정).
    /// </summary>
    public class VersionLabelView : MonoBehaviour
    {
        #region Version

        [SerializeField, Required, LabelText("문구")]
        private TMP_Text _text;

        [SerializeField, LabelText("서식 ({0} = 버전)")]
        private LocalizedString _format = new LocalizedString("UI", "ui.menu.version");

        private void OnEnable()
        {
            _format.Arguments = new object[] { Application.version };
            _format.StringChanged += OnStringChanged;
        }

        private void OnDisable()
        {
            _format.StringChanged -= OnStringChanged;
        }

        private void OnStringChanged(string value)
        {
            _text.text = value;
        }

        #endregion
    }
}
