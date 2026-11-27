using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Survivor
{
    /// <summary>
    /// Reads TikTok LIVE events from a local WebSocket and pushes them into LiveEvents. LiveMode adds it when
    /// LiveConfig.tiktok is on. Two sources, picked by LiveConfig.tiktokSource, speaking the same {"event", "data"}
    /// messages (decoded by <see cref="TikTokEvents"/>):
    /// - "tikfinity": the TikFinity desktop app (ws://127.0.0.1:21213 by default), the main path;
    /// - "bridge": our Node program Tools/LiveBridge (ws://127.0.0.1:21214), the fallback, and its --fake mode for tests.
    ///
    /// The socket runs as a Task on the thread pool (ClientWebSocket, frames of any size reassembled), reconnects with a
    /// growing delay (1 s to 10 s: the source is local, it is just not started yet), and every LiveEvents call goes
    /// through <see cref="PostedLiveSink"/> to the main thread. Stopped cleanly in OnDestroy.
    /// </summary>
    public class TikTokBridge : MonoBehaviour
    {
        /// <summary>Events are arriving from a TikTok live (not just "the local socket is open").</summary>
        public bool Connected { get; private set; }
        /// <summary>The local socket is open (TikFinity / the bridge runs), whether or not a live is attached.</summary>
        public bool SourceOpen => sourceOpen;
        /// <summary>The address in use (from LiveConfig).</summary>
        public string Url { get; private set; }
        /// <summary>Last status line from the decoder (what the bridge is doing while it retries).</summary>
        public string Status => decoder?.Status ?? "";

        /// <summary>A sane bound for one event: a gift event with pictures is a few KB.</summary>
        const int MaxMessageBytes = 1 << 20;

        PostedLiveSink sink;
        TikTokEvents decoder;
        CancellationTokenSource cts;
        Task loop;
        Timer ticker;
        volatile bool sourceOpen;
        string sourceName;
        int badMessages;

        void Start()
        {
            var config = LiveConfig.Current;
            Url = config.TikTokUrl;
            sourceName = config.UseTikFinity ? "TikFinity" : "le pont Tools/LiveBridge";
            if (!Uri.TryCreate(Url, UriKind.Absolute, out var uri))
            {
                Debug.LogWarning($"[SURVIS] TikTok : adresse invalide \"{Url}\" (survis_config.json).");
                enabled = false;
                return;
            }

            sink = new PostedLiveSink();
            sink.ConnectionChanged = (platform, on, _) =>
            {
                if (platform == TikTokEvents.ConnectionName) Connected = on;
            };
            decoder = new TikTokEvents(sink, config.tiktokSubValue, config.UseTikFinity ? "TikFinity" : "le pont");
            cts = new CancellationTokenSource();
            var token = cts.Token;
            loop = Task.Run(() => Run(uri, token));
            ticker = new Timer(_ => SafeTick(), null, 1000, 1000);
        }

        void SafeTick()
        {
            try { decoder?.Tick(); }
            catch (Exception e) { LiveEvents.Post(() => Debug.LogException(e)); }
        }

        async Task Run(Uri uri, CancellationToken ct)
        {
            var buffer = new byte[16 * 1024];
            var message = new MemoryStream();
            int delayMs = 1000;
            bool reportedMissing = false;

            while (!ct.IsCancellationRequested)
            {
                bool opened = false;
                string reason = "connexion perdue";
                using (var ws = new ClientWebSocket())
                {
                    try
                    {
                        using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
                        {
                            connectTimeout.CancelAfter(5000);
                            await ws.ConnectAsync(uri, connectTimeout.Token).ConfigureAwait(false);
                        }
                        opened = true;
                        sourceOpen = true;
                        delayMs = 1000;
                        reportedMissing = false;
                        decoder.SocketOpened(uri.ToString());

                        while (ws.State == WebSocketState.Open)
                        {
                            message.SetLength(0);
                            WebSocketReceiveResult r;
                            do
                            {
                                r = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct).ConfigureAwait(false);
                                if (r.MessageType == WebSocketMessageType.Close) break;
                                if (message.Length + r.Count > MaxMessageBytes) throw new InvalidDataException("message trop gros");
                                message.Write(buffer, 0, r.Count);
                            } while (!r.EndOfMessage);

                            if (r.MessageType == WebSocketMessageType.Close)
                            {
                                reason = $"{sourceName} a fermé la connexion";
                                try { await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None).ConfigureAwait(false); }
                                catch (Exception) { /* already gone */ }
                                break;
                            }
                            if (r.MessageType != WebSocketMessageType.Text) continue;
                            Handle(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length));
                        }
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception e)
                    {
                        reason = e.GetBaseException().Message;
                    }
                }
                sourceOpen = false;
                if (ct.IsCancellationRequested) break;

                if (opened) decoder.SocketClosed($"{sourceName} : {reason}, reconnexion…");
                else if (!reportedMissing)
                {
                    // Said once, then silent retries: the console stays readable while the owner starts the source.
                    reportedMissing = true;
                    string hint = sourceName == "TikFinity"
                        ? "ouvre TikFinity et connecte-le à ton live, ou corrige tikfinityUrl dans survis_config.json"
                        : "lance Tools/LiveBridge (node bridge.js ton_pseudo, ou --fake pour tester)";
                    sink.Connection(TikTokEvents.ConnectionName, false, $"{sourceName} introuvable sur {uri} ({reason}) : {hint}. Nouvel essai automatique.");
                }

                try { await Task.Delay(delayMs, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
                delayMs = Math.Min(delayMs * 2, 10000);
            }
        }

        /// <summary>One message; a decoding bug costs that message, not the connection (and is logged once).</summary>
        void Handle(string text)
        {
            try { decoder.HandleMessage(text); }
            catch (Exception e)
            {
                if (Interlocked.Increment(ref badMessages) == 1)
                    LiveEvents.Post(() => Debug.LogWarning($"[SURVIS] TikTok : message ignoré ({e.Message}) : {Clip(text)}"));
            }
        }

        static string Clip(string s) => s == null ? "" : s.Length <= 300 ? s : s.Substring(0, 300) + "…";

        void OnApplicationQuit() => Stop();

        void OnDestroy() => Stop();

        void Stop()
        {
            if (cts == null) return;
            sink?.Close(); // nothing more reaches LiveEvents, not even the "disconnected" of our own shutdown
            ticker?.Dispose();
            ticker = null;
            cts.Cancel();
            try { loop?.Wait(1000); }
            catch (Exception) { /* cancelled */ }
            cts.Dispose();
            cts = null;
            Connected = false;
        }
    }
}
