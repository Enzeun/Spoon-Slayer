using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 첫 판 조작 힌트. 게임을 켜고 처음 들어간 판에서만 잠깐 보이고 사라진다.
    /// 기본 조작(숟가락질·패링·메뉴)만 알려 준다. 무릎 꿇기·부활·볼링은 스스로 알아내도록 일부러 쓰지 않는다.
    /// 문구는 Localize String Event(키 ui.hud.controls)가 맡는다.
    /// </summary>
    public class ControlsHintView : MonoBehaviour
    {
        #region Hint

        [BoxGroup("화면"), SerializeField, Required, LabelText("힌트 묶음")]
        private CanvasGroup _group;

        [BoxGroup("연출"), SerializeField, LabelText("보이는 시간(초)"), MinValue(0f)]
        private float _holdSeconds = 8f;

        [BoxGroup("연출"), SerializeField, LabelText("사라지는 시간(초)"), MinValue(0f)]
        private float _fadeSeconds = 1f;

        private static bool _wasShown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _wasShown = false;
        }

        private void Start()
        {
            if (_wasShown)
            {
                _group.gameObject.SetActive(false);
                return;
            }

            _wasShown = true;
            _group.gameObject.SetActive(true);
            _group.alpha = 1f;
            _group.DOFade(0f, _fadeSeconds)
                .SetDelay(_holdSeconds)
                .OnComplete(OnFaded)
                .SetLink(gameObject);
        }

        private void OnFaded()
        {
            _group.gameObject.SetActive(false);
        }

        #endregion
    }
}
