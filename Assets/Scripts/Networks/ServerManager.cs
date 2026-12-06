using Assets.Scripts.Commons;
using Assets.Scripts.Controllers;
using Assets.Scripts.Dialogs;
using Assets.Scripts.Displays;
using Assets.Scripts.IOs;
using Assets.Scripts.Screens;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace Assets.Scripts.Networks
{
    public class ServerManager
    {
        public static ServerManager instance;

        public static string VERSION = "1.0.0";

        public static string LINKWEB = "https://nro-sparks.ntd177203.workers.dev";

        public static string SERVER_LIST_URL = "https://nro-sparks.ntd177203.workers.dev/api/client-servers";

        public static int LOGIN_VERSION = 1;

        public const int UPDATE_START = 0;

        public const int UPDATE_LOAD_RMS_COMPLETED = 1;

        public const int UPDATE_SERVER_COMPLETED = 2;

        public const int UPDATE_ALL_COMPLETED = 3;

        public ScreenManager screenManager;

        public Session session;

        public Controller controller;

        public List<Server> servers;

        public UnityWebRequest request;

        public int indexServer;

        public long timeGetData;

        public int statusUpdate;

        private bool isConnecting;

        public bool isLocal;

        public bool[] isUpdateCompleted;

        [Serializable]
        private class RemoteServerItem
        {
            public string name;
            public string tunnelUri;
            public string ip;
            public int port;
        }

        [Serializable]
        private class RemoteServerList
        {
            public RemoteServerItem[] servers;
        }

        public ServerManager(ScreenManager screenManager)
        {
            this.screenManager = screenManager;
            servers = new List<Server>();
            statusUpdate = UPDATE_START;
            timeGetData = Utils.CurrentTimeMillis();
            isLocal = false;
            if (isLocal)
            {
                servers.Add(CreateSparksServer());
                statusUpdate = UPDATE_SERVER_COMPLETED;
                indexServer = 0;
            }
            else
            {
                request = UnityWebRequest.Get(SERVER_LIST_URL);
                request.SendWebRequest();
            }
            isUpdateCompleted = new bool[12];
            controller = new Controller(screenManager);
            session = new Session(controller);
        }

        private static Server CreateSparksServer()
        {
            return new Server()
            {
                name = "SPARKS 1",
                tunnelUri = new Uri("wss://sandra-sydney-ethernet-internet.trycloudflare.com/"),
                ip = "192.168.1.38",
                port = 1707
            };
        }

        public void Update()
        {
            if (isConnecting && !session.IsConnecting)
            {
                isConnecting = false;
                if (!session.IsConnected())
                {
                    InfoDlg.Hide();
                    if (screenManager.currentScreen is SplashScreen)
                    {
                        if (screenManager.serverListScreen == null)
                        {
                            screenManager.serverListScreen = new ServerListScreen(screenManager);
                        }
                        screenManager.serverListScreen.SwitchToMe();
                    }
                    else
                    {
                        string text = "Không thể kết nối đến máy chủ " + servers[indexServer].name + "\nVui lòng thử lại sau";
                        DisplayManager.instance.StartDialogOk(text);
                    }
                }
            }
            if (statusUpdate == UPDATE_ALL_COMPLETED)
            {
                return;
            }
            if (statusUpdate == UPDATE_SERVER_COMPLETED)
            {
                statusUpdate = UPDATE_ALL_COMPLETED;
                if (servers.Count == 0)
                {
                    servers.Add(CreateSparksServer());
                }
                if (indexServer != -1)
                {
                    Connect();
                }
                else
                {
                    if (screenManager.serverListScreen == null)
                    {
                        screenManager.serverListScreen = new ServerListScreen(screenManager);
                    }
                    screenManager.serverListScreen.SwitchToMe();
                }
                return;
            }
            if (statusUpdate == UPDATE_LOAD_RMS_COMPLETED)
            {
                long now = Utils.CurrentTimeMillis();
                if (now - timeGetData < 10000)
                {
                    if (request != null && request.isDone)
                    {
                        try
                        {
                            if (request.result == UnityWebRequest.Result.Success)
                            {
                                string jsonText = request.downloadHandler.text;
                                RemoteServerList parsed = JsonUtility.FromJson<RemoteServerList>(jsonText);
                                if (parsed != null && parsed.servers != null && parsed.servers.Length > 0)
                                {
                                    servers.Clear();
                                    for (int i = 0; i < parsed.servers.Length; i++)
                                    {
                                        RemoteServerItem item = parsed.servers[i];
                                        Uri parsedTunnel = null;
                                        if (!string.IsNullOrEmpty(item.tunnelUri))
                                        {
                                            Uri.TryCreate(item.tunnelUri, UriKind.Absolute, out parsedTunnel);
                                        }
                                        servers.Add(new Server()
                                        {
                                            name = string.IsNullOrEmpty(item.name) ? "SPARKS 1" : item.name,
                                            tunnelUri = parsedTunnel,
                                            ip = string.IsNullOrEmpty(item.ip) ? "127.0.0.1" : item.ip,
                                            port = item.port > 0 ? item.port : 1707
                                        });
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning("Failed to parse remote server list: " + ex.Message);
                            servers.Clear();
                        }
                        finally
                        {
                            request = null;
                            statusUpdate = UPDATE_SERVER_COMPLETED;
                        }
                    }
                }
                else
                {
                    statusUpdate = UPDATE_SERVER_COMPLETED;
                }
            }
        }

        public void Init()
        {
            if (isLocal)
            {
                return;
            }
            try
            {
                indexServer = Rms.LoadInt("index_server");
                if (indexServer < 0)
                {
                    indexServer = 0;
                }
            }
            catch
            {
                indexServer = 0;
            }
            finally
            {
                statusUpdate = UPDATE_LOAD_RMS_COMPLETED;
            }
        }

        public void Connect()
        {
            if (indexServer < 0)
            {
                indexServer = 0;
            }
            else if (indexServer >= servers.Count)
            {
                indexServer = servers.Count - 1;
            }
            if (!session.IsConnected() && !session.IsConnecting)
            {
                isConnecting = true;
                InfoDlg.ShowWait();
                session.Connect(servers[indexServer]);
            }
        }

        public bool IsUpdateCompleted()
        {
            for (int i = 0; i < isUpdateCompleted.Length; i++)
            {
                if (!isUpdateCompleted[i])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
