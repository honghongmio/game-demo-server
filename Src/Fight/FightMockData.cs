namespace FightMock.Server.Fight;

internal static class FightMockData
{
    public const int BattleId = 10001;
    public const int CurrentWave = 1;
    public const int MaxRound = 20;
    public const int InitialHp = 1000;
    public const int StartActPts = 3;

    public const int AllyUid = 222;
    public const int AllyRoleId = 3105;
    public const int AllyPosition = 2;

    public const int EnemyUid = 11;
    public const int EnemyRoleId = 4202;
    public const int EnemyPosition = 1;

    public const int DefaultTargetId = EnemyUid;

    public static readonly IReadOnlyList<int> InitialHandSkillIds = new[]
    {
        31050111,
        31050121,
    };

    public static readonly IReadOnlyList<int> DeckBaseSkillIds = new[]
    {
        31050111,
        31050121,
    };

    public static readonly IReadOnlyDictionary<int, int> SkillRankById = new Dictionary<int, int>
    {
        [31050111] = 1,
        [31050112] = 2,
        [31050113] = 3,
        [31050121] = 1,
        [31050122] = 2,
        [31050123] = 3,
    };

    public static readonly IReadOnlyDictionary<int, int> NextRankBySkillId = new Dictionary<int, int>
    {
        [31050111] = 31050112,
        [31050112] = 31050113,
        [31050121] = 31050122,
        [31050122] = 31050123,
    };

    public static readonly IReadOnlyDictionary<int, double> SkillRateByRank = new Dictionary<int, double>
    {
        [1] = 1d,
        [2] = 1.2d,
        [3] = 1.5d,
    };
}
