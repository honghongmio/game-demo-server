using FightMock.Server.Fight;
using System.Net;
using System.Net.Sockets;

namespace FightMock.Server.Networking;

internal sealed class TcpFightMockServer
{
    private readonly TcpListener listener;
    private readonly FightMessageDispatcher dispatcher = new();

    public TcpFightMockServer(int port)
    {
        listener = new TcpListener(IPAddress.Parse("192.168.100.2"), port);
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        listener.Start();
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                _ = Task.Run(() => HandleClientAsync(client, cancellationToken), cancellationToken);
            }
        }
        finally
        {
            listener.Stop();
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        var remoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
        Console.WriteLine($"client connected: {remoteEndPoint}");
        client.NoDelay = true;

        var context = new ConnectionContext();
        var pendingBuffer = new List<byte>(8192);
        var receiveBuffer = new byte[8192];

        try
        {
            await using var stream = client.GetStream();
            while (!cancellationToken.IsCancellationRequested)
            {
                int bytesRead;
                try
                {
                    bytesRead = await stream.ReadAsync(receiveBuffer.AsMemory(), cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                if (bytesRead == 0)
                {
                    break;
                }

                pendingBuffer.AddRange(receiveBuffer.AsSpan(0, bytesRead).ToArray());
                while (PacketCodec.TryRead(pendingBuffer, out var packet))
                {
                    var response = dispatcher.Dispatch(context, packet);
                    if (response is null)
                    {
                        continue;
                    }

                    var encoded = PacketCodec.Encode(response.Value);
                    await stream.WriteAsync(encoded.AsMemory(), cancellationToken);
                }
            }
        }
        catch (Exception exception)
        {
            Console.WriteLine($"client error [{remoteEndPoint}]: {exception}");
        }
        finally
        {
            client.Dispose();
            Console.WriteLine($"client disconnected: {remoteEndPoint}");
        }
    }
}
