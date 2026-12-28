namespace EugeneCha.GiftDelivery.Framework;

/// <summary>도착과 답장 시각을 정하는 규칙. 게임 코드에 의존하지 않으며, 시각은 모두 '자정부터 지난 분'이다. (새벽 1시 = 25 * 60)</summary>
public static class DeliverySchedule
{
    /// <summary>소포를 예약할 수 있는 가장 먼 날.</summary>
    public const int MaxDaysAhead = 3;

    /// <summary>당일 소포 접수 마감 (오후 6시).</summary>
    public const int SameDayCutoff = 18 * 60;

    /// <summary>답장이 도착해야 하는 마지막 시각 (새벽 1시 20분).</summary>
    public const int LastReply = 25 * 60 + 20;

    /// <summary>휴대폰으로 보낼 수 있는 마지막 시각 (새벽 1시 10분).</summary>
    public const int LastPhoneSend = LastReply - Step;

    private const int Step = 10;
    private const int MaxReplyDelay = 4 * 60;

    /// <summary>게임 시각(예: 2520)을 분으로 바꾼다.</summary>
    public static int ToMinutes(int timeOfDay)
    {
        return timeOfDay / 100 * 60 + timeOfDay % 100;
    }

    /// <summary>소포 도착 시각을 정한다. 당일은 1~6시간 뒤, 이후 날짜는 오전 9시~오후 3시.</summary>
    public static int PickParcelArrival(int daysAhead, int now, Random random)
    {
        return daysAhead == 0
            ? PickBetween(now + 60, now + 6 * 60, random)
            : PickBetween(9 * 60, 15 * 60, random);
    }

    /// <summary>답장 시각을 정한다. 도착 10분~4시간 뒤이며 <see cref="LastReply"/>를 넘지 않는다.</summary>
    public static int PickReply(int arrival, Random random)
    {
        return PickBetween(arrival + Step, Math.Min(arrival + MaxReplyDelay, LastReply), random);
    }

    /// <summary>날짜가 속한 게임 주. 선물 횟수는 일요일에 초기화된다.</summary>
    /// <param name="totalDays">게임 시작 후 지난 날 수. 1년 차 봄 1일(월요일)이 0이다.</param>
    public static int GetGiftWeek(int totalDays)
    {
        return (totalDays + 1) / 7;
    }

    private static int PickBetween(int min, int max, Random random)
    {
        int steps = Math.Max(0, (max - min) / Step);
        return min + random.Next(steps + 1) * Step;
    }
}
