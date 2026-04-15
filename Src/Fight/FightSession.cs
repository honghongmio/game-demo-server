using ServerLogic.Modules.Protobuf.Generated;

namespace FightMock.Server.Fight;

internal sealed class FightSession
{
    private readonly Random random = new(Guid.NewGuid().GetHashCode());
    private readonly List<FightEntityState> attackers = [];
    private readonly List<FightEntityState> defenders = [];
    private readonly List<FightCardState> handCards = [];
    private readonly List<int> cardDeck = [];

    private int nextCardInstanceId = 1;
    private int nextStepId = 1;
    private int? lastSelectedTargetId;

    private FightSession()
    {
        BattleId = FightMockData.BattleId;
        CurrentRound = 1;
        MaxRound = FightMockData.MaxRound;
        CurrentWave = FightMockData.CurrentWave;
        Finished = false;
        lastSelectedTargetId = FightMockData.DefaultTargetId;

        attackers.Add(new FightEntityState
        {
            Id = FightMockData.AllyUid,
            RoleId = FightMockData.AllyRoleId,
            Side = (int)FightCamp.Ally,
            Position = FightMockData.AllyPosition,
            CurrentHp = FightMockData.InitialHp,
        });

        defenders.Add(new FightEntityState
        {
            Id = FightMockData.EnemyUid,
            RoleId = FightMockData.EnemyRoleId,
            Side = (int)FightCamp.Enemy,
            Position = FightMockData.EnemyPosition,
            CurrentHp = FightMockData.InitialHp,
        });

        BuildOpeningHand();
        BuildDeck();
    }

    public int BattleId { get; }

    public int CurrentRound { get; private set; }

    public int MaxRound { get; }

    public int CurrentWave { get; }

    public bool Finished { get; private set; }

    public static FightSession Create(StartDungeonRequest request)
    {
        if (request?.FightGroup?.HeroList?.Count > 0)
        {
            Console.WriteLine($"start dungeon heroList={string.Join(",", request.FightGroup.HeroList)}");
        }

        return new FightSession();
    }

    public static FightSession Create(FightStartRequest request)
    {
        if (request?.FightGroup?.HeroList?.Count > 0)
        {
            Console.WriteLine($"fight start heroList={string.Join(",", request.FightGroup.HeroList)}");
        }

        return new FightSession();
    }

    public StartDungeonReply BuildStartDungeonReply()
    {
        return new StartDungeonReply
        {
            FightInfo = BuildFightInfo(),
            RoundInfo = BuildRoundInfo(handCards, Array.Empty<FightCardState>(), Array.Empty<FightCardState>(), Array.Empty<FightStepState>()),
        };
    }

    public FightStartReply BuildFightStartReply()
    {
        return new FightStartReply
        {
            Fight = BuildFightInfo(),
            Round = BuildRoundInfo(handCards, Array.Empty<FightCardState>(), Array.Empty<FightCardState>(), Array.Empty<FightStepState>()),
        };
    }

    public RoundStartReply StartRound(RoundStartRequest request)
    {
        if (Finished)
        {
            var finishedReply = new RoundStartReply
            {
                Fight = BuildFightInfo(),
                Round = BuildRoundInfo(handCards, Array.Empty<FightCardState>(), Array.Empty<FightCardState>(), Array.Empty<FightStepState>()),
                Finished = true,
            };
            finishedReply.BeforeCardList.Add(handCards.Select(card => card.ToProto()));
            return finishedReply;
        }

        CurrentRound += 1;

        var beforeCards = CloneCards(handCards);
        var playedCards = new List<FightCardState>();
        var operations = request is null ? Enumerable.Empty<FightOperationInfo>() : request.Operations;
        var steps = GenerateFightSteps(operations, playedCards);
        var fillCards = FillHandCardsOncePerDraw();

        var reply = new RoundStartReply
        {
            Fight = BuildFightInfo(),
            Round = BuildRoundInfo(handCards, playedCards, fillCards, steps),
            Finished = Finished,
        };
        reply.BeforeCardList.Add(beforeCards.Select(card => card.ToProto()));
        return reply;
    }

    private void BuildOpeningHand()
    {
        var openingCards = FightMockData.InitialHandSkillIds
            .Select(CreateCardForSkill)
            .ToList();

        Shuffle(openingCards);
        handCards.AddRange(openingCards);
        handCards.Add(CreateCardForSkill(openingCards[0].SkillId));
    }

    private void BuildDeck()
    {
        for (var index = 0; index < 20; index++)
        {
            foreach (var skillId in FightMockData.DeckBaseSkillIds)
            {
                cardDeck.Add(skillId);
            }
        }

        Shuffle(cardDeck);
    }

