using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using DualDsense.Core.GameBridge;

namespace DualDsense.App.Bridge;

/// <summary>
/// Servidor UDP local (127.0.0.1) compatível com o protocolo dos mods de gatilhos adaptativos para PC.
/// Só escuta no localhost: nada de fora do PC consegue mandar comandos.
/// </summary>
public sealed class UdpBridge : IDisposable
{
    private readonly Func<(bool Connected, int Battery)> _status;
    private readonly Action<GameCommand> _dispatch;
    private CancellationTokenSource? _cts;
    private UdpClient? _client;

    public UdpBridge(Func<(bool Connected, int Battery)> status, Action<GameCommand> dispatch)
    {
        _status = status;
        _dispatch = dispatch;
    }

    public int Port { get; private set; }
    public bool IsRunning => _client is not null;
    public string? Error { get; private set; }
    public DateTime? LastPacketAt { get; private set; }

    /// <summary>Um pacote válido chegou. Disparado fora da thread da interface.</summary>
    public event Action? PacketReceived;

    public bool Start(int port)
    {
        Stop();
        try
        {
            _client = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
            // SIO_UDP_CONNRESET = falso: um jogo que fechou não derruba a recepção com ConnectionReset.
            const int SioUdpConnReset = -1744830452;
            _client.Client.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
            Port = port;
            Error = null;
        }
        catch (SocketException ex)
        {
            _client = null;
            Error = ex.SocketErrorCode == SocketError.AddressAlreadyInUse
                ? $"A porta {port} já está em uso. Outro programa de controle pode estar aberto."
                : ex.Message;
            return false;
        }

        _cts = new CancellationTokenSource();
        _ = ReceiveLoopAsync(_client, _cts.Token);
        return true;
    }

    public void Stop()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _client?.Dispose();
        _client = null;
    }

    private async Task ReceiveLoopAsync(UdpClient client, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            UdpReceiveResult packet;
            try
            {
                packet = await client.ReceiveAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                // No Windows, uma resposta anterior que não foi entregue gera ConnectionReset aqui: ignorar.
                continue;
            }

            IReadOnlyList<GameCommand> commands = UdpProtocol.Parse(packet.Buffer);
            foreach (var command in commands)
            {
                _dispatch(command);
            }

            if (commands.Count > 0)
            {
                LastPacketAt = DateTime.Now;
                PacketReceived?.Invoke();
            }

            try
            {
                var (connected, battery) = _status();
                byte[] response = UdpProtocol.BuildResponse(connected, battery, DateTime.Now);
                await client.SendAsync(response, packet.RemoteEndPoint, token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException or OperationCanceledException)
            {
                Debug.WriteLine($"Resposta UDP não enviada: {ex.Message}");
            }
        }
    }

    public void Dispose() => Stop();
}
