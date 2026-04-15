# FightMock C# Server And Integration Notes

## 1. FightMock.lua 原始职责

`FightMock.lua` 不是通用战斗模块，它本质上是一个“本地假后端”。

它做了 5 件事：

1. 固定生成一场战斗。
2. 战斗开始时直接生成开局数据，而不是走真实网络。
3. 回合开始时根据客户端操作列表在本地结算卡牌移动、出牌、连牌、伤害和敌方反击。
4. 维护一个极小的战斗状态：回合数、实体血量、手牌、牌库、最后选中的目标。
5. 结算完后直接调用 `FightRpc:onReceiveFightStartResp/onReceiveRoundStartResp`。

这说明它的真实边界不是完整战斗系统，而是 `FightRpc` 的假服务端。

## 2. FightMock.lua 的关键行为

### 2.1 开局

开局逻辑来自 `sendFightStartReq`：

1. 固定 battleId = `10001`
2. 我方只启用 1 个角色：`uid=222`, `configId=3105`, `position=2`, `curHp=1000`
3. 敌方只启用 1 个怪：`uid=11`, `configId=4202`, `position=1`, `curHp=1000`
4. 起手先放两张卡：`31050111`、`31050121`
5. 随机打乱后，再复制第一张，最终变成 3 张手牌
6. 牌库只包含两种基础技能，各 20 张，总计 40 张
7. 最终直接回调 `FightRpc:onReceiveFightStartResp`

### 2.2 操作结算规则

操作类型来自 `FightEnum.OperationType`：

- `SelectTarget = 1`
- `MoveCard = 2`
- `PlayCard = 4`

服务端只真正处理这 3 种。

#### `SelectTarget`

- 只记录 `lastSelectedEntityId`
- 不消耗行动点
- 不生成 step

#### `MoveCard`

- 把手牌从 `param1` 移到 `param2`
- 连续检测并合成相邻且相同的卡
- 结算后追加一个 `MySideRoundEnd` effect step

#### `PlayCard`

- 把 `param1` 位置的卡从手牌移到出牌区
- 连续检测并合成相邻且相同的卡
- 目标不是 `op.param2`，而是 `lastSelectedEntityId`
- 伤害公式：
  - 基础随机值 `100..300`
  - 再乘技能 rank 倍率
  - rank1 = `1`
  - rank2 = `1.2`
  - rank3 = `1.5`
- 如果敌方被打死：
  - 追加 `Finished` effect step
  - 标记 `finished = true`
  - 本回合立即结束，不再执行敌方反击
- 如果敌方没死：
  - 追加一个 `MySideRoundEnd` effect step

### 2.3 敌方回合

玩家操作全部处理完后，Mock 会强制让敌方打一次：

- 攻击者固定 `uid = 11`
- 技能 id 固定 `9999`
- 目标固定我方 `uid = 222`
- 伤害随机 `100..200`

如果 `uid=222` 被打死：

- 追加 `Finished` step
- 标记 `finished = true`

### 2.4 抽牌和合卡

`processOperations` 在 step 结算完之后补牌：

- 手牌上限 = `我方人数 * 2 + 1`
- 当前 Mock 只有 1 个我方，所以手牌上限恒为 `3`
- 每次抽 1 张后只做 1 次合卡检测
- 和出牌/移牌时不同，这里不是 `while` 连锁合成，只做一次

这点我在 C# 版里保留了。

## 3. FightMock.lua 内部的隐含问题

这些问题我在 C# 版里没有继续照抄，而是做了更稳定的实现。

### 3.1 起手牌表是全局可变对象

Lua 版 `handCards` 是模块级表，开局会 shuffle 原表再 `table.insert(handCards, handCards[1])`。

如果重复开局，多次进入战斗，这个表会不断变长。

C# 版改成了“每个连接 / 每场战斗单独构建自己的起手牌”。

### 3.2 起手第二张卡的 `arcanistId` 写错

Lua 版里：

- `skillId = 31050121`
- `arcanistId = 3023`

这和技能归属不一致。C# 版统一按技能所属角色 `3105` 处理。

### 3.3 `beforeCards` 在 Lua 里不是快照

Lua 版 `round.beforeCards = self.cardMgr.handCards` 只是引用同一张表。

后面的补牌和合卡会继续改这张表，理论上会污染 `beforeCards`。

C# 版这里改成了真正的拷贝快照。

### 3.4 公共 proto 和当前 Lua Runtime 数据结构并不完全一致

公共 `FightModule.proto` 缺少这些字段：

- `skinId`
- `finished`
- `beforeCards`

而 `FightRpc` 当前链路确实依赖这些字段。

所以我在 `Server/Proto/FightRoundModule.proto` 里只补了回合请求/回包最小缺口，不动公共 proto。

## 4. Server 目录说明

新增目录：`E:\Projects\Demo.TBS\Assets\Server`

主要文件：

- `FightMock.Server.csproj`
  - 独立 .NET 8 控制台服务
- `Program.cs`
  - 监听 TCP，默认端口 `502`
- `Src/Networking/*`
  - TCP 收发和包头编解码
