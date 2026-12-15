using StatSystem;

namespace AimCombat.Core.Combat
{
    /// <summary>한 번의 피해 계산에 들어가는 값. 사격은 Shot 으로 만들고 해당하는 항목만 채운다.</summary>
    public struct DamageInput
    {
        /// <summary>기본 공격력.</summary>
        public Fixed Attack;
        /// <summary>공격력 증가 % 합계. 0.2 = 20%.</summary>
        public Fixed AttackUpSum;
        /// <summary>대상 방어력. 0 밑으로 내려가지 않는다.</summary>
        public Fixed Defense;
        /// <summary>무기 계수. 한 발(산탄형은 탄알 하나)이 공격력의 몇 배를 주는지.</summary>
        public Fixed WeaponCoefficient;
        public Fixed SkillCoefficient;
        /// <summary>사격이면 true. 약점, 적정 사거리, 차지는 사격에만 붙는다.</summary>
        public bool IsWeaponShot;
        public bool Critical;
        /// <summary>치명 항목을 올리는 버프 합계. 치명일 때만 더한다.</summary>
        public Fixed CritBonusUp;
        public bool WeakPoint;
        /// <summary>약점 항목을 올리는 버프 합계. 약점에 맞았을 때만 더한다.</summary>
        public Fixed WeakPointBonusUp;
        public bool InEffectiveRange;
        /// <summary>피해가 들어가는 순간 강화 상태인지(SPEC 3.2).</summary>
        public bool Enhanced;
        /// <summary>충전량 0~1. 차지형이 아니면 0.</summary>
        public Fixed Charge;
        /// <summary>대상의 받는 피해 증가 디버프 합계.</summary>
        public Fixed DamageTakenUpSum;
        /// <summary>공격자의 주는 피해 증가 버프 합계. 받는 피해 증가와 따로 곱한다(SPEC 3.1 5번).</summary>
        public Fixed DamageUpSum;
        /// <summary>스킬 피해를 약점(코어) 명중으로 친다. 사격이 아니어도 약점 항목이 붙는다.</summary>
        public bool SkillCoreHit;

        public static DamageInput Shot(Fixed attack, Fixed weaponCoefficient)
        {
            return new DamageInput
            {
                Attack = attack,
                WeaponCoefficient = weaponCoefficient,
                SkillCoefficient = Fixed.One,
                IsWeaponShot = true,
            };
        }

        /// <summary>스킬 피해. 무기 계수는 1이고 스킬 계수를 쓴다. 적정 사거리, 차지는 붙지 않고 약점 항목은 코어 명중 스킬(SkillCoreHit)에만 붙는다(SPEC 3.1).</summary>
        public static DamageInput Skill(Fixed attack, Fixed skillCoefficient)
        {
            return new DamageInput
            {
                Attack = attack,
                WeaponCoefficient = Fixed.One,
                SkillCoefficient = skillCoefficient,
            };
        }

        /// <summary>
        /// 공격자의 버프와 대상의 방어력, 디버프를 채운다. 공격력 증가, 치명 항목, 약점 항목은 공격자에게서,
        /// 방어력과 받는 피해 증가는 대상에게서 읽는다. 대상이 없으면(사격장 표적) 공격자 쪽만 채운다.
        /// 공격력 증가, 치명 항목, 주는 피해 증가는 능력치(stat-system)의 최종값이고, stat-system 에 없는
        /// 약점 항목과 받는 피해 증가는 상태효과 합계를 바로 읽는다(Combatant 주석).
        /// </summary>
        public void ApplyStatuses(Combatant attacker, Combatant target)
        {
            if (attacker != null)
            {
                AttackUpSum = attacker.GetStat(StatId.AttackPowerPercent);
                CritBonusUp = attacker.GetStat(StatId.CriticalDamage);
                WeakPointBonusUp = attacker.Statuses.Sum(StatKind.WeakPointBonusUp);
                DamageUpSum = attacker.GetStat(StatId.Damage);
            }
            if (target != null)
            {
                Defense = target.Defense;
                DamageTakenUpSum = target.Statuses.Sum(StatKind.DamageTakenUp);
            }
        }
    }

