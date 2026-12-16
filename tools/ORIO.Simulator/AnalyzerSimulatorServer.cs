using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace ORIO.Simulator;

public sealed class AnalyzerSimulatorServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly ConcurrentDictionary<Guid, TcpClient> _clients = new();
    private readonly CancellationTokenSource _cts = new();
    private Task? _acceptLoop;

    public AnalyzerSimulatorServer(string deviceLabel, int port)
    {
        DeviceLabel = deviceLabel;
        Port = port;
        _listener = new TcpListener(IPAddress.Loopback, port);
    }

    public string DeviceLabel { get; }
    public int Port { get; }
    public int ConnectedClientsCount => _clients.Count;

    public void Start()
    {
        _listener.Start();
        _acceptLoop = Task.Run(AcceptLoopAsync);
    }

    public async Task BroadcastAsync(byte[] payload, bool fragmentBytes = false)
    {
        foreach (KeyValuePair<Guid, TcpClient> pair in _clients)
        {
            TcpClient client = pair.Value;
            if (!client.Connected)
            {
                RemoveClient(pair.Key);
                continue;
            }

            try
            {
                NetworkStream stream = client.GetStream();
                if (!fragmentBytes)
                {
                    await stream.WriteAsync(payload).ConfigureAwait(false);
                }
                else
                {
                    // Chia nhỏ gói tin từng đoạn 5 byte để kiểm thử cắt khung nối mảng
                    const int chunkSize = 5;
                    for (int offset = 0; offset < payload.Length; offset += chunkSize)
                    {
                        int count = Math.Min(chunkSize, payload.Length - offset);
                        await stream.WriteAsync(payload.AsMemory(offset, count)).ConfigureAwait(false);
                        await Task.Delay(15).ConfigureAwait(false);
                    }
                }

                await stream.FlushAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                RemoveClient(pair.Key);
            }
        }
    }

    public void DropAllConnections()
    {
        foreach (Guid key in _clients.Keys.ToArray())
        {
            RemoveClient(key);
        }
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
                client.NoDelay = true;
                Guid id = Guid.NewGuid();
                _clients[id] = client;
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {DeviceLabel} (127.0.0.1:{Port}) -> ORIO đã kết nối.");
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }
        }
    }

    private void RemoveClient(Guid id)
    {
        if (_clients.TryRemove(id, out TcpClient? client))
        {
            client.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        _listener.Stop();
        DropAllConnections();

        if (_acceptLoop is not null)
        {
            try { await _acceptLoop.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }

        _cts.Dispose();
    }
}