    private FightInfo BuildFightInfo()
    {
        var info = new FightInfo
        {
            BattleId = BattleId,
            CurRound = CurrentRound,
            MaxRound = MaxRound,
            CurWave = CurrentWave,
            Attacker = new FightTeamInfo(),
            Defender = new FightTeamInfo(),
        };

        info.Attacker.EntityList.Add(attackers.Select(entity => entity.ToProto()));
        info.Defender.EntityList.Add(defenders.Select(entity => entity.ToProto()));
        return info;
    }

    private FightRoundInfo BuildRoundInfo(
        IEnumerable<FightCardState> currentHandCards,
        IEnumerable<FightCardState> playedCards,
        IEnumerable<FightCardState> filledCards,
        IEnumerable<FightStepState> steps)
    {
        var info = new FightRoundInfo
        {
            Id = CurrentRound,
            CurRound = CurrentRound,
            ActPts = FightMockData.StartActPts,
        };

        info.HandCardList.Add(currentHandCards.Select(card => card.ToProto()));
        info.PlayCardList.Add(playedCards.Select(card => card.ToProto()));
        info.FillCardList.Add(filledCards.Select(card => card.ToProto()));
        info.StepList.Add(steps.Select(step => step.ToProto()));
        return info;
    }

    private List<FightStepState> GenerateFightSteps(IEnumerable<FightOperationInfo> operations, ICollection<FightCardState> playedCards)
    {
        var steps = new List<FightStepState>();

        foreach (var operation in operations)
        {
            switch ((OperationType)operation.Type)
            {
                case OperationType.SelectTarget:
                    lastSelectedTargetId = operation.Param1;
                    break;
                case OperationType.MoveCard:
                    MoveCard(operation.Param1, operation.Param2);
                    CombineRepeatedly();
                    steps.Add(CreateRoundEndStep());
                    break;
                case OperationType.PlayCard:
                    var fallbackSkillId = operation.Data?.SkillId > 0 ? operation.Data.SkillId : FightMockData.InitialHandSkillIds[0];
                    var playedCard = PlayCard(operation.Param1, playedCards, fallbackSkillId);
                    CombineRepeatedly();

                    var target = GetTarget();
                    var skillId = operation.Data?.SkillId > 0 ? operation.Data.SkillId : playedCard.SkillId;
                    var fromId = operation.Data?.Uid > 0 ? operation.Data.Uid : playedCard.BelongEntityId;
                    var damage = RollPlayerDamage(skillId);

                    ApplyDamage(target, damage);
                    steps.Add(CreateSkillStep(skillId, fromId, target.Id, damage));

                    if (target.CurrentHp <= 0)
                    {
                        Finished = true;
                        steps.Add(CreateFinishedStep());
                        return steps;
                    }

                    steps.Add(CreateRoundEndStep());
                    break;
            }
        }

        var allyTarget = attackers.FirstOrDefault(entity => entity.Id == FightMockData.AllyUid) ?? attackers.First();
        var enemyDamage = random.Next(100, 201);
        ApplyDamage(allyTarget, enemyDamage);
        steps.Add(CreateSkillStep(9999, FightMockData.EnemyUid, allyTarget.Id, enemyDamage));
        if (allyTarget.CurrentHp <= 0)
        {
            Finished = true;
            steps.Add(CreateFinishedStep());
        }

        return steps;
    }

    private List<FightCardState> FillHandCardsOncePerDraw()
    {
        var fillCards = new List<FightCardState>();

        while (CanAddHandCard())
        {
            var newCard = DrawCard();
            handCards.Add(newCard);
            fillCards.Add(newCard.Clone());

            var combineIndex = DetectCombine();
            if (combineIndex.HasValue)
            {
                CombineAt(combineIndex.Value);
            }
        }

        return fillCards;
    }

    private FightEntityState GetTarget()
    {
        var targetId = lastSelectedTargetId ?? FightMockData.DefaultTargetId;
        return defenders.FirstOrDefault(entity => entity.Id == targetId) ?? defenders[0];
    }

    private void MoveCard(int fromIndex, int toIndex)
    {
        if (handCards.Count == 0)
        {
            return;
        }

        var from = fromIndex - 1;
        var to = toIndex - 1;
        if (from < 0 || from >= handCards.Count || to < 0 || to >= handCards.Count)
        {
            return;
        }

        var movedCard = handCards[from];
        handCards.RemoveAt(from);
        handCards.Insert(to, movedCard);
    }

