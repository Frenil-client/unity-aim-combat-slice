namespace AimCombat.Core.Combat
{
    /// <summary>
    /// 누르고 있는 동안 일정 간격으로 쏘는 무기(자동, 산탄)의 발사 판정. 시각과 간격은 초.
    /// 쏠 때마다 지금 시각부터 다시 세면 프레임이 간격을 넘친 만큼 매번 버려져 발사 수가 프레임률에 묶인다
    /// (간격 0.1초, 30ms 프레임이면 10초에 84발). 그래서 예정 시각을 간격만큼씩 옮기고,
    /// 한 프레임 사이에 예정 시각이 여러 번 지났으면 그 수만큼 쏜다. 발사 수가 프레임률과 무관하다.
    /// </summary>
    public static class FireCadence
    {
        /// <summary>
        /// 이번 프레임에 쏠 발 수를 돌려주고 다음 예정 시각을 옮긴다. 방아쇠를 누른 프레임에만 부른다.
        /// continuous 는 바로 앞 프레임에도 누르고 있었는지다. 새로 눌렀으면(놓았다 다시 누름, 재장전 끝)
        /// 놓은 동안 밀린 발을 쏘지 않고 지금부터 다시 센다. 예정 시각 전에 다시 누르면 예정 시각까지 기다린다.
        /// </summary>
        public static int Shots(Fixed now, Fixed interval, bool continuous, ref Fixed nextFireTime)
        {
            if (now < nextFireTime) return 0;
            if (!continuous || interval <= Fixed.Zero)
            {
                nextFireTime = now + interval;
                return 1;
            }
            long count = (now - nextFireTime).raw / interval.raw + 1;
            nextFireTime = nextFireTime + Fixed.FromRaw(interval.raw * count);
            return (int)count;
        }
    }
}