    /// <summary>
    /// SPEC 3.1 데미지 연산 순서. 니케 공식 구조를 따른다(NIKKE_COMBAT_ANALYSIS.md 4절).
    /// 공격력에서 방어력을 빼고, 치명, 약점, 적정 사거리, 강화 상태는 한 덧셈 묶음(주요 배율)으로 더한다.
    /// 묶음끼리는 곱한다. 그래서 치명과 약점을 동시에 맞혀도 x3 이 아니라 x2.5 다.
    /// </summary>
    public static class DamageFormula
    {
        // 시작값. 3단계 튜닝에서 바뀔 수 있다.
        public static readonly Fixed BaseCritChance = Fixed.FromRatio(15, 100);
        public static readonly Fixed CritBonus = Fixed.FromRatio(1, 2);
        public static readonly Fixed WeakPointBonus = Fixed.One;
        public static readonly Fixed EffectiveRangeBonus = Fixed.FromRatio(3, 10);
        public static readonly Fixed EnhancedBonus = Fixed.FromRatio(1, 2);
        public static readonly Fixed ChargeBonus = Fixed.FromRatio(3, 2);

        public static Fixed Compute(in DamageInput input)
        {
            // 1. 공격력
            Fixed attack = input.Attack * (Fixed.One + input.AttackUpSum);

            // 2. 기본 피해. 방어력이 공격력보다 크면 0이고 6단계의 하한에 걸린다.
            // 음수로 두면 5단계의 음수 배율(감소가 -100% 를 넘는 경우)과 곱해져 양수로 뒤집힌다.
            Fixed defense = input.Defense < Fixed.Zero ? Fixed.Zero : input.Defense;
            Fixed damage = NonNegative(attack - defense) * input.WeaponCoefficient * input.SkillCoefficient;

            // 3. 주요 배율
            damage = damage * MajorMultiplier(input);

            // 4. 차지 배율
            if (input.IsWeaponShot) damage = damage * (Fixed.One + Clamp01(input.Charge) * ChargeBonus);

            // 5. 피해 증가: 공격자의 주는 피해 증가와 대상의 받는 피해 증가를 따로 곱한다(니케 구조). 감소가 -100% 를 넘어도 0에서 멈춘다.
            damage = damage * NonNegative(Fixed.One + input.DamageUpSum) * NonNegative(Fixed.One + input.DamageTakenUpSum);

            // 6. 하한
            return damage < Fixed.One ? Fixed.One : damage;
        }

        private static Fixed NonNegative(Fixed v) => v < Fixed.Zero ? Fixed.Zero : v;

        /// <summary>
        /// 지속 피해 한 틱(SPEC 3.3). 1, 2, 5, 6단계만 거친다. 공격력 증가는 틱이 들어가는 순간 시전자의 값이다.
        /// </summary>
        public static Fixed ComputeDot(Fixed attack, Fixed attackUpSum, Fixed defense, Fixed coefficient, Fixed damageTakenUpSum)
        {
            DamageInput input = DamageInput.Skill(attack, coefficient);
            input.AttackUpSum = attackUpSum;
            input.Defense = defense;
            input.DamageTakenUpSum = damageTakenUpSum;
            // 치명, 강화 상태를 넣지 않으므로 주요 배율은 1이고, 사격이 아니므로 차지도 붙지 않는다.
            return Compute(input);
        }

        /// <summary>치명 확률. 공격자 능력치(stat-system)의 CriticalRate 최종값이다. 기본값 15%에 치명 확률 증가 버프가 모디파이어로 붙어 있다.</summary>
        public static Fixed CritChance(Combatant attacker)
        {
            return attacker == null ? BaseCritChance : attacker.GetStat(StatId.CriticalRate);
        }

        /// <summary>3단계 주요 배율. 1 + 해당하는 항목의 합.</summary>
        public static Fixed MajorMultiplier(in DamageInput input)
        {
            Fixed sum = Fixed.One;
            if (input.Critical) sum = sum + CritBonus + input.CritBonusUp;
            if ((input.IsWeaponShot && input.WeakPoint) || input.SkillCoreHit) sum = sum + WeakPointBonus + input.WeakPointBonusUp;
            if (input.IsWeaponShot && input.InEffectiveRange) sum = sum + EffectiveRangeBonus;
            if (input.Enhanced) sum = sum + EnhancedBonus;
            return sum;
        }

        private static Fixed Clamp01(Fixed value)
        {
            if (value < Fixed.Zero) return Fixed.Zero;
            return value > Fixed.One ? Fixed.One : value;
        }
    }
}
