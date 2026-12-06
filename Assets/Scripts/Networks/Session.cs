using Assets.Scripts.Commons;
using Assets.Scripts.Controllers;
using Assets.Scripts.GraphicCustoms;
using Assets.Scripts.IOs;
using Assets.Scripts.Services;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Assets.Scripts.Networks
{
    public class Session
    {
        private const int ConnectTimeoutMs = 5000;

        private sealed class Connection
        {
            public readonly CancellationTokenSource cancellation = new CancellationTokenSource();
            public readonly CancellationToken token;
            public readonly BlockingCollection<Message> outgoing = new BlockingCollection<Message>();
            public readonly ConcurrentQueue<Message> incoming = new ConcurrentQueue<Message>();
            public readonly ConcurrentQueue<Message> background = new ConcurrentQueue<Message>();
            public volatile Stream stream;
            public BinaryReader reader;
            public BinaryWriter writer;
            public sbyte[] key;
            public int readKeyIndex;
            public int writeKeyIndex;

            public Connection()
            {
                token = cancellation.Token;
            }
        }

        private readonly object connectionLock = new object();
        private readonly Controller controller;
        private volatile Connection connection;

        public List<int> iconRequest = new List<int>();

        public Session(Controller controller)
        {
            this.controller = controller;
        }

        public void Connect(Server server)
        {
            lock (connectionLock)
            {
                if (connection != null)
                {
                    return;
                }

                var current = new Connection();
                connection = current;
                StartWorker(() => NetworkInit(current, server));
            }
        }

        private void NetworkInit(Connection current, Server server)
        {
            if (server.tunnelUri != null && TryConnect(current, server, server.tunnelUri))
            {
                return;
            }
            if (!current.token.IsCancellationRequested && TryConnect(current, server, null))
            {
                return;
            }

            Close(current);
        }

        private bool TryConnect(Connection current, Server server, Uri tunnelUri)
        {
            Stream stream = null;
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(current.token))
            {
                timeout.CancelAfter(ConnectTimeoutMs);
                try
                {
                    timeout.Token.ThrowIfCancellationRequested();
                    stream = tunnelUri != null
                        ? WebSocketStream.Connect(tunnelUri, timeout.Token)
                        : ConnectTcp(server.ip, server.port, timeout.Token);

                    Message version;
                    using (timeout.Token.Register(stream.Dispose))
                    {
                        current.reader = new BinaryReader(stream, Encoding.UTF8, true);
                        current.writer = new BinaryWriter(stream, Encoding.UTF8, true);
                        current.writer.Write((sbyte)MessageName.CONNECT_SERVER);
                        current.writer.Write((ushort)0);
                        current.writer.Flush();

                        current.key = ReadSessionKey(current.reader);
                        current.readKeyIndex = 0;
                        current.writeKeyIndex = 0;
                        version = ReadMessage(current);
                        if (version.id != MessageName.VERSION_SOURCE)
                        {
                            throw new IOException("The game server did not send its version.");
                        }
                    }

                    lock (connectionLock)
                    {
                        if (connection != current || timeout.IsCancellationRequested)
                        {
                            return false;
                        }

                        current.incoming.Enqueue(version);
                        current.stream = stream;
                        stream = null;
                        StartWorker(() => SenderMessage(current));
                        StartWorker(() => CollectorMessage(current));
                        StartWorker(() => CollectorMessage2(current));
                    }
                    return true;
                }
                catch (Exception error)
                {
                    if (!current.token.IsCancellationRequested)
                    {
                        string endpoint = tunnelUri?.Host ?? (server.ip + ":" + server.port);
                        Debug.LogWarning("Game connection to " + endpoint + " failed: " + error.Message);
                    }
                    return false;
                }
                finally
                {
                    stream?.Dispose();
                }
            }
        }

        private static Stream ConnectTcp(string host, int port, CancellationToken token)
        {
            var client = new TcpClient { NoDelay = true };
            try
            {
                using (token.Register(client.Close))
                {
                    client.ConnectAsync(host, port).GetAwaiter().GetResult();
                    return client.GetStream();
                }
            }
            catch
            {
                client.Close();
                throw;
            }
        }

        private static void StartWorker(ThreadStart work)
        {
            new Thread(work) { IsBackground = true }.Start();
        }

        public bool IsConnecting
        {
            get
            {
                var current = connection;
                return current != null && current.stream == null;
            }
        }

        public bool IsConnected()
        {
            return connection?.stream != null;
        }

        public void SendMessage(Message message)
        {
            connection?.outgoing.Add(message);
        }

        public void Update()
        {
            var current = connection;
            while (current?.stream != null && current == connection && !Controller.isStopReadMessage
                && current.incoming.TryDequeue(out Message message))
            {
                controller.OnMessage(message);
            }
        }

        public void Close()
        {
            Close(connection);
            iconRequest.Clear();
        }

        private void Close(Connection current)
        {
            lock (connectionLock)
            {
                if (current == null || connection != current)
                {
                    return;
                }

                connection = null;
                current.cancellation.Cancel();
                current.stream?.Dispose();
                current.cancellation.Dispose();
            }
        }

        private static sbyte[] ReadSessionKey(BinaryReader reader)
        {
            if (reader.ReadSByte() != MessageName.CONNECT_SERVER)
            {
                throw new IOException("The game server did not send a session key.");
            }

            int length = (reader.ReadByte() << 8) | reader.ReadByte();
            int keyLength = reader.ReadSByte();
            if (keyLength <= 0 || length != keyLength + 1)
            {
                throw new IOException("The game server sent an invalid session key.");
            }

            var key = new sbyte[keyLength];
            key[0] = reader.ReadSByte();
            for (int i = 1; i < key.Length; i++)
            {
                key[i] = (sbyte)(reader.ReadSByte() ^ key[i - 1]);
            }
            return key;
        }

        private static sbyte ApplyKey(sbyte[] key, ref int index, sbyte value)
        {
            sbyte result = (sbyte)(key[index++] ^ value);
            if (index == key.Length)
            {
                index = 0;
            }
            return result;
        }

        private static void WriteMessage(Connection current, Message message)
        {
            sbyte[] data = message.GetData();
            int length = data?.Length ?? 0;
            var writer = current.writer;
            writer.Write(ApplyKey(current.key, ref current.writeKeyIndex, message.id));
            writer.Write(ApplyKey(current.key, ref current.writeKeyIndex, (sbyte)(length >> 8)));
            writer.Write(ApplyKey(current.key, ref current.writeKeyIndex, (sbyte)length));
            for (int i = 0; i < length; i++)
            {
                writer.Write(ApplyKey(current.key, ref current.writeKeyIndex, data[i]));
            }
            writer.Flush();
        }

        private static sbyte ReadKey(Connection current)
        {
            return ApplyKey(current.key, ref current.readKeyIndex, current.reader.ReadSByte());
        }

        private static Message ReadMessage(Connection current)
        {
            sbyte id = ReadKey(current);
            int length;
            if (id == MessageName.VERSION_SOURCE || id == -22 || id == MessageName.UPDATE_DATA)
            {
                int low = ReadKey(current) + 128;
                int middle = ReadKey(current) + 128;
                int high = ReadKey(current) + 128;
                length = (high << 16) | (middle << 8) | low;
            }
            else
            {
                length = ((ReadKey(current) & 0xFF) << 8) | (ReadKey(current) & 0xFF);
            }

            byte[] bytes = current.reader.ReadBytes(length);
            if (bytes.Length != length)
            {
                throw new EndOfStreamException();
            }
            sbyte[] data = new sbyte[length];
            for (int i = 0; i < length; i++)
            {
                data[i] = ApplyKey(current.key, ref current.readKeyIndex, (sbyte)bytes[i]);
            }
            return new Message(id, data);
        }

        private void SenderMessage(Connection current)
        {
            try
            {
                while (!current.token.IsCancellationRequested)
                {
                    WriteMessage(current, current.outgoing.Take(current.token));
                }
            }
            catch (Exception)
            {
                Close(current);
            }
        }

        private void CollectorMessage(Connection current)
        {
            try
            {
                while (!current.token.IsCancellationRequested)
                {
                    Message message = ReadMessage(current);
                    if (message.id == MessageName.UPDATE_DATA || message.id == -22)
                    {
                        current.background.Enqueue(message);
                    }
                    else
                    {
                        current.incoming.Enqueue(message);
                    }
                    Thread.Sleep(1);
                }
            }
            catch (Exception)
            {
                Close(current);
            }
        }

        private void CollectorMessage2(Connection current)
        {
            while (!current.token.IsCancellationRequested)
            {
                try
                {
                    while (!current.token.IsCancellationRequested && current.background.TryDequeue(out Message message))
                    {
                        controller.OnMessage(message);
                    }
                    while (!current.token.IsCancellationRequested && iconRequest.Count > 0)
                    {
                        int id = iconRequest[0];
                        sbyte[] array = null;
                        try
                        {
                            string hex = Rms.LoadString("icon_" + GraphicManager.instance.versionImage + "_" + id);
                            string key = GraphicManager.instance.versionImage + "" + GraphicManager.instance.versionImage;
                            array = Utils.Cast(Convert.FromBase64String(GraphicManager.instance.Decrypt(GraphicManager.instance.HexToString(hex), key)));
                        }
                        catch
                        {
                        }
                        if (array != null)
                        {
                            GraphicManager.instance.datas.Add(id, array);
                        }
                        else
                        {
                            Service.instance.RequestIcon(id);
                        }
                        iconRequest.RemoveAt(0);
                    }
                }
                catch
                {
                }
                Thread.Sleep(1);
            }
        }
    }
}