- `Src/Fight/FightSession.cs`
  - FightMock 逻辑的 C# 版本
- `Proto/Generated/CommonModule.cs`
  - 从公共 proto 复制
- `Proto/Generated/FightModule.cs`
  - 从公共 proto 复制
- `Proto/FightRoundModule.proto`
  - 只补 `RoundStartRequest/Reply`
- `Tools/Generate-Proto.ps1`
  - 重新生成本地 proto 的脚本

## 5. TCP 包头格式

服务端严格按 `SocketMgr.cs` 当前格式实现。

包头共 14 字节，小端：

1. `uint16 msgType`
2. `int32 userId`
3. `int32 messageCode`
4. `int32 bodyLength`
5. `body`

和客户端 `SocketMgr:SendMessage` 对齐。

消息号来自公共 `CommonModule.proto`：

- `100` 心跳请求
- `101` 心跳响应
- `103001` `StartDungeonRequest`
- `103002` `StartDungeonReply`
- `101001` `FightStartRequest`
- `101002` `FightStartReply`
- `101003` `RoundStartRequest`
- `101004` `RoundStartReply`

## 6. 本地补充的 RoundStart proto

文件：`E:\Projects\Demo.TBS\Assets\Server\Proto\FightRoundModule.proto`

它只解决当前公共协议缺口：

### `FightOperationCardInfo`

对应 Lua `FightOperationData.data`：

- `uid`
- `skillId`
- `arcanistId`
- `belongId`

### `FightOperationInfo`

对应 Lua `FightOperationData`：

- `type`
- `param1`
- `param2`
- `data`

### `RoundStartRequest`

- `repeated FightOperationInfo operations`

### `RoundStartReply`

- `FightInfo fight`
- `FightRoundInfo round`
- `repeated FightCardInfo beforeCardList`
- `bool finished`

也就是说：

- 战斗主体结构仍然复用公共 `FightInfo/FightRoundInfo/FightCardInfo`
- 只把公共 proto 缺的回合请求和补充字段加到本地文件

## 7. 现有客户端接入点

下面是你后续对接时要动的链路，不在这次交付范围内。

### 7.1 `SocketMgr.cs`

文件：`E:\Projects\Demo.TBS\Assets\Scripts\MyDemo\Lua\Network\SocketMgr.cs`

当前已经满足：

- TCP 连接
- 包头发送
- Lua 回调回传
- 心跳发送

这个文件不用改协议头，只要继续复用。

### 7.2 `LuaSocketMgr.lua`

文件：`E:\Projects\Demo.TBS\Assets\Lua~\Framework\Network\Socket\LuaSocketMgr.lua`

当前问题：

- `onReceiveMsg` 无论收到什么 messageCode，都固定 `pb.decode('StartDungeonReply', data)`

真正接入时，必须按 `messageCode` 分发：

```lua
local function onReceiveMsg(self, resultCode, messageCode, data)
    if messageCode == 103002 then
        local reply = pb.decode('StartDungeonReply', data)
        self:onStartDungeonReply(resultCode, reply)
    elseif messageCode == 101002 then
        local reply = pb.decode('FightStartReply', data)
        self:onFightStartReply(resultCode, reply)
    elseif messageCode == 101004 then
        local reply = pb.decode('RoundStartReply', data)
        self:onRoundStartReply(resultCode, reply)
    elseif messageCode == 101 then
        return
    end
end
```

并且要额外 `pb.load` 本地 `FightRoundModule`。

### 7.3 `FightRpc.lua`

文件：`E:\Projects\Demo.TBS\Assets\Lua~\Modules\Fight\Scene\Component\FightRpc.lua`

当前问题：

- `sendFightStartReq` 直接调 `mock:sendFightStartReq`
- `sendRoundStartRequest` 直接调 `mock:sendRoundStartReq`

真正接入时要替换为：

1. 组包
2. `LuaSocketMgr.instance:sendMsg`
3. 在收包回调里调用现有：
   - `onReceiveFightStartResp`
   - `onReceiveRoundStartResp`

## 8. proto -> Lua FightData 的字段映射

当前 `FightRpc` 后面一整条渲染链路吃的不是 protobuf 对象，而是 Lua 版 `FightData`。

### 8.1 战斗开始回包映射

`StartDungeonReply` / `FightStartReply` 需要转成：

```lua
local fightData = {
    battleId = fight.battleId,
    curRound = fight.curRound,
    maxRound = fight.maxRound,
    curWave = fight.curWave,
    maxWave = 1,
    finished = false,
    attacker = {
        entityList = mapEntities(fight.attacker.entityList)
    },
    defender = {
        entityList = mapEntities(fight.defender.entityList)
    },
    round = {
        curRound = round.curRound,
        actPt = round.actPts,
        handCards = mapCards(round.handCardList),
        playCards = mapCards(round.playCardList),
        fillCards = mapCards(round.fillCardList),
        steps = mapSteps(round.stepList),
    }
}
```

字段来源：

- `FightStartReply`:
  - `fight = reply.fight`
  - `round = reply.round`
