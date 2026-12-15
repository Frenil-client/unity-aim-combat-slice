using AimCombat.Core.Combat;
using AimCombat.Core.Random;

namespace AimCombat.Core.Tests
{
    // 일반 플레이로는 재현되지 않거나 눈으로 확인할 수 없는 결함을 고정한다.
    // 각 테스트는 수정 전 코드에서 실패하는 것을 확인했다.
    public class CombatFixTests
    {
        private sealed class EmptyWorld : ISkillWorld
        {
            public IReadOnlyList<Combatant> Allies { get; } = new List<Combatant>();
            public IReadOnlyList<Combatant> Enemies { get; } = new List<Combatant>();
            public Combatant FocusEnemy(Combatant caster) => null;
            public void NearestEnemies(Combatant caster, int count, List<Combatant> result) { }
            public bool Enhanced => false;
            public void RefillAmmo(Combatant ally) { }
            public void ReduceBurstCooldown(Combatant ally, Fixed seconds) { }
        }

        private static SkillDef Passive(string id, SkillTrigger trigger)
        {
            var skill = new SkillDef { Id = id };
            skill.Blocks.Add(new SkillBlockDef { Trigger = trigger });
            return skill;
        }

        // E5. 구독자 예외 하나로 flushing 이 true 에 갇히면 그 전투의 패시브가 모두 멈춘다.
        [Fact]
        public void E5_FlushException_DoesNotStopLaterFlushes()
        {
            var owner = new Combatant("a", Fixed.FromInt(100), Fixed.FromInt(10), Fixed.Zero);
            var hub = new SkillTriggerHub(new EmptyWorld(), new DeterministicRandom(1));
            hub.Add(owner, Passive("A", SkillTrigger.BattleStart));
            hub.Add(owner, Passive("B", SkillTrigger.BattleStart));
            hub.Add(owner, Passive("C", SkillTrigger.FullBurstStart));
            hub.Add(owner, Passive("D", SkillTrigger.FullBurstEnd));

            var fired = new List<string>();
            bool thrown = false;
            hub.Triggered += (_, skill, __) =>
            {
                fired.Add(skill.Id);
                if (!thrown) { thrown = true; throw new InvalidOperationException("subscriber"); }
            };

            hub.Raise(SkillTrigger.BattleStart);
            hub.Raise(SkillTrigger.FullBurstStart);
            Assert.Throws<InvalidOperationException>(() => hub.Flush());
            // A 는 실행을 마친 뒤 알림에서 예외가 났다. 같은 이벤트의 뒤쪽 패시브 B 는 실행되지 않는다(원자성 없음).
            Assert.Equal(new[] { "A" }, fired);

            hub.Raise(SkillTrigger.FullBurstEnd);
            hub.Flush();
            // 남은 줄(C)과 새 이벤트(D)를 들어온 순서대로 처리한다.
            Assert.Equal(new[] { "A", "C", "D" }, fired);
        }

        // ---- DF. 피해 증가 묶음(SPEC 3.1 5번). 모든 피해 숫자를 바꾸는 변경이라 기준값을 고정한다 ----

        private static Fixed ShotDamage(long attack, long defense, Fixed damageUp, Fixed damageTakenUp)
        {
            DamageInput input = DamageInput.Shot(Fixed.FromInt(attack), Fixed.One);
            input.Defense = Fixed.FromInt(defense);
            input.DamageUpSum = damageUp;
            input.DamageTakenUpSum = damageTakenUp;
            return DamageFormula.Compute(input);
        }

        private static Fixed Percent(long p) => Fixed.FromRatio(p, 100);

        // DF1. 주는 +50%, 받는 +50%. 더하던 때 200, 따로 곱하면 225.
        // DF3. 한쪽만 있으면 곱셈이 한 번 늘어도 절삭 차이 없이 150.
        [Theory]
        [InlineData(50, 50, 225)]
        [InlineData(50, 0, 150)]
        [InlineData(0, 50, 150)]
        [InlineData(0, 0, 100)]
        public void DF1_DF3_DamageUpAndTakenUp_Multiply(long upPercent, long takenPercent, long expected)
        {
            Assert.Equal(Fixed.FromInt(expected), ShotDamage(100, 0, Percent(upPercent), Percent(takenPercent)));
        }

