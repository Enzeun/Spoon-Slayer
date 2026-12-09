using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 보스 몸의 때릴 수 있는 부위. 콜라이더와 같은 오브젝트에 붙인다.
    /// 부위 약점(GDD 제안: 새끼발가락)은 데미지 배율로 표현한다. 확정 전이라 기본값은 1이다.
    /// </summary>
    public class BossHitbox : MonoBehaviour
    {
        #region Hitbox

        [SerializeField, Required, LabelText("보스")]
        private BossController _boss;

        [SerializeField, LabelText("부위 이름 (디버그용)")]
        private string _partName;

        [SerializeField, LabelText("데미지 배율 (약점 제안)"), MinValue(0f)]
        private float _damageMultiplier = 1f;

        public BossController Boss => _boss;
        public string PartName => _partName;
        public float DamageMultiplier => _damageMultiplier;

        #endregion
    }
}
