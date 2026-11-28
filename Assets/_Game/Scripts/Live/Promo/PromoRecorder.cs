#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.Rendering;

namespace Survivor
{
    /// <summary>
    /// Editor only: records the Game view (3D + every overlay canvas) and the game's sound into a vertical MP4,
    /// 1080x1920, 30 images/s, H.264 + AAC (UnityEditor.Media.MediaEncoder). Used by the promo shoot (Docs/Promo.md):
    /// <see cref="Begin"/> when a clip starts, <see cref="Stop"/> when it ends.
    ///
    /// Real time: the video follows the wall clock, so it stays in sync with the sound (recorded live from the
    /// AudioListener). A slow frame of the editor is repeated in the video rather than slowing it down.
    /// The first image of each clip is also saved as name.png (TikTok cover, and a quick check).
    /// </summary>
    public class PromoRecorder : MonoBehaviour
    {
        public const int Width = 1080, Height = 1920, Fps = 30;
        const uint BitRate = 14_000_000;

        static PromoRecorder instance;

        MediaEncoder encoder;
        string path;
        float startTime;
        long framesQueued, written;
        int pending, generation;
        bool stopping, coverSaved;
        RenderTexture grab, scaled;
        PromoAudioTap tap;
        ushort channels = 2;
        readonly List<float> audioScratch = new(48000);

        public static bool Recording => instance && instance.encoder != null;

        /// <summary>Starts a new MP4 at <paramref name="file"/> (any clip being recorded is closed first).</summary>
        public static void Begin(string file)
        {
            if (!instance)
            {
                var go = new GameObject("Promo Recorder");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<PromoRecorder>();
            }
            instance.Open(file);
        }

        public static void Stop()
        {
            if (instance) instance.Close();
        }

        void Open(string file)
        {
            if (encoder != null) Close();
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            path = file;
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener)
            {
                tap = listener.GetComponent<PromoAudioTap>();
                if (!tap) tap = listener.gameObject.AddComponent<PromoAudioTap>();
            }
            channels = 2;
            var video = new VideoTrackEncoderAttributes(new H264EncoderAttributes
            {
                gopSize = (uint)Fps,
                numConsecutiveBFrames = 0,
                profile = UnityEditor.VideoEncodingProfile.H264High,
            })
            {
                frameRate = new MediaRational(Fps),
                width = Width,
                height = Height,
                targetBitRate = BitRate,
                includeAlpha = false,
            };
            var audio = new AudioTrackAttributes
            {
                sampleRate = new MediaRational(AudioSettings.outputSampleRate),
                channelCount = channels,
                language = "fr",
            };
            encoder = new MediaEncoder(path, video, audio);
            framesQueued = 0;
            written = 0;
            pending = 0;
            generation++;
            stopping = false;
            coverSaved = false;
            startTime = Time.realtimeSinceStartup;
            if (tap) tap.Begin(channels);
            StopAllCoroutines();
            StartCoroutine(Grab());
            Debug.Log("[PROMO] Enregistrement : " + path);
        }

        void Close()
        {
            if (encoder == null) return;
            stopping = true;
            StopAllCoroutines();
            AsyncGPUReadback.WaitAllRequests(); // the last images still on the GPU go in before the file closes
            PushAudio();
            if (tap) tap.End();
            encoder.Dispose();
            encoder = null;
            float seconds = framesQueued / (float)Fps;
            Debug.Log($"[PROMO] Clip enregistré ({seconds:0.0} s) : {path}");
        }

        void OnDestroy()
        {
            Close();
            if (grab) grab.Release();
            if (scaled) scaled.Release();
        }

        void OnApplicationQuit() => Close();

        IEnumerator Grab()
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return endOfFrame;
                if (encoder == null || stopping) yield break;
                // How many images the video should have by now (wall clock); a slow editor frame repeats the image.
                long due = (long)((Time.realtimeSinceStartup - startTime) * Fps) + 1;
                if (due <= framesQueued) continue;
                int repeat = (int)Math.Min(due - framesQueued, Fps); // a hitch of more than 1 s is not filled
                framesQueued = due;
                Capture(repeat);
            }
        }

        void Capture(int repeat)
        {
            int sw = Screen.width, sh = Screen.height;
            if (!grab || grab.width != sw || grab.height != sh)
            {
                if (grab) grab.Release();
                grab = new RenderTexture(sw, sh, 0, RenderTextureFormat.ARGB32);
            }
            if (!scaled)
                scaled = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32);
            ScreenCapture.CaptureScreenshotIntoRenderTexture(grab);
            // The screen grab is upside down where UVs start at the top (Direct3D, Metal, Vulkan).
            if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(grab, scaled, new Vector2(1f, -1f), new Vector2(0f, 1f));
            else Graphics.Blit(grab, scaled);
            pending++;
            int gen = generation;
            AsyncGPUReadback.Request(scaled, 0, TextureFormat.RGBA32, r => OnReadback(r, repeat, gen));
        }

        void OnReadback(AsyncGPUReadbackRequest request, int repeat, int gen)
        {
            pending--;
            if (encoder == null || gen != generation || request.hasError) return; // an image of a clip already closed
            var data = request.GetData<byte>();
            if (!coverSaved)
            {
                coverSaved = true;
                SavePng(data, Path.ChangeExtension(path, ".png"));
            }
            // Check frames (SessionState "survis_promo_check", set by hand): one image every 2.5 s of video.
            if (UnityEditor.SessionState.GetBool("survis_promo_check", false) && written / (Fps * 5 / 2) != (written + repeat) / (Fps * 5 / 2))
                SavePng(data, Path.Combine(Path.GetDirectoryName(path), "controle",
                    Path.GetFileNameWithoutExtension(path) + $"_{(written + repeat) / (float)Fps:00.0}s.png"));
            for (int i = 0; i < repeat; i++) encoder.AddFrame(Width, Height, Width * 4, TextureFormat.RGBA32, data);
            written += repeat;
            PushAudio();
        }

        void PushAudio()
        {
            if (encoder == null || !tap) return;
            audioScratch.Clear();
            tap.Drain(audioScratch);
            if (audioScratch.Count == 0) return;
            using var samples = new NativeArray<float>(audioScratch.ToArray(), Allocator.Temp);
            encoder.AddSamples(samples);
        }

        void SavePng(NativeArray<byte> data, string file)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var png = ImageConversion.EncodeNativeArrayToPNG(data, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB,
                    (uint)Width, (uint)Height);
                File.WriteAllBytes(file, png.ToArray());
                png.Dispose();
            }
            catch (Exception e) { Debug.LogWarning("[PROMO] couverture : " + e.Message); }
        }
    }
}
#endif
