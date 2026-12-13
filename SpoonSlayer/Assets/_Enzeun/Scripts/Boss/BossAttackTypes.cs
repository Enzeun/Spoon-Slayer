using System;
using Sirenix.OdinInspector;
using Unity.Netcode;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 내려찍기에 쓰는 다리 하나. 다리를 위아래로 움직이고, 충돌 지점은 발바닥 중심(땅 높이)에 둔다.
    /// </summary>
    [Serializable]
    public class BossLeg
    {
        [SerializeField, Required, LabelText("다리")]
        private Transform _leg;

        [SerializeField, Required, LabelText("충돌 지점 (발바닥 중심)")]
        private Transform _impactPoint;

        public Transform Leg => _leg;
        public Transform ImpactPoint => _impactPoint;
    }

    /// <summary>
    /// 보스 공격 패턴 종류.
    /// </summary>
    public enum BossAttackPattern
    {
        None,
        /// <summary>발 구르기 1번. 패링 가능.</summary>
        Stomp,
        /// <summary>발 구르기 여러 번 연속. 패링한 만큼 그로기 수치가 쌓인다.</summary>
        Combo,
        /// <summary>발을 반쯤 내렸다 다시 올리는 속임 동작 뒤 엇박으로 내려찍기. 패링 가능.</summary>
        OffBeat,
        /// <summary>빨간 빛, 넓은 범위. 패링 불가, 범위 밖으로 도망가야 한다. 그로기 없음.</summary>
        Escape,
        /// <summary>(드래곤) 꼬리 휩쓸기. 보스 주변 원. 충돌 순간 공중에 떠 있으면(점프) 피한다. 패링 불가.</summary>
        Sweep,
        /// <summary>(드래곤) 브레스. 플레이어 한 명이 있던 자리를 태운다. 범위 밖으로 도망가야 한다. 패링 불가.</summary>
        Breath,
        /// <summary>(드래곤 2페이즈) 급강하. 플레이어 한 명이 있던 자리로 내리꽂는다. 패링 가능, 그로기가 크게 쌓인다.</summary>
        Dive,
        /// <summary>(드래곤, 코리안 전용) 하늘 불바다. 엄폐물 뒤에 숨지 못하면 즉시 다운.</summary>
        Wipe
    }

    /// <summary>
    /// 내려찍기 한 번의 타이밍. 호스트가 정해 모두에게 보낸다.
    /// 시간 순서: (속임 동작 FeintDuration) → 빛 켜짐(충돌 WarnDuration초 전) → 충돌.
    /// </summary>
    public struct BossStrike : INetworkSerializable
    {
        /// <summary>충돌 시각(서버 시간).</summary>
        public double ImpactTime;

        /// <summary>빛이 켜진 뒤 충돌까지(초). 패링 가능한 공격은 판정 창과 같다.</summary>
        public float WarnDuration;

        /// <summary>빛이 켜지기 직전의 속임 동작 시간(초). 0이면 없음.</summary>
        public float FeintDuration;

        /// <summary>충격 반경(m).</summary>
        public float Radius;

        /// <summary>패링할 수 있는지. false면 범위 안은 날아간다(꼬리는 점프, 불바다는 엄폐로 피함).</summary>
        public bool IsParryable;

        /// <summary>공격 종류. 몸 연출과 판정 방식(점프 회피·엄폐)을 정한다.</summary>
        public BossAttackPattern Pattern;

        /// <summary>공격 지점 번호(BossBody 기준: 바위 거인은 다리, 드래곤은 앞발).</summary>
        public byte PointIndex;

        /// <summary>목표 위치(브레스·급강하가 노리는 플레이어 자리). 안 쓰는 공격은 0.</summary>
        public Vector3 TargetPosition;

        /// <summary>패링 성공 시 그로기 배율(급강하 등). 1이면 기본.</summary>
        public float GroggyMultiplier;

        /// <summary>충돌 뒤 늦은 입력 허용(초). 난이도마다 다르다.</summary>
        public float LateGrace;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Pattern);
            serializer.SerializeValue(ref PointIndex);
            serializer.SerializeValue(ref TargetPosition);
            serializer.SerializeValue(ref GroggyMultiplier);
            serializer.SerializeValue(ref LateGrace);
            serializer.SerializeValue(ref ImpactTime);
            serializer.SerializeValue(ref WarnDuration);
            serializer.SerializeValue(ref FeintDuration);
            serializer.SerializeValue(ref Radius);
            serializer.SerializeValue(ref IsParryable);
        }
    }
}
