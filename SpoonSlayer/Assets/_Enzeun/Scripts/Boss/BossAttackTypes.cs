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
        /// <summary>발 구르기 여러 번 연속. 전부 패링해야 그로기.</summary>
        Combo,
        /// <summary>발을 반쯤 내렸다 다시 올리는 속임 동작 뒤 엇박으로 내려찍기. 패링 가능.</summary>
        OffBeat,
        /// <summary>빨간 빛, 넓은 범위. 패링 불가, 범위 밖으로 도망가야 한다. 그로기 없음.</summary>
        Escape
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

        /// <summary>패링할 수 있는지. false면 범위 안은 무조건 날아간다.</summary>
        public bool IsParryable;

        /// <summary>내려찍는 다리 번호(BossStompPattern의 다리 목록 기준).</summary>
        public byte LegIndex;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref LegIndex);
            serializer.SerializeValue(ref ImpactTime);
            serializer.SerializeValue(ref WarnDuration);
            serializer.SerializeValue(ref FeintDuration);
            serializer.SerializeValue(ref Radius);
            serializer.SerializeValue(ref IsParryable);
        }
    }
}
