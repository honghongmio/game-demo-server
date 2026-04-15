using Google.Protobuf;
using FightMock.Server.Networking;
using ServerLogic.Modules.Protobuf.Generated;

namespace FightMock.Server.Fight;

internal sealed class FightMessageDispatcher
{
    private static readonly byte[] HeartbeatBody = [1, 1];

    public GamePacket? Dispatch(ConnectionContext connection, GamePacket request)
    {
        try
        {
            return (MessageCode)request.MessageCode switch
            {
                MessageCode.HeartbeatRequest => new GamePacket(1, request.UserId, (int)MessageCode.HeartbeatReply, HeartbeatBody),
                MessageCode.StartDungeonRequest => HandleStartDungeon(connection, request),
                MessageCode.FightStartRequest => HandleFightStart(connection, request),
                MessageCode.RoundStartRequest => HandleRoundStart(connection, request),
                _ => HandleUnknown(request),
            };
        }
        catch (Exception exception)
        {
            Console.WriteLine($"dispatch error code={request.MessageCode}: {exception}");
            return null;
        }
    }

    private static GamePacket HandleStartDungeon(ConnectionContext connection, GamePacket request)
    {
        var startDungeonRequest = StartDungeonRequest.Parser.ParseFrom(request.Body);
        connection.FightSession = FightSession.Create(startDungeonRequest);
        var reply = connection.FightSession.BuildStartDungeonReply();
        return BuildReplyPacket(request, MessageCode.StartDungeonReply, reply);
    }

    private static GamePacket HandleFightStart(ConnectionContext connection, GamePacket request)
    {
        var fightStartRequest = FightStartRequest.Parser.ParseFrom(request.Body);
        connection.FightSession = FightSession.Create(fightStartRequest);
        var reply = connection.FightSession.BuildFightStartReply();
        return BuildReplyPacket(request, MessageCode.FightStartReply, reply);
    }

    private static GamePacket? HandleRoundStart(ConnectionContext connection, GamePacket request)
    {
        if (connection.FightSession is null)
        {
            Console.WriteLine("round request ignored: fight session not started.");
            return null;
        }

        var roundRequest = RoundStartRequest.Parser.ParseFrom(request.Body);
        var reply = connection.FightSession.StartRound(roundRequest);
        return BuildReplyPacket(request, MessageCode.RoundStartReply, reply);
    }

    private static GamePacket? HandleUnknown(GamePacket request)
    {
        Console.WriteLine($"unknown message code={request.MessageCode}");
        return null;
    }

    private static GamePacket BuildReplyPacket(GamePacket request, MessageCode code, IMessage message)
    {
        return new GamePacket(request.MessageType, request.UserId, (int)code, message.ToByteArray());
    }
}
