using System;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// Reads a Twitch channel's chat anonymously (read-only IRC, no account, no token): messages, Bits, subs, gift
    /// subs, raids, decoded by <see cref="TwitchIrc"/> and pushed into LiveEvents through <see cref="PostedLiveSink"/>.
    /// LiveMode adds it when LiveConfig.twitchChannel is set. Follows would need the owner's account: not in this version.
    ///
    /// One background thread: TLS to irc.chat.twitch.tv:6697, "CAP REQ" for tags and commands, PASS SCHMOOPIIE +
    /// NICK justinfanNNNN (Twitch's anonymous login), JOIN #channel. It answers PING, sends its own PING every minute
    /// and treats 2.5 minutes of silence as a dead link; it reconnects at once on RECONNECT, otherwise after a growing
    /// delay (2 s to 60 s). OnDestroy closes the socket, which wakes the blocked read, and joins the thread.
    /// </summary>
    public class TwitchChat : MonoBehaviour
    {
        /// <summary>The channel is joined: chat is arriving.</summary>
        public bool Connected { get; private set; }
        /// <summary>The channel read (lowercase, no '#').</summary>
        public string Channel { get; private set; }

        const string Host = "irc.chat.twitch.tv";
        const int Port = 6697;
        const int PingEveryMs = 60_000;
        const int SilenceLimitMs = 150_000;

        PostedLiveSink sink;
        TwitchIrc decoder;
        Thread thread;
        volatile bool stopping;
        readonly ManualResetEvent wake = new ManualResetEvent(false);
        readonly object io = new object();
        TcpClient tcp;     // under io: Stop closes it from the main thread
        StreamWriter writer; // under io: the ping timer writes too

        void Start()
        {
            var config = LiveConfig.Current;
            Channel = (config.twitchChannel ?? "").Trim().TrimStart('#').ToLowerInvariant();
            if (Channel.Length == 0)
            {
                enabled = false;
                return;
            }
            sink = new PostedLiveSink();
            sink.ConnectionChanged = (platform, on, _) =>
            {
                if (platform == TwitchIrc.ConnectionName) Connected = on;
            };
            decoder = new TwitchIrc(sink, config.twitchPrimeValue, config.twitchSubTier1, config.twitchSubTier2, config.twitchSubTier3);
            thread = new Thread(Run) { IsBackground = true, Name = "SURVIS Twitch chat" };
            thread.Start();
        }

        void Run()
        {
            var random = new System.Random();
            int backoffMs = 2000;
            bool warned = false;

            while (!stopping)
            {
                bool joined = false, quick = false;
                string reason = "connexion fermée par Twitch";
                Timer pinger = null;
                try
                {
                    var client = new TcpClient();
                    lock (io)
                    {
                        if (stopping) { client.Close(); break; }
                        tcp = client;
                    }
                    if (!client.ConnectAsync(Host, Port).Wait(10_000)) throw new TimeoutException("Twitch ne répond pas");
                    client.ReceiveTimeout = SilenceLimitMs;
                    client.SendTimeout = 10_000;

                    var ssl = new SslStream(client.GetStream(), false);
                    ssl.AuthenticateAsClient(Host);
                    var reader = new StreamReader(ssl, new UTF8Encoding(false), false, 8192);
                    lock (io) writer = new StreamWriter(ssl, new UTF8Encoding(false), 1024) { NewLine = "\r\n", AutoFlush = true };

                    decoder.Nick = "justinfan" + random.Next(10_000, 99_999_999);
                    Send("CAP REQ :twitch.tv/tags twitch.tv/commands");
                    Send("PASS SCHMOOPIIE");
                    Send("NICK " + decoder.Nick);
                    Send("JOIN #" + Channel);
                    pinger = new Timer(_ => Send("PING :tmi.twitch.tv"), null, PingEveryMs, PingEveryMs);

                    string line;
                    while (!stopping && (line = reader.ReadLine()) != null)
                    {
                        var reply = decoder.Handle(line, out string payload);
                        if (reply == TwitchIrc.Reply.Pong) Send("PONG :" + payload);
                        else if (reply == TwitchIrc.Reply.Joined && !joined)
                        {
                            joined = true;
                            warned = false;
                            backoffMs = 2000;
                            sink.Connection(TwitchIrc.ConnectionName, true, "#" + Channel);
                        }
                        else if (reply == TwitchIrc.Reply.Notice && !stopping)
                        {
                            string text = payload;
                            LiveEvents.Post(() => Debug.LogWarning($"[SURVIS] Twitch #{Channel} : {text}"));
                        }
                        else if (reply == TwitchIrc.Reply.Reconnect)
                        {
                            reason = "Twitch redémarre son serveur";
                            quick = true;
                            break;
                        }
                    }
                }
                catch (Exception e)
                {
                    if (!stopping) reason = e.GetBaseException().Message;
                }
                finally
                {
                    pinger?.Dispose();
                    lock (io)
                    {
                        writer = null;
                        try { tcp?.Close(); }
                        catch (Exception) { /* already closed */ }
                        tcp = null;
                    }
                }
                if (stopping) break;

                if (joined) sink.Connection(TwitchIrc.ConnectionName, false, $"#{Channel} : {reason}, reconnexion…");
                else if (!warned)
                {
                    // Once, then silent retries until it works again.
                    warned = true;
                    sink.Connection(TwitchIrc.ConnectionName, false, $"impossible de lire #{Channel} ({reason}), nouvel essai automatique");
                }

                int waitMs = quick ? 300 : backoffMs + random.Next(0, 1000);
                if (!quick) backoffMs = Math.Min(backoffMs * 2, 60_000);
                if (wake.WaitOne(waitMs)) break; // Stop() was called
            }
        }

        /// <summary>One line to the server; a broken link is ignored here (the reading loop sees it and reconnects).</summary>
        void Send(string line)
        {
            lock (io)
            {
                try { writer?.WriteLine(line); }
                catch (Exception) { /* the reader handles the reconnection */ }
            }
        }

        void OnApplicationQuit() => Stop();

        void OnDestroy() => Stop();

        void Stop()
        {
            if (thread == null) return;
            stopping = true;
            sink?.Close();
            wake.Set();
            lock (io)
            {
                try { tcp?.Close(); } // wakes the blocked read
                catch (Exception) { /* already closed */ }
            }
            thread.Join(1500); // a background thread: if TLS is stuck, it dies with the process anyway
            thread = null;
            Connected = false;
        }
    }
}
