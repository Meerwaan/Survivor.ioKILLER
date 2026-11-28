using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Survivor
{
    /// <summary>
    /// The commentator's voice (Docs/ModeLive.md 21): Windows' own French voices (Julie, Paul, Hortense: the "OneCore"
    /// voices every Windows 10/11 has), nothing to install, nothing sent anywhere.
    ///
    /// How: one hidden PowerShell process lives as long as the live. It loads the Windows speech engine once, then reads
    /// one request per line on its input ("id, voice, rate, pitch, text in base64") and answers one line per request
    /// with the WAV in base64. A phrase takes 70 to 150 ms. Unity turns the WAV into an AudioClip and plays it on its own
    /// AudioSource, so F7 (AudioListener.volume) mutes it with the rest of the game and LIVE Studio hears it through the
    /// PC's sound like the game.
    ///
    /// Every phrase goes through <see cref="LiveSpeech.Phrase"/> (pronunciation) before the engine, and its WAV through
    /// <see cref="VoiceDsp"/> (EQ, de-esser, compressor, resampling, loudness) on the reader thread after: the frame
    /// only creates the clip.
    ///
    /// Never throws, never blocks the frame: the process is read on a background thread; if it can't start or dies
    /// three times, <see cref="Available"/> goes false and the commentator stays silent (the operator panel says it), and
    /// it is tried again 10 minutes later (a live runs all day).
    /// Windows only; anywhere else it is simply unavailable.
    /// </summary>
    public class LiveVoice : IDisposable
    {
        /// <summary>The PowerShell side. Only ASCII crosses the pipes (base64), so no console code page can garble a "é".</summary>
        const string Script = @"
$ErrorActionPreference = 'Stop'
try {
  Add-Type -AssemblyName System.Runtime.WindowsRuntime
  $null = [Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media.SpeechSynthesis, ContentType = WindowsRuntime]
  $null = [Windows.Storage.Streams.DataReader, Windows.Storage.Streams, ContentType = WindowsRuntime]
  $asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
  $synth = New-Object Windows.Media.SpeechSynthesis.SpeechSynthesizer
  $voices = [Windows.Media.SpeechSynthesis.SpeechSynthesizer]::AllVoices
} catch {
  [Console]::Out.WriteLine('FAIL' + [char]9 + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($_.Exception.Message)))
  [Console]::Out.Flush()
  exit 1
}
function Await($op, [Type]$t) { $task = $asTask.MakeGenericMethod($t).Invoke($null, @($op)); $task.Wait(); $task.Result }
$names = ($voices | ForEach-Object { $_.DisplayName + '|' + $_.Language }) -join ';'
[Console]::Out.WriteLine('READY' + [char]9 + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($names)))
[Console]::Out.Flush()
$inv = [Globalization.CultureInfo]::InvariantCulture
while ($true) {
  $line = [Console]::In.ReadLine()
  if ($line -eq $null) { break }
  $line = $line.Trim([char]13, [char]10, [char]32)
  if ($line -eq 'QUIT') { break }
  if ($line.Length -eq 0) { continue }
  $p = $line.Split([char]9)
  $id = $p[0]
  try {
    if ($p.Count -lt 5 -or $p[4].Length -eq 0) { throw 'demande incomplete' }
    $want = $p[1]
    $v = $voices | Where-Object { $_.DisplayName -like ('*' + $want + '*') } | Select-Object -First 1
    if (-not $v) { $v = $voices | Where-Object { $_.Language -like 'fr*' } | Select-Object -First 1 }
    if ($v) { $synth.Voice = $v }
    try { $synth.Options.SpeakingRate = [double]::Parse($p[2], $inv); $synth.Options.AudioPitch = [double]::Parse($p[3], $inv) } catch { }
    $text = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($p[4]))
    $st = Await ($synth.SynthesizeTextToStreamAsync($text)) ([Windows.Media.SpeechSynthesis.SpeechSynthesisStream])
    $size = [uint32]$st.Size
    $r = New-Object Windows.Storage.Streams.DataReader($st.GetInputStreamAt(0))
    $null = Await ($r.LoadAsync($size)) ([uint32])
    $bytes = New-Object byte[] $size
    $r.ReadBytes($bytes)
    $r.Dispose(); $st.Dispose()
    [Console]::Out.WriteLine('OK' + [char]9 + $id + [char]9 + [Convert]::ToBase64String($bytes))
  } catch {
    [Console]::Out.WriteLine('ERR' + [char]9 + $id + [char]9 + [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($_.Exception.Message)))
  }
  [Console]::Out.Flush()
}
";

        /// <summary>The engine runs (or is starting) and has not given up.</summary>
        public bool Available => !gaveUp;
        /// <summary>The engine answered READY: requests are spoken now (before that they wait in the pipe).</summary>
        public bool Ready { get; private set; }
        /// <summary>Why it is unavailable (French, for the operator panel), or null.</summary>
        public string Problem { get; private set; }
        /// <summary>"Microsoft Julie|fr-FR" ... as the engine listed them (empty until ready).</summary>
        public IReadOnlyList<string> Voices => voices;

        readonly List<string> voices = new();
        /// <summary>The engine's answers, read (and for a phrase, decoded and processed) on the reader thread.</summary>
        readonly ConcurrentQueue<Answer> lines = new();
        /// <summary>The mixer's rate, read on the main thread: phrases are resampled to it so Unity does not.</summary>
        readonly int outRate;

        sealed class Answer
        {
            public string line; // anything but a processed phrase
            public int id;
            public float[] pcm;
            public int rate;
        }
        readonly Dictionary<int, Action<AudioClip>> waiting = new();
        Process process;
        Thread reader;
        int nextId = 1, starts;
        bool gaveUp, disposed;
        float restartAt = -1f;
        /// <summary>When the engine last said READY (-1: not since the last start).</summary>
        float readyAt = -1f;
        /// <summary>Last sign of life while phrases are pending: a request sent to an idle engine, or an answer.</summary>
        float progressAt;
        /// <summary>3 crashes in a row and the voice is given up. A start that held 5 min resets the count (a live runs all day).</summary>
        const int MaxStarts = 3;
        const float StableSeconds = 300f;
        /// <summary>A phrase takes 70-150 ms: nothing back for this long while phrases wait = the engine is hung, not dead.</summary>
        const float HungSeconds = 12f;
        /// <summary>Before READY the engine is still loading (a cold PowerShell + WinRT start can take 10-20 s after a reboot).</summary>
        const float StartingSeconds = 60f;
        /// <summary>Given up after crashes: tried again this long after (a live runs all day; a missing engine is not retried).</summary>
        const float RetryAfterGiveUp = 600f;
        float retryAt = -1f;

        public LiveVoice()
        {
            int mixer = AudioSettings.outputSampleRate;
            outRate = mixer >= 8000 && mixer <= 192000 ? mixer : 48000;
            if (Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor)
            {
                GiveUp("voix Windows seulement");
                return;
            }
            Start();
        }

        /// <summary>
        /// Asks for a phrase (French text, respelled here by <see cref="LiveSpeech.Phrase"/>). <paramref name="done"/>
        /// gets the clip on the main thread (null if it failed).
        /// </summary>
        public void Speak(string text, string voice, float rate, float pitch, Action<AudioClip> done)
        {
            text = LiveSpeech.Phrase(text);
            if (gaveUp || disposed || string.IsNullOrWhiteSpace(text) || process == null)
            {
                done?.Invoke(null);
                return;
            }
            int id = nextId++;
            if (waiting.Count == 0) progressAt = Time.unscaledTime;
            waiting[id] = done;
            string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
            string request = string.Join("\t", id.ToString(CultureInfo.InvariantCulture), Ascii(voice),
                rate.ToString("0.00", CultureInfo.InvariantCulture), pitch.ToString("0.00", CultureInfo.InvariantCulture), b64);
            try
            {
                process.StandardInput.WriteLine(request);
                process.StandardInput.Flush();
            }
            catch (Exception e)
            {
                waiting.Remove(id);
                done?.Invoke(null);
                Died("écriture : " + e.Message);
            }
        }

        /// <summary>Main thread, every frame: hands the finished phrases out, restarts a dead engine.</summary>
        public void Update()
        {
            if (disposed) return;
            while (lines.TryDequeue(out var answer))
            {
                if (answer.line != null) Handle(answer.line);
                else Done(answer);
            }
            if (!gaveUp && process != null && HasExited()) Died("le programme de voix s'est arrêté");
            // Alive but stuck (a WinRT call that never returns): without this the commentator would wait for good.
            else if (!gaveUp && process != null && waiting.Count > 0 && Time.unscaledTime - progressAt > (Ready ? HungSeconds : StartingSeconds))
                Died("le programme de voix ne répond plus");
            if (gaveUp && retryAt > 0f && Time.unscaledTime >= retryAt)
            {
                retryAt = -1f;
                gaveUp = false;
                Problem = null;
                starts = 0;
                Debug.Log("[SURVIS] Commentateur : nouvel essai de la voix.");
                Start();
            }
            if (restartAt > 0f && Time.unscaledTime >= restartAt)
            {
                restartAt = -1f;
                Start();
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Stop();
            foreach (var w in waiting.Values) SafeInvoke(w, null);
            waiting.Clear();
        }

        // ---------- The process ----------

        void Start()
        {
            if (gaveUp || disposed) return;
            starts++;
            Ready = false;
            try
            {
                string dir = Path.Combine(Application.temporaryCachePath, "survis_voice");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "survis_voice.ps1");
                File.WriteAllText(path, Script, new UTF8Encoding(true));

                string windows = Environment.GetEnvironmentVariable("SystemRoot");
                string exe = string.IsNullOrEmpty(windows) ? "powershell.exe" : Path.Combine(windows, "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
                if (!File.Exists(exe)) exe = "powershell.exe";
                var info = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{path}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = dir,
                };
                process = Process.Start(info);
                if (process == null) throw new Exception("Process.Start a renvoyé null");
                var p = process;
                reader = new Thread(() => Read(p)) { IsBackground = true, Name = "SURVIS voix" };
                reader.Start();
                // Its errors are not ours to show, but an unread full pipe would stall it.
                var errors = new Thread(() => Drain(p)) { IsBackground = true, Name = "SURVIS voix (erreurs)" };
                errors.Start();
            }
            catch (Exception e)
            {
                process = null;
                Died("démarrage : " + e.Message);
            }
        }

        void Read(Process p)
        {
            try
            {
                string line;
                while ((line = p.StandardOutput.ReadLine()) != null) lines.Enqueue(Prepare(line));
            }
            catch (Exception) { } // the process was killed: Update sees it exit
        }

        /// <summary>
        /// Reader thread: a spoken phrase ("OK") is decoded and run through the voice chain here, off the frame. If the
        /// chain fails, the raw voice is kept (a phrase is never lost to the polish); if the WAV is unreadable, the
        /// line goes to the main thread as it came and fails there like before.
        /// </summary>
        Answer Prepare(string line)
        {
            if (!line.StartsWith("OK\t", StringComparison.Ordinal)) return new Answer { line = line };
            int tab = line.IndexOf('\t', 3);
            if (tab < 0 || !int.TryParse(line.Substring(3, tab - 3), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                return new Answer { line = line };
            float[] raw;
            int rawRate;
            try { raw = Decode(Convert.FromBase64String(line.Substring(tab + 1)), out rawRate); }
            catch (Exception) { return new Answer { line = line }; }
            try
            {
                var done = VoiceDsp.Process((float[])raw.Clone(), rawRate, outRate);
                if (done.Length > 0) return new Answer { id = id, pcm = done, rate = outRate };
            }
            catch (Exception) { }
            return new Answer { id = id, pcm = raw, rate = rawRate };
        }

        /// <summary>Main thread: a processed phrase becomes a clip for whoever asked.</summary>
        void Done(Answer a)
        {
            if (!waiting.TryGetValue(a.id, out var done)) return;
            waiting.Remove(a.id);
            progressAt = Time.unscaledTime;
            AudioClip clip = null;
            try
            {
                if (a.pcm != null && a.pcm.Length > 0)
                {
                    clip = AudioClip.Create("voix_" + a.id, a.pcm.Length, 1, a.rate, false);
                    clip.SetData(a.pcm, 0);
                }
            }
            catch (Exception e) { Debug.LogWarning($"[SURVIS] Commentateur : son illisible ({e.Message})."); }
            SafeInvoke(done, clip);
        }

        static void Drain(Process p)
        {
            try
            {
                while (p.StandardError.ReadLine() != null) { }
            }
            catch (Exception) { }
        }

        bool HasExited()
        {
            try { return process.HasExited; }
            catch (Exception) { return true; }
        }

        void Died(string why)
        {
            Stop();
            foreach (var w in waiting.Values) SafeInvoke(w, null);
            waiting.Clear();
            if (gaveUp || disposed) return;
            if (readyAt >= 0f && Time.unscaledTime - readyAt > StableSeconds) starts = 0; // it worked for a long while: a fresh count
            readyAt = -1f;
            if (starts >= MaxStarts)
            {
                GiveUp(why);
                retryAt = Time.unscaledTime + RetryAfterGiveUp;
                return;
            }
            Debug.LogWarning($"[SURVIS] Commentateur : voix interrompue ({why}), relance dans 2 s.");
            restartAt = Time.unscaledTime + 2f;
        }

        void GiveUp(string why)
        {
            gaveUp = true;
            Ready = false;
            Problem = "VOIX INDISPONIBLE (" + why + ")";
            Debug.LogWarning($"[SURVIS] Commentateur : voix indisponible ({why}). Le jeu continue sans voix.");
        }

        void Stop()
        {
            Ready = false;
            var p = process;
            process = null;
            if (p == null) return;
            try
            {
                if (!p.HasExited)
                {
                    try
                    {
                        p.StandardInput.WriteLine("QUIT");
                        p.StandardInput.Flush();
                    }
                    catch (Exception) { }
                    if (!p.WaitForExit(300)) p.Kill();
                }
            }
            catch (Exception) { }
            try { p.Dispose(); }
            catch (Exception) { }
        }

        // ---------- Answers ----------

        void Handle(string line)
        {
            var parts = line.Split('\t');
            switch (parts[0])
            {
                case "READY":
                    Ready = true;
                    readyAt = Time.unscaledTime;
                    progressAt = Time.unscaledTime; // the phrases asked while it loaded get the normal delay from now
                    voices.Clear();
                    if (parts.Length > 1)
                        foreach (var v in FromB64(parts[1]).Split(';'))
                            if (v.Length > 0) voices.Add(v);
                    Debug.Log($"[SURVIS] Commentateur : voix prête ({string.Join(", ", voices)}).");
                    break;
                case "FAIL":
                    GiveUp(parts.Length > 1 ? FromB64(parts[1]) : "moteur de voix Windows absent");
                    Stop();
                    // Whoever waits for a phrase hears "nothing" now (else the commentator would wait for good).
                    foreach (var w in waiting.Values) SafeInvoke(w, null);
                    waiting.Clear();
                    break;
                case "OK":
                case "ERR":
                    if (parts.Length < 3 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)) break;
                    if (!waiting.TryGetValue(id, out var done)) break;
                    waiting.Remove(id);
                    progressAt = Time.unscaledTime;
                    AudioClip clip = null;
                    if (parts[0] == "OK")
                    {
                        try { clip = Wav(Convert.FromBase64String(parts[2]), "voix_" + id); }
                        catch (Exception e) { Debug.LogWarning($"[SURVIS] Commentateur : son illisible ({e.Message})."); }
                    }
                    else Debug.LogWarning($"[SURVIS] Commentateur : phrase refusée ({FromB64(parts[2])}).");
                    SafeInvoke(done, clip);
                    break;
            }
        }

        static void SafeInvoke(Action<AudioClip> done, AudioClip clip)
        {
            try { done?.Invoke(clip); }
            catch (Exception e) { Debug.LogException(e); }
        }

        static string FromB64(string s)
        {
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
            catch (Exception) { return s; }
        }

        /// <summary>The voice name goes on the command line of the pipe: letters, digits and spaces only.</summary>
        static string Ascii(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == ' ') sb.Append(c);
            return sb.ToString();
        }

        /// <summary>16-bit PCM WAV (what Windows' voices give: mono, 16 or 24 kHz) to an AudioClip. Any chunk layout.</summary>
        public static AudioClip Wav(byte[] d, string name)
        {
            var pcm = Decode(d, out int rate);
            var clip = AudioClip.Create(name, Mathf.Max(1, pcm.Length), 1, rate, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        /// <summary>16-bit PCM WAV to mono samples (-1..1; several channels are averaged). Thread-safe. Throws on a bad file.</summary>
        static float[] Decode(byte[] d, out int sampleRate)
        {
            if (d == null || d.Length < 44 || d[0] != 'R' || d[1] != 'I' || d[2] != 'F' || d[3] != 'F') throw new Exception("pas un WAV");
            int channels = 1, rate = 16000, bits = 16, dataAt = -1, dataLen = 0;
            int i = 12;
            while (i + 8 <= d.Length)
            {
                int size = BitConverter.ToInt32(d, i + 4);
                if (size < 0) break;
                if (d[i] == 'f' && d[i + 1] == 'm' && d[i + 2] == 't' && d[i + 3] == ' ')
                {
                    int format = BitConverter.ToInt16(d, i + 8);
                    if (format != 1) throw new Exception("format " + format + " (PCM attendu)");
                    channels = BitConverter.ToInt16(d, i + 10);
                    rate = BitConverter.ToInt32(d, i + 12);
                    bits = BitConverter.ToInt16(d, i + 22);
                }
                else if (d[i] == 'd' && d[i + 1] == 'a' && d[i + 2] == 't' && d[i + 3] == 'a')
                {
                    dataAt = i + 8;
                    dataLen = Math.Min(size, d.Length - dataAt);
                    break;
                }
                i += 8 + size + (size & 1);
            }
            if (dataAt < 0 || bits != 16 || channels < 1 || rate < 4000 || rate > 192000) throw new Exception("WAV sans données 16 bits");
            int frames = dataLen / 2 / channels;
            var pcm = new float[frames];
            for (int f = 0; f < frames; f++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++) sum += BitConverter.ToInt16(d, dataAt + (f * channels + c) * 2) / 32768f;
                pcm[f] = sum / channels;
            }
            sampleRate = rate;
            return pcm;
        }
    }
}
