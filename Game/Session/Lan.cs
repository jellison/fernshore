using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Trusted LAN only. Call all public methods from the game thread.
// Wire format: big-endian uint32 byte count followed by one UTF-8 JSON message.
public sealed class Lan : IDisposable
{
    const int MaxFrame = 4 * 1024 * 1024, MaxPeers = 12;
    const int MaxQueued = MaxFrame + 1024 * 1024, MaxMessages = 128;
    const int IoBudget = 256 * 1024;
    static readonly UTF8Encoding Utf8 = new(false, true);
    readonly Dictionary<int, Peer> peers = new();
    Socket listener;
    int nextId;
    bool disposed;

    sealed class Peer
    {
        public readonly int Id;
        public readonly Socket Link;
        public readonly Queue<byte[]> Outgoing = new();
        public readonly byte[] Header = new byte[4];
        public byte[] Incoming;
        public int Received, Sent, Queued;
        public long LastFrame = Environment.TickCount64;
        public Task<string> Dial;
        public CancellationTokenSource Cancel;
        public bool Ready;
        public string Error;

        public Peer(int id, Socket socket)
        {
            Id = id;
            Link = socket;
            Incoming = Header;
            Link.NoDelay = true;
            Link.Blocking = false;
        }

        public void Close(string reason)
        {
            if (Error != null) return;
            Error = reason;
            Cancel?.Cancel();
            Cancel?.Dispose();
            Link.Dispose();
            Outgoing.Clear();
            Incoming = Header;
        }

        public void Flush()
        {
            int budget = IoBudget;
            for (int calls = 0; calls < 32 && budget > 0 && Outgoing.TryPeek(out var bytes); calls++)
            {
                int n = Link.Send(bytes, Sent, Math.Min(bytes.Length - Sent, budget),
                    SocketFlags.None, out var error);
                if (error == SocketError.WouldBlock) break;
                if (error != SocketError.Success || n <= 0) { Close("Connection lost"); break; }
                Sent += n;
                budget -= n;
                if (Sent == bytes.Length)
                {
                    Queued -= Outgoing.Dequeue().Length;
                    Sent = 0;
                }
            }
        }

        public void Read(Action<int,string> message)
        {
            int budget = IoBudget;
            for (int calls = 0; calls < 64 && budget > 0 && Error == null; calls++)
            {
                int n = Link.Receive(Incoming, Received, Math.Min(Incoming.Length - Received, budget),
                    SocketFlags.None, out var error);
                if (error == SocketError.WouldBlock) return;
                if (error != SocketError.Success || n <= 0) { Close("Connection closed"); return; }
                budget -= n;
                Received += n;
                if (Received != Incoming.Length) continue;
                Received = 0;
                if (Incoming == Header)
                {
                    int length = BinaryPrimitives.ReadInt32BigEndian(Header);
                    if (length < 1 || length > MaxFrame) { Close("Invalid message length"); return; }
                    Incoming = new byte[length];
                    continue;
                }
                string text;
                try { text = Utf8.GetString(Incoming); }
                catch (DecoderFallbackException) { Close("Invalid message encoding"); return; }
                Incoming = Header;
                LastFrame = Environment.TickCount64;
                message(Id, text);
            }
        }
    }

    public void Listen(int port) => Listen(port, IPAddress.Any);

    internal void Listen(int port, IPAddress bind)
    {
        EnsureIdle();
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            socket.Blocking = false;
            socket.Bind(new IPEndPoint(bind, port));
            socket.Listen(MaxPeers);
            listener = socket;
        }
        catch { socket.Dispose(); throw; }
    }

    void EnsureIdle()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (listener != null || peers.Count != 0) throw new InvalidOperationException("Session already active");
    }

    public void Connect(string address, int port)
    {
        EnsureIdle();
        var guest = new Peer(0, new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp));
        peers.Add(0, guest);
        guest.Cancel = new CancellationTokenSource(TimeSpan.FromSeconds(7));
        var token = guest.Cancel.Token;
        guest.Dial = Task.Run(async () =>
        {
            try
            {
                await guest.Link.ConnectAsync(address, port, token).ConfigureAwait(false);
                return (string)null;
            }
            catch (Exception e) when (e is SocketException or OperationCanceledException or ArgumentException or ObjectDisposedException)
            {
                return token.IsCancellationRequested ? "Connection timed out" : "Could not reach host";
            }
        });
    }

    public void Send(int peer, string text)
    {
        if (!peers.TryGetValue(peer, out var p) || p.Error != null) return;
        int size = Utf8.GetByteCount(text);
        if (size < 1 || size > MaxFrame) { p.Close("Invalid message length"); return; }
        if (p.Queued + size + 4 > MaxQueued || p.Outgoing.Count >= MaxMessages)
        {
            p.Close("Connection too slow");
            return;
        }
        var bytes = new byte[size + 4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, size);
        Utf8.GetBytes(text, bytes.AsSpan(4));
        p.Outgoing.Enqueue(bytes);
        p.Queued += bytes.Length;
        if (p.Ready && p.Outgoing.Count == 1) p.Flush();
    }

    // Nothing is expected from this one at the moment, so its silence means nothing.
    public void Keep(int peer)
    {
        if (peers.TryGetValue(peer, out var p)) p.LastFrame = Environment.TickCount64;
    }

    // Whether messages pile up here because the other side does not read them.
    public bool Behind(int peer) => peers.TryGetValue(peer, out var p) && p.Outgoing.Count > 8;

    public void Drop(int peer)
    {
        if (peers.TryGetValue(peer, out var p)) p.Close("Disconnected");
    }

    public void Poll(Action<int> connected, Action<int,string> message, Action<int,string> disconnected)
    {
        if (disposed) return;
        if (listener != null)
        {
            for (int i = 0; i < MaxPeers; ++i)
            {
                Socket link;
                try { link = listener.Accept(); }
                catch (SocketException) { break; }
                if (peers.Count >= MaxPeers) { link.Dispose(); continue; }
                int id = ++nextId;
                peers.Add(id, new Peer(id, link));
            }
        }
        foreach (var p in peers.Values.ToArray())
        {
            if (disposed) return;
            if (!p.Ready && p.Error == null)
            {
                if (p.Dial != null)
                {
                    if (!p.Dial.IsCompleted && !p.Cancel.IsCancellationRequested) continue;
                    string reason = p.Dial.IsCompletedSuccessfully ? p.Dial.Result : "Connection timed out";
                    p.Cancel.Dispose();
                    p.Cancel = null;
                    p.Dial = null;
                    if (reason != null) p.Close(reason);
                }
                if (p.Error == null)
                {
                    p.Ready = true;
                    p.LastFrame = Environment.TickCount64;
                    connected(p.Id);
                }
            }
            if (p.Error == null)
            {
                p.Flush();
                p.Read(message);
                if (Environment.TickCount64 - p.LastFrame >= 15000) p.Close("Connection timed out");
            }
            if (p.Error != null && peers.Remove(p.Id)) disconnected(p.Id, p.Error);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        listener?.Dispose();
        foreach (var p in peers.Values) p.Close("Session closed");
        peers.Clear();
    }

    public static string LocalAddress()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                            n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Select(n => n.GetIPProperties())
                .OrderByDescending(i => i.GatewayAddresses.Count > 0)
                .SelectMany(i => i.UnicastAddresses).Select(x => x.Address)
                .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                ?.ToString() ?? "127.0.0.1";
        }
        catch (Exception e) when (e is NetworkInformationException or PlatformNotSupportedException or SocketException)
        {
            return "127.0.0.1";
        }
    }
}
