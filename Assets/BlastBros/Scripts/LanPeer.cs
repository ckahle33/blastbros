using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace BlastBros
{
    internal abstract class MatchPeer : IDisposable
    {
        public const int MaxFrame = 32768;
        public int Seat { get; protected set; }
        public bool Ready;
        public float LastPacket;
        public bool Closed { get; protected set; }
        public virtual bool Connected() => true;
        public abstract void Send(MemoryStream frame, bool reliable = true);
        public virtual void Flush() { }
        public virtual void Pump(float now, Action<MatchPeer, BinaryReader> handle) { }
        public abstract void Dispose();
    }

    // TCP gives lobby messages, input changes and match results an ordered stream.
    // Never wait on a socket from Unity's update loop. Bound the work and storage
    // per player, including when a peer stops reading halfway through a frame.
    internal sealed class LanPeer : MatchPeer
    {
        internal const int Port = 27770;
        readonly Socket socket;
        readonly Task connect;
        readonly byte[] input = new byte[MaxFrame], output = new byte[MaxFrame * 2];
        readonly MemoryStream incoming;
        readonly BinaryReader reader;
        int received, pending;

        public LanPeer(Socket socket, int seat, float now)
        {
            this.socket = socket;
            Seat = seat;
            LastPacket = now;
            incoming = new MemoryStream(new byte[MaxFrame], 0, MaxFrame, true, true);
            reader = new BinaryReader(incoming);
            socket.NoDelay = true;
            socket.Blocking = false;
        }

        public LanPeer(IPAddress ip, float now)
            : this(new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp), 0, now)
        {
            connect = socket.ConnectAsync(new IPEndPoint(ip, Port));
        }

        public override bool Connected()
        {
            if (connect == null) return true;
            if (!connect.IsCompleted) return false;
            connect.GetAwaiter().GetResult();
            return true;
        }

        public override void Send(MemoryStream frame, bool reliable = true)
        {
            if (Closed) return;
            int n = (int)frame.Position;
            if (n < 3 || n > MaxFrame || pending + n > output.Length) { Dispose(); return; }
            var data = frame.GetBuffer();
            data[0] = (byte)n;
            data[1] = (byte)(n >> 8);
            Buffer.BlockCopy(data, 0, output, pending, n);
            pending += n;
        }

        // Each frame starts with its little-endian length including the header.
        public override void Pump(float now, Action<MatchPeer, BinaryReader> handle)
        {
            for (int j = 0; j < 4 && !Closed && socket.Poll(0, SelectMode.SelectRead); j++)
            {
                int count = socket.Receive(input, received, input.Length - received, SocketFlags.None);
                if (count == 0) { Dispose(); return; }
                received += count;
                int start = 0;
                while (received - start >= 2 && !Closed)
                {
                    int length = input[start] | (input[start + 1] << 8);
                    if (length < 3 || length > MaxFrame) throw new InvalidDataException();
                    if (received - start < length) break;
                    incoming.SetLength(length - 2);
                    Buffer.BlockCopy(input, start + 2, incoming.GetBuffer(), 0, length - 2);
                    incoming.Position = 0;
                    handle(this, reader);
                    if (incoming.Position != length - 2) throw new InvalidDataException();
                    LastPacket = now;
                    start += length;
                }
                received -= start;
                if (received > 0 && start > 0) Buffer.BlockCopy(input, start, input, 0, received);
            }
        }

        public override void Flush()
        {
            if (Closed || pending == 0) return;
            try
            {
                int sent = socket.Send(output, 0, pending, SocketFlags.None, out SocketError error);
                if (error == SocketError.WouldBlock) return;
                if (error != SocketError.Success || sent <= 0) { Dispose(); return; }
                pending -= sent;
                if (pending > 0) Buffer.BlockCopy(output, sent, output, 0, pending);
            }
            catch (SocketException) { Dispose(); }
        }

        public override void Dispose()
        {
            if (Closed) return;
            Closed = true;
            socket.Dispose();
            reader.Dispose();
        }
    }
}