    private FightCardState PlayCard(int fromIndex, ICollection<FightCardState> playedCards, int fallbackSkillId)
    {
        if (handCards.Count == 0)
        {
            var fallback = CreateCardForSkill(fallbackSkillId);
            playedCards.Add(fallback.Clone());
            return fallback;
        }

        var index = Math.Clamp(fromIndex - 1, 0, handCards.Count - 1);
        var card = handCards[index];
        handCards.RemoveAt(index);
        playedCards.Add(card.Clone());
        return card;
    }

    private void CombineRepeatedly()
    {
        while (true)
        {
            var combineIndex = DetectCombine();
            if (!combineIndex.HasValue)
            {
                break;
            }

            CombineAt(combineIndex.Value);
        }
    }

    private int? DetectCombine()
    {
        for (var index = 0; index < handCards.Count - 1; index++)
        {
            if (CanCombine(handCards[index], handCards[index + 1]))
            {
                return index;
            }
        }

        return null;
    }

    private static bool CanCombine(FightCardState leftCard, FightCardState rightCard)
    {
        if (leftCard.SkillId != rightCard.SkillId)
        {
            return false;
        }

        if (!FightMockData.SkillRankById.TryGetValue(leftCard.SkillId, out var rank))
        {
            return false;
        }

        return rank != 0 && rank != 3;
    }

    private void CombineAt(int index)
    {
        var card = handCards[index];
        if (!FightMockData.NextRankBySkillId.TryGetValue(card.SkillId, out var nextRankSkillId))
        {
            return;
        }

        handCards.RemoveAt(index);
        handCards.RemoveAt(index);
        handCards.Insert(index, CreateCardForSkill(nextRankSkillId));
    }

    private bool CanAddHandCard()
    {
        return handCards.Count < attackers.Count * 2 + 1;
    }

    private FightCardState DrawCard()
    {
        if (cardDeck.Count == 0)
        {
            return CreateCardForSkill(FightMockData.DeckBaseSkillIds[0]);
        }

        var lastIndex = cardDeck.Count - 1;
        var skillId = cardDeck[lastIndex];
        cardDeck.RemoveAt(lastIndex);
        return CreateCardForSkill(skillId);
    }

    private FightCardState CreateCardForSkill(int skillId)
    {
        return new FightCardState
        {
            InstanceId = nextCardInstanceId++,
            SkillId = skillId,
            RoleId = FightMockData.AllyRoleId,
            BelongEntityId = FightMockData.AllyUid,
        };
    }

    private int RollPlayerDamage(int skillId)
    {
        var baseDamage = random.Next(100, 301);
        var rank = FightMockData.SkillRankById.TryGetValue(skillId, out var value) ? value : 1;
        var rate = FightMockData.SkillRateByRank.TryGetValue(rank, out var multiplier) ? multiplier : 1d;
        return (int)Math.Floor(baseDamage * rate);
    }

    private static void ApplyDamage(FightEntityState target, int damage)
    {
        target.CurrentHp = Math.Max(0, target.CurrentHp - damage);
    }

    private FightStepState CreateSkillStep(int actId, int fromId, int toId, int damage)
    {
        var step = new FightStepState
        {
            Id = nextStepId++,
            ActType = (int)ActType.Skill,
            ActId = actId,
            FromId = fromId,
            ToId = toId,
        };
        step.Effects.Add(new FightActEffectState
        {
            TargetId = toId,
            EffectType = (int)EffectType.Damage,
            EffectNum = damage,
        });
        return step;
    }

    private FightStepState CreateRoundEndStep()
    {
        var step = new FightStepState
        {
            Id = nextStepId++,
            ActType = (int)ActType.Effect,
        };
        step.Effects.Add(new FightActEffectState
        {
            EffectType = (int)EffectType.MySideRoundEnd,
            EffectNum = 0,
            TargetId = 0,
        });
        return step;
    }

    private FightStepState CreateFinishedStep()
    {
        var step = new FightStepState
        {
            Id = nextStepId++,
            ActType = (int)ActType.Effect,
        };
        step.Effects.Add(new FightActEffectState
        {
            EffectType = (int)EffectType.Finished,
            EffectNum = 0,
            TargetId = 0,
        });
        return step;
    }

    private static List<FightCardState> CloneCards(IEnumerable<FightCardState> cards)
    {
        return cards.Select(card => card.Clone()).ToList();
    }

    private void Shuffle<T>(IList<T> list)
    {
        for (var index = list.Count - 1; index > 0; index--)
        {
            var swapIndex = random.Next(index + 1);
            (list[index], list[swapIndex]) = (list[swapIndex], list[index]);
        }
    }
}
