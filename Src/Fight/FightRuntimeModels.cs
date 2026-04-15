using ServerLogic.Modules.Protobuf.Generated;

namespace FightMock.Server.Fight;

internal enum OperationType
{
    SelectTarget = 1,
    MoveCard = 2,
    MoveUniversalCard = 3,
    PlayCard = 4,
    Cancel = 5,
}

internal enum ActType
{
    Skill = 1,
    Effect = 2,
}

internal enum EffectType
{
    Damage = 1,
    MySideRoundEnd = 2,
    Finished = 3,
}

internal enum FightCamp
{
    Ally = 1,
    Enemy = 2,
    Npc = 3,
}

internal sealed class FightEntityState
{
    public required int Id { get; init; }
    public required int RoleId { get; init; }
    public required int Side { get; init; }
    public required int Position { get; init; }
    public int Level { get; init; } = 1;
    public int CurrentHp { get; set; }
    public int CurrentShield { get; set; }
    public int CurrentExPt { get; set; }

    public FightEntityInfo ToProto()
    {
        return new FightEntityInfo
        {
            Id = Id,
            RoleId = RoleId,
            Side = Side,
            Position = Position,
            Level = Level,
            CurHp = CurrentHp,
            CurShield = CurrentShield,
            CurExPt = CurrentExPt,
        };
    }
}

internal sealed class FightCardState
{
    public required int InstanceId { get; init; }
    public required int SkillId { get; init; }
    public required int RoleId { get; init; }
    public required int BelongEntityId { get; init; }

    public FightCardState Clone()
    {
        return new FightCardState
        {
            InstanceId = InstanceId,
            SkillId = SkillId,
            RoleId = RoleId,
            BelongEntityId = BelongEntityId,
        };
    }

    public FightCardInfo ToProto()
    {
        return new FightCardInfo
        {
            Id = InstanceId,
            SkillId = SkillId,
            RoleId = RoleId,
            BelongEntityId = BelongEntityId,
        };
    }
}

internal sealed class FightActEffectState
{
    public required int TargetId { get; init; }
    public required int EffectType { get; init; }
    public required long EffectNum { get; init; }

    public FightActEffectInfo ToProto()
    {
        return new FightActEffectInfo
        {
            TargetId = TargetId,
            EffectType = EffectType,
            EffectNum = EffectNum,
        };
    }
}

internal sealed class FightStepState
{
    public required int Id { get; init; }
    public required int ActType { get; init; }
    public int ActId { get; init; }
    public int ToId { get; init; }
    public int FromId { get; init; }
    public List<FightActEffectState> Effects { get; } = [];

    public FightStepInfo ToProto()
    {
        var proto = new FightStepInfo
        {
            Id = Id,
            ActType = ActType,
            ActId = ActId,
            ToId = ToId,
            FromId = FromId,
        };
        proto.ActEffectList.Add(Effects.Select(effect => effect.ToProto()));
        return proto;
    }
}