- `StartDungeonReply`:
  - `fight = reply.fightInfo`
  - `round = reply.roundInfo`

### 8.2 回合回包映射

`RoundStartReply` 需要转成：

```lua
local fightData = {
    battleId = reply.fight.battleId,
    curRound = reply.fight.curRound,
    maxRound = reply.fight.maxRound,
    curWave = reply.fight.curWave,
    maxWave = 1,
    finished = reply.finished,
    attacker = {
        entityList = mapEntities(reply.fight.attacker.entityList)
    },
    defender = {
        entityList = mapEntities(reply.fight.defender.entityList)
    },
    round = {
        curRound = reply.round.curRound,
        actPt = reply.round.actPts,
        handCards = mapCards(reply.round.handCardList),
        playCards = mapCards(reply.round.playCardList),
        fillCards = mapCards(reply.round.fillCardList),
        beforeCards = mapCards(reply.beforeCardList),
        steps = mapSteps(reply.round.stepList),
    }
}
```

### 8.3 Entity 映射

公共 proto 的 `FightEntityInfo` 没有 `skinId`，Lua Runtime 又必须要，所以客户端适配层要补：

```lua
local function mapEntity(entity)
    return {
        uid = entity.id,
        configId = entity.roleId,
        skinId = resolveSkinId(entity.roleId, entity.side),
        position = entity.position,
        curHp = entity.curHp,
        currentShield = entity.curShield,
        exPoint = entity.curExPt,
        level = entity.level,
    }
end
```

`resolveSkinId` 可以直接用本地配表：

- 我方角色：`lua_arcanist[roleId].skinId`
- 敌方怪物：`lua_monster[roleId].skinId`

### 8.4 Card 映射

```lua
local function mapCard(card)
    return {
        uid = card.belongEntityId,
        skillId = card.skillId,
        arcanistId = card.roleId,
        belongId = card.belongEntityId,
    }
end
```

### 8.5 Step 映射

```lua
local function mapStep(step)
    local effects = {}
    for _, effect in ipairs(step.actEffectList or {}) do
        table.insert(effects, {
            targetId = effect.targetId,
            effectType = effect.effectType,
            effectNum = effect.effectNum,
        })
    end

    return {
        actType = step.actType,
        actId = step.actId,
        fromId = step.fromId,
        toId = step.toId,
        actEffectList = effects,
    }
end
```

## 9. 推荐接入流程

### 9.1 加载 proto

至少加载：

- `CommonModule`
- `FightModule`
- `FightRoundModule`

### 9.2 初始化 Socket

连接本地：

- host: `127.0.0.1`
- port: `502`

### 9.3 开局消息

优先建议沿用你们现在已经测试过的 `StartDungeonRequest/Reply`。

请求消息号：`103001`

请求体示例：

```lua
{
    chapterId = 401,
    episodeId = 40101,
    fightGroup = {
        heroList = {3105}
    }
}
```

### 9.4 回合消息

消息号：

- 请求：`101003`
- 响应：`101004`

请求体示例：

```lua
{
    operations = {
        {
            type = 1,
            param1 = 11
        },
        {
            type = 4,
            param1 = 1,
            param2 = 0,
            data = {
                uid = 222,
                skillId = 31050111,
                arcanistId = 3105,
                belongId = 222
            }
        }
    }
}
```

这个结构和当前 Lua `FightOperationData` 是一一对应的。

## 10. 构建和运行

### 10.1 生成本地 proto C# 文件

```powershell
Set-Location E:\Projects\Demo.TBS\Assets\Server
.\Tools\Generate-Proto.ps1
```

### 10.2 构建

```powershell
Set-Location E:\Projects\Demo.TBS\Assets\Server
dotnet build -p:RestoreIgnoreFailedSources=true
```

### 10.3 运行

```powershell
Set-Location E:\Projects\Demo.TBS\Assets\Server
dotnet run -- 502
```

## 11. 当前 C# 版和 Lua FightMock 的一致性范围

已保留：

- 固定战斗数据
- 固定开局手牌来源
- 固定牌库组成
- 选目标 / 移牌 / 出牌 / 连牌 / 抽牌
- 敌方固定反击
- 伤害随机区间和 rank 倍率
- `MySideRoundEnd` / `Finished` step 生成方式

主动修正：

- 起手牌全局表污染
- `beforeCards` 不是快照的问题
- 第二张初始牌 `arcanistId` 的明显错误

## 12. 你后续接链路时一定会遇到的点

1. `LuaSocketMgr.lua` 现在不能按 messageCode 分发，所以现状直接接服务端是跑不通的。
2. `FightRpc.lua` 还没有真正发网络包，仍然直接调 mock。
3. 公共 proto 没有 `skinId`，客户端必须从本地配表补。
4. 公共 proto 没有 `finished` 和 `beforeCards`，所以我把这两个字段放进了本地 `FightRoundModule.proto`。
5. 如果后面要把这个最小服务器升级成正式服务端，第一步不是继续堆逻辑，而是先统一“客户端运行时数据结构”和“公共 proto”。
