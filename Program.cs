using FightMock.Server.Networking;

var port = 502;
if (args.Length > 0 && int.TryParse(args[0], out var parsedPort))
{
    port = parsedPort;
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

var server = new TcpFightMockServer(port);
Console.WriteLine($"FightMock TCP server listening on 0.0.0.0:{port}");
await server.RunAsync(cancellation.Token);
