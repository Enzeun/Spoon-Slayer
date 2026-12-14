using Enzeun.SO;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Enzeun.Runtime
{
    /// <summary>
    /// 스킬 트리에서 연 칸을 실제 능력치로 바꾼 값. 내 플레이어만 쓴다(남의 것은 네트워크로 받은 값만 본다).
    /// </summary>
    public readonly struct PlayerStats
    {
        /// <summary>1타 데미지에 더하는 값.</summary>
        public int HitDamageBonus { get; }

        /// <summary>자동 공격 초당 타수. 0이면 없음.</summary>
        public float AutoAttackRate { get; }

        /// <summary>약점 부위 데미지에 더하는 비율(0.2 = +20%).</summary>
        public float WeakpointBonus { get; }

        /// <summary>패링 1번에 쌓이는 그로기 배율(1.1 = +10%).</summary>
        public float GroggyGainMultiplier { get; }

        /// <summary>그로기 시간에 더하는 초. 보스는 파티 중 가장 큰 값을 쓴다.</summary>
        public float GroggyDurationBonus { get; }

        /// <summary>그로기 중 내가 주는 데미지에 더하는 비율.</summary>
        public float GroggyDamageBonus { get; }

        public int MaxHpBonus { get; }

        /// <summary>날아간 뒤 일어나는 최대 시간 배율(0.9 = −10%).</summary>
        public float RecoverTimeMultiplier { get; }

        /// <summary>내가 동료를 살릴 때 줄여 주는 필요 타수.</summary>
        public int ReviveHitReduction { get; }

        /// <summary>그로기 지속 칸 단계(네트워크로 보내는 값).</summary>
        public int GroggyDurationLevel { get; }

        /// <summary>점프 높이 배율(1.15 = +15%). 드래곤 꼬리 휩쓸기 대응(2026-12-12).</summary>
        public float JumpHeightMultiplier { get; }

        /// <summary>패링할 수 없는 공격(회피·꼬리·브레스) 피해 감소 비율(0.15 = −15%). 불바다 즉사에는 안 통한다.</summary>
        public float HazardResist { get; }

        /// <summary>급강하를 받아칠 때 그로기에 더하는 비율(0.3 = +30%).</summary>
        public float DiveCounterBonus { get; }

        /// <summary>날아가는 힘 배율(1.2 = +20%). 웃음용 강화(GDD 병맛 가지 후보).</summary>
        public float FlingMultiplier { get; }

        /// <summary>걷기·달리기 속도 배율(1.05 = +5%). 2026-12-15 추가.</summary>
        public float MoveSpeedMultiplier { get; }

        public PlayerStats(int hitDamageBonus, float autoAttackRate, float weakpointBonus, float groggyGainMultiplier,
            float groggyDurationBonus, float groggyDamageBonus, int maxHpBonus, float recoverTimeMultiplier,
            int reviveHitReduction, int groggyDurationLevel, float jumpHeightMultiplier, float hazardResist,
            float diveCounterBonus, float flingMultiplier, float moveSpeedMultiplier)
        {
            MoveSpeedMultiplier = moveSpeedMultiplier;
            JumpHeightMultiplier = jumpHeightMultiplier;
            HazardResist = hazardResist;
            DiveCounterBonus = diveCounterBonus;
            FlingMultiplier = flingMultiplier;
            HitDamageBonus = hitDamageBonus;
            AutoAttackRate = autoAttackRate;
            WeakpointBonus = weakpointBonus;
            GroggyGainMultiplier = groggyGainMultiplier;
            GroggyDurationBonus = groggyDurationBonus;
            GroggyDamageBonus = groggyDamageBonus;
            MaxHpBonus = maxHpBonus;
            RecoverTimeMultiplier = recoverTimeMultiplier;
            ReviveHitReduction = reviveHitReduction;
            GroggyDurationLevel = groggyDurationLevel;
        }

        /// <summary>
        /// 저장된 성장 기록으로 능력치를 계산한다. 칸마다 "단계 × 1단계 효과량".
        /// </summary>
        public static PlayerStats FromProgress(SkillTreeData tree)
        {
            if (tree == null)
            {
                return new PlayerStats(0, 0f, 0f, 1f, 0f, 0f, 0, 1f, 0, 0, 1f, 0f, 0f, 1f, 1f);
            }

            int damage = 0;
            float auto = 0f;
            float weak = 0f;
            float groggyGain = 1f;
            float groggyTime = 0f;
            float groggyDamage = 0f;
            int hp = 0;
            float recover = 1f;
            int revive = 0;
            int groggyTimeLevel = 0;
            float jump = 1f;
            float resist = 0f;
            float diveCounter = 0f;
            float fling = 1f;
            float move = 1f;

            var nodes = tree.Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                SkillNode node = nodes[i];
                int level = PlayerProgress.GetLevel(node.Id);
                if (level <= 0)
                {
                    continue;
                }

                float value = node.ValuePerLevel * level;
                switch (node.Stat)
                {
                    case SkillStat.HitDamage:
                        damage += Mathf.RoundToInt(value);
                        break;
                    case SkillStat.AutoAttack:
                        auto = Mathf.Max(auto, tree.GetAutoAttackRate(level));
                        break;
                    case SkillStat.WeakpointDamage:
                        weak += value;
                        break;
                    case SkillStat.GroggyGain:
                        groggyGain += value;
                        break;
                    case SkillStat.GroggyDuration:
                        groggyTime += value;
                        groggyTimeLevel += level;
                        break;
                    case SkillStat.GroggyDamage:
                        groggyDamage += value;
                        break;
                    case SkillStat.MaxHp:
                        hp += Mathf.RoundToInt(value);
                        break;
                    case SkillStat.FastRecover:
                        recover -= value;
                        break;
                    case SkillStat.ReviveHits:
                        revive += Mathf.RoundToInt(value);
                        break;
                    case SkillStat.JumpHeight:
                        jump += value;
                        break;
                    case SkillStat.HazardResist:
                        resist += value;
                        break;
                    case SkillStat.DiveCounter:
                        diveCounter += value;
                        break;
                    case SkillStat.FlingDistance:
                        fling += value;
                        break;
                    case SkillStat.MoveSpeed:
                        move += value;
                        break;
                }
            }

            return new PlayerStats(damage, auto, weak, groggyGain, groggyTime, groggyDamage, hp,
                Mathf.Clamp(recover, 0.2f, 1f), revive, groggyTimeLevel, jump, Mathf.Clamp(resist, 0f, 0.8f), diveCounter, fling, move);
        }
    }

    /// <summary>
    /// 플레이어 프리팹에 붙어 내 성장 능력치(<see cref="Stats"/>)를 들고 있는다. 판이 시작될 때 한 번 계산한다
    /// (판 도중에는 강화할 수 없으므로 다시 계산하지 않는다. 강화는 대기실에서 한다).
    /// 남의 플레이어에서는 값을 쓰지 않는다(그 사람 컴퓨터가 계산해 결과만 보낸다).
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class PlayerGrowth : MonoBehaviour
    {
        #region Growth

        [SerializeField, Required, LabelText("스킬 트리")]
        private SkillTreeData _tree;

        public SkillTreeData Tree => _tree;

        [ShowInInspector, ReadOnly, LabelText("능력치")]
        public PlayerStats Stats { get; private set; }

        private void Awake()
        {
            Stats = PlayerStats.FromProgress(_tree);

            // 점프 높이·이동 속도는 이동 컴포넌트가 직접 쓰므로 여기서 넘겨 준다.
            PlayerMotor motor = GetComponent<PlayerMotor>();
            if (motor != null)
            {
                motor.SetJumpHeightMultiplier(Stats.JumpHeightMultiplier);
                motor.SetMoveSpeedMultiplier(Stats.MoveSpeedMultiplier);
            }
        }

        #endregion
    }
}
