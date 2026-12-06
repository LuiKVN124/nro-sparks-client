using System;
using System.IO;
using System.Net.WebSockets;
using System.Threading;

namespace Assets.Scripts.Networks
{
    internal sealed class WebSocketStream : Stream
    {
        private readonly ClientWebSocket socket;
        private readonly byte[] readBuffer = new byte[8192];
        private readonly MemoryStream writeBuffer = new MemoryStream();
        private int readOffset;
        private int readCount;
        private int disposed;

        private WebSocketStream(ClientWebSocket socket)
        {
            this.socket = socket;
        }

        public static Stream Connect(Uri uri, CancellationToken token)
        {
            var socket = new ClientWebSocket();
            try
            {
                socket.ConnectAsync(uri, token).GetAwaiter().GetResult();
                return new WebSocketStream(socket);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        private bool TryFillReadBuffer()
        {
            while (readOffset == readCount)
            {
                var result = socket.ReceiveAsync(new ArraySegment<byte>(readBuffer), CancellationToken.None)
                    .GetAwaiter().GetResult();
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return false;
                }
                if (result.MessageType != WebSocketMessageType.Binary)
                {
                    throw new IOException("Expected binary data from the game tunnel.");
                }

                readOffset = 0;
                readCount = result.Count;
            }
            return true;
        }

        public override int ReadByte()
        {
            return TryFillReadBuffer() ? readBuffer[readOffset++] : -1;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count == 0 || !TryFillReadBuffer())
            {
                return 0;
            }

            int copied = Math.Min(count, readCount - readOffset);
            Buffer.BlockCopy(readBuffer, readOffset, buffer, offset, copied);
            readOffset += copied;
            return copied;
        }

        public override void WriteByte(byte value)
        {
            writeBuffer.WriteByte(value);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            writeBuffer.Write(buffer, offset, count);
        }

        public override void Flush()
        {
            // BinaryWriter flushes once per game packet.
            if (writeBuffer.Length > 0)
            {
                var contents = new ArraySegment<byte>(writeBuffer.GetBuffer(), 0, (int)writeBuffer.Length);
                socket.SendAsync(contents, WebSocketMessageType.Binary, true, CancellationToken.None)
                    .GetAwaiter().GetResult();
                writeBuffer.SetLength(0);
            }
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing && Interlocked.Exchange(ref disposed, 1) == 0)
            {
                socket.Dispose();
                writeBuffer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
