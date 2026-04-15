using FightMock.Server.Fight;

namespace FightMock.Server.Networking;

internal sealed class ConnectionContext
{
    public FightSession? FightSession { get; set; }
}