        // DF8. 방어력이 공격력보다 크고(기본 피해 -50) 주는 피해 감소가 -100% 를 넘으면(배율 -0.5)
        // 음수끼리 곱해져 양수 25가 나왔다. 기본 피해와 각 배율을 0에서 잘라 최소 피해 1이 된다.
        [Fact]
        public void DF8_NegativeBaseTimesNegativeMultiplier_DoesNotFlipPositive()
        {
            Assert.Equal(Fixed.One, ShotDamage(50, 100, Percent(-150), Fixed.Zero));
        }

        // ---- FC. 자동, 산탄 발사 주기. 시각은 모두 밀리초 ----

        private static Fixed Ms(long ms) => Fixed.FromMilli(ms);

        // 0ms 부터 frames 를 반복해 endMs 전까지 진행하며 쏜 시각을 발 수만큼 돌려준다. held(t) 가 false 인 프레임은 쏘지 않는다.
        private static List<long> Run(long intervalMs, long[] frames, Func<long, bool> held = null, long endMs = 10000)
        {
            var shots = new List<long>();
            Fixed next = Fixed.Zero;
            bool wasHeld = false;
            long t = 0;
            for (int i = 0; t < endMs; t += frames[i++ % frames.Length])
            {
                bool h = held == null || held(t);
                if (h)
                {
                    int n = FireCadence.Shots(Ms(t), Ms(intervalMs), wasHeld, ref next);
                    for (int k = 0; k < n; k++) shots.Add(t);
                }
                wasHeld = h;
            }
            return shots;
        }

        [Theory]
        [InlineData(100, new long[] { 17, 17, 16 }, 100)] // FC1 60fps. 프레임이 간격을 나누어떨어지게 해 수정 전에도 100발(기준선)
        [InlineData(350, new long[] { 33, 33, 34 }, 29)]  // FC2 30fps. 수정 전 28발
        [InlineData(100, new long[] { 30 }, 100)]         // FC3 약 33fps. 수정 전 84발
        [InlineData(100, new long[] { 300 }, 100)]        // FC7 약 3fps. 간격보다 긴 프레임에서도 밀린 발을 쏴 100발
        public void FC1to3_FC7_ShotCount_DoesNotDependOnFrameRate(long intervalMs, long[] frames, int expected)
        {
            Assert.Equal(expected, Run(intervalMs, frames).Count);
        }

        // FC4. 놓은 동안 밀린 발을 다시 눌렀을 때 몰아 쏘지 않는다.
        [Fact]
        public void FC4_Repress_AfterLongRelease_RestartsCadence()
        {
            List<long> shots = Run(100, new long[] { 10 }, t => t < 1000 || t >= 1500, 1700);
            Assert.Equal(new long[] { 900, 1500, 1600 }, shots.Where(t => t >= 900));
        }

        // FC4b. 예정 시각 전에 다시 눌러도 연사 속도를 넘지 못한다.
        [Fact]
        public void FC4b_Repress_BeforeSchedule_Waits()
        {
            List<long> shots = Run(100, new long[] { 10 }, t => t < 30 || t >= 60, 200);
            Assert.Equal(new long[] { 0, 100 }, shots);
        }

        // FC5. 누른 채 한 간격 늦게 판정하면 밀린 발까지 두 발이고, 예정 시각은 간격 격자를 지킨다.
        [Theory]
        [InlineData(200, 2, 300)]
        [InlineData(201, 2, 300)]
        [InlineData(199, 1, 200)]
        public void FC5_LateWhileHeld_FiresBacklogOnGrid(long nowMs, int expectedShots, long expectedNextMs)
        {
            Fixed next = Ms(100);
            Assert.Equal(expectedShots, FireCadence.Shots(Ms(nowMs), Ms(100), true, ref next));
            Assert.Equal(Ms(expectedNextMs), next);
        }

        // FC6. 간격보다 긴 프레임 하나(100ms 예정 뒤 350ms)에서 100, 200, 300ms 의 세 발을 쏜다.
        // 새로 누른 프레임이면 밀린 발 없이 한 발이고 지금부터 다시 센다.
        [Fact]
        public void FC6_LongFrame_FiresBacklog_UnlessNewPress()
        {
            Fixed next = Ms(100);
            Assert.Equal(3, FireCadence.Shots(Ms(350), Ms(100), true, ref next));
            Assert.Equal(Ms(400), next);

            next = Ms(100);
            Assert.Equal(1, FireCadence.Shots(Ms(350), Ms(100), false, ref next));
            Assert.Equal(Ms(450), next);
        }
    }
}
