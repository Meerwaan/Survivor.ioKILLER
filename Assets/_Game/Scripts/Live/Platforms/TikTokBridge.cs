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
    /// growing delay (1 s to 10 s: the source is local, it is just not started yet), tries the IPv4 and IPv6 loopback
    /// spellings of the address, and every LiveEvents call goes through <see cref="PostedLiveSink"/> to the main
    /// thread. Stopped cleanly in OnDestroy. LiveMode's operator panel reads <see cref="SourceMissing"/>,
    /// <see cref="SourceOpen"/>, <see cref="Connected"/> and <see cref="SecondsSinceLastEvent"/>.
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
        /// <summary>"TikFinity" or "le pont Tools/LiveBridge", for the operator's messages.</summary>
        public string SourceName => sourceName ?? "";
        /// <summary>Seconds since the last event of the live (-1: none yet), see <see cref="TikTokEvents.SecondsSinceLastEvent"/>.</summary>
        public float SecondsSinceLastEvent => decoder?.SecondsSinceLastEvent ?? -1f;
        /// <summary>No source answered on any address yet (TikFinity closed, wrong port): what the operator should check.</summary>
        public bool SourceMissing => missing;

        /// <summary>A sane bound for one event: a gift event with pictures is a few KB.</summary>
        const int MaxMessageBytes = 1 << 20;

        PostedLiveSink sink;
        TikTokEvents decoder;
        CancellationTokenSource cts;
        Task loop;
        Timer ticker;
        volatile bool sourceOpen, missing;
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
                missing = true;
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
            var addresses = Addresses(uri);
            loop = Task.Run(() => Run(addresses, token));
            ticker = new Timer(_ => SafeTick(), null, 1000, 1000);
        }

        /// <summary>
        /// The configured address, plus the other loopback spelling of it: a local server may listen on IPv4 only
        /// (127.0.0.1) or on IPv6 only ([::1], what "localhost" means to some Node / Electron apps such as TikFinity).
        /// </summary>
        static Uri[] Addresses(Uri uri)
        {
            string host = uri.Host.Trim('[', ']');
            bool loopback = host == "127.0.0.1" || host == "::1" || host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
            if (!loopback) return new[] { uri };
            var list = new System.Collections.Generic.List<Uri> { uri };
            foreach (var alt in new[] { "127.0.0.1", "[::1]" })
            {
                if (alt.Trim('[', ']') == host) continue;
                if (Uri.TryCreate($"{uri.Scheme}://{alt}:{uri.Port}{uri.PathAndQuery}", UriKind.Absolute, out var other)) list.Add(other);
            }
            return list.ToArray();
        }

        void SafeTick()
        {
            try { decoder?.Tick(); }
            catch (Exception e) { LiveEvents.Post(() => Debug.LogException(e)); }
        }

        /// <summary>What one connection attempt gave.</summary>
        sealed class Attempt
        {
            public bool opened;
            public string reason = "connexion perdue";
        }

        /// <summary>
        /// Connects, reads until the socket drops, reconnects. Each round tries every address, starting with the one
        /// that worked last; a dropped connection comes back after 1 s, a missing source is retried every 1 to 10 s.
        /// </summary>
        async Task Run(Uri[] addresses, CancellationToken ct)
        {
            var buffer = new byte[16 * 1024];
            var message = new MemoryStream();
            int delayMs = 1000;
            int current = 0;
            bool reportedMissing = false;

            while (!ct.IsCancellationRequested)
            {
                var attempt = new Attempt();
                for (int k = 0; k < addresses.Length && !attempt.opened && !ct.IsCancellationRequested; k++)
                {
                    int index = (current + k) % addresses.Length;
                    attempt = await Session(addresses[index], buffer, message, ct).ConfigureAwait(false);
                    if (!attempt.opened) continue;
                    current = index;
                    delayMs = 1000;
                    reportedMissing = false;
                    missing = false;
                }
                sourceOpen = false;
                if (ct.IsCancellationRequested) break;

                if (attempt.opened) decoder.SocketClosed($"{sourceName} : {attempt.reason}, reconnexion…");
                else
                {
                    missing = true;
                    if (!reportedMissing)
                    {
                        // Said once, then silent retries: the console stays readable while the owner starts the source.
                        reportedMissing = true;
                        string hint = sourceName == "TikFinity"
                            ? "ouvre TikFinity et connecte-le à ton live, ou corrige tikfinityUrl dans survis_config.json"
                            : "lance Tools/LiveBridge (node bridge.js ton_pseudo, ou --fake pour tester)";
                        sink.Connection(TikTokEvents.ConnectionName, false,
                            $"{sourceName} introuvable sur {addresses[0]} ({attempt.reason}) : {hint}. Nouvel essai automatique.");
                    }
                }

                try { await Task.Delay(delayMs, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
                delayMs = Math.Min(delayMs * 2, 10000);
            }
        }

        /// <summary>One connection to <paramref name="uri"/>: opens it (5 s at most), then reads until it drops.</summary>
        async Task<Attempt> Session(Uri uri, byte[] buffer, MemoryStream message, CancellationToken ct)
        {
            var attempt = new Attempt();
            using (var ws = new ClientWebSocket())
            {
                try
                {
                    using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        connectTimeout.CancelAfter(5000);
                        await ws.ConnectAsync(uri, connectTimeout.Token).ConfigureAwait(false);
                    }
                    attempt.opened = true;
                    sourceOpen = true;
                    missing = false;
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
                            attempt.reason = $"{sourceName} a fermé la connexion";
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
                    // shutting down: the caller stops
                }
                catch (Exception e)
                {
                    attempt.reason = e.GetBaseException().Message;
                }
            }
            return attempt;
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
