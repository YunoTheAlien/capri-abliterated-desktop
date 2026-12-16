using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace CapriDesktop
{
    // Pictures from AI Horde for a mod (Brain.Picture, API 16): one at a time, keyless and anonymous, safe for all ages, only
    // while her free brains are on. Only the words asked go out. Horde sends WebP, opened by her own decoder.
    internal static class HordePictures
    {
#if CHECKS
        // A check points it at its stand-in.
        internal static string Api = "https://aihorde.net/api/v2";
#else
        private const string Api = "https://aihorde.net/api/v2";
#endif
        private static readonly object one = new object();

        // A check's stand-in; while one is set nothing goes out.
        internal static Func<string, Bitmap> StandIn;

        // The picture for the words, or null: asked, waited on (up to ten minutes) and opened, on the caller's thread.
        internal static Bitmap Make(string words)
        {
            if (string.IsNullOrEmpty(words) || !Keyless.On()) return null;
            if (StandIn != null) return StandIn(words);
            lock (one)
            {
                string body = "{\"prompt\":" + Quote(words + " ### text, watermark, signature, blurry") + ",\"params\":{\"sampler_name\":\"k_euler_a\",\"cfg_scale\":7,"
                    + "\"width\":512,\"height\":512,\"steps\":25,\"n\":1},\"r2\":false}";
                string sent = Call("POST", "/generate/async", body);
                Match id = Regex.Match(sent ?? "", "\"id\"\\s*:\\s*\"([0-9a-f-]+)\"");
                if (!id.Success) return null;
                DateTime until = DateTime.UtcNow.AddMinutes(10);
                while (DateTime.UtcNow < until)
                {
                    CapriDesktop.AskPace.Sleep(CapriDesktop.AskPace.CheckWait());
                    // Switched off while it waits (No AI, or the free brains): it stops looking.
                    if (CapriDesktop.Brain.Off || !Keyless.On()) return null;
                    string check = Call("GET", "/generate/check/" + id.Groups[1].Value, null) ?? "";
                    if (Regex.IsMatch(check, "\"faulted\"\\s*:\\s*true")) return null;
                    if (Regex.IsMatch(check, "\"done\"\\s*:\\s*true")) break;
                }
                // Done: its picture fetched a moment later, not the instant it is ready.
                CapriDesktop.AskPace.Readied(Api);
                CapriDesktop.AskPace.Before(Api, true);
                if (CapriDesktop.Brain.Off || !Keyless.On()) return null;
                string status = Call("GET", "/generate/status/" + id.Groups[1].Value, null) ?? "";
                Match img = Regex.Match(status, "\"img\"\\s*:\\s*\"([A-Za-z0-9+/=]{100,})\"");
                if (!img.Success) return null;
                return Webp.Decode(Convert.FromBase64String(img.Groups[1].Value));
            }
        }

        private static string Call(string method, string path, string body)
        {
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(Api + path);
                request.Method = method;
                request.Timeout = request.ReadWriteTimeout = 60000;
                request.AllowAutoRedirect = false;
                request.UserAgent = CapriDesktop.Anon.Agent;
                request.Headers["apikey"] = "0000000000";
                // AI Horde asks each app to name itself: a made-up name, kept through a burst of asks and new at least hourly, so nothing ties her asks together.
                request.Headers["Client-Agent"] = CapriDesktop.Anon.Client();
                if (method == "POST") CapriDesktop.AskPace.Before(Api);
                // Switched off while it waited (No AI, or the free brains): nothing goes out.
                if (CapriDesktop.Brain.Off || !Keyless.On()) return null;
                if (body != null)
                {
                    request.ContentType = "application/json";
                    byte[] bytes = Encoding.UTF8.GetBytes(body);
                    using (Stream into = request.GetRequestStream()) into.Write(bytes, 0, bytes.Length);
                }
                using (WebResponse response = request.GetResponse())
                using (StreamReader back = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) return back.ReadToEnd();
            }
            catch (WebException error) { Brain.Log("pictures", -1, "AI Horde didn't answer: " + error.Message); return null; }
            catch (IOException error) { Brain.Log("pictures", -1, "AI Horde didn't answer: " + error.Message); return null; }
        }

        private static string Quote(string text)
        {
            StringBuilder made = new StringBuilder("\"");
            foreach (char c in text)
            {
                if (c == '"' || c == '\\') made.Append('\\').Append(c);
                else if (c < ' ') made.Append(' ');
                else made.Append(c);
            }
            return made.Append('"').ToString();
        }
    }

    // Her WebP decoder: libwebp 1.6.0's decoder alone (BSD-3, Google), built by ci/build-webp.cmd and carried in her exe,
    // laid beside it once and loaded only when its bytes are the ones she was built with.
    internal static class Webp
    {
        private const string Resource = "Capri.Webp.webpdecoder.dll";
        // The decoder's SHA-256 as ci/build-webp.cmd makes it (it builds the same bytes each time).
        internal const string Pinned = "817d09035fb547b9fd852371c4db44f1f0810ef23853280f1a4ce5ad1715623b";
        private static bool tried, loaded;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr LoadLibrary(string path);
        [DllImport("webpdecoder.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int WebPGetInfo(byte[] data, UIntPtr size, out int width, out int height);
        [DllImport("webpdecoder.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr WebPDecodeBGRA(byte[] data, UIntPtr size, out int width, out int height);
        [DllImport("webpdecoder.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void WebPFree(IntPtr pointer);

        // A WebP picture as a bitmap, or null when it can't be read or her decoder isn't there.
        internal static Bitmap Decode(byte[] webp)
        {
            if (webp == null || webp.Length < 12 || !Load()) return null;
            int width, height;
            if (WebPGetInfo(webp, (UIntPtr)webp.Length, out width, out height) == 0 || width <= 0 || height <= 0 || width > 8192 || height > 8192) return null;
            IntPtr pixels = WebPDecodeBGRA(webp, (UIntPtr)webp.Length, out width, out height);
            if (pixels == IntPtr.Zero) return null;
            try
            {
                Bitmap made = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                BitmapData into = made.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    byte[] row = new byte[width * 4];
                    for (int y = 0; y < height; y++)
                    {
                        Marshal.Copy(new IntPtr(pixels.ToInt64() + (long)y * width * 4), row, 0, row.Length);
                        Marshal.Copy(row, 0, new IntPtr(into.Scan0.ToInt64() + (long)y * into.Stride), row.Length);
                    }
                }
                finally { made.UnlockBits(into); }
                return made;
            }
            finally { WebPFree(pixels); }
        }

        private static bool Load()
        {
            if (tried) return loaded;
            tried = true;
            if (IntPtr.Size != 8) return false;
            byte[] bytes;
            using (Stream from = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource))
            {
                if (from == null) return false;
                bytes = new byte[from.Length];
                int read = 0;
                while (read < bytes.Length) { int got = from.Read(bytes, read, bytes.Length - read); if (got <= 0) break; read += got; }
            }
            if (Hash(bytes) != Pinned) { Brain.Log("pictures", -1, "Her WebP decoder isn't the one she was built with, so it wasn't loaded."); return false; }
            foreach (string folder in new[] { Path.Combine(Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath), "webp"), Path.Combine(Packaged.Home(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)), "webp") })
            {
                string path = Path.Combine(folder, "webpdecoder.dll");
                try
                {
                    if (!File.Exists(path) || Hash(File.ReadAllBytes(path)) != Pinned)
                    {
                        Directory.CreateDirectory(folder);
                        File.WriteAllBytes(path, bytes);
                    }
                    loaded = LoadLibrary(path) != IntPtr.Zero;
                    return loaded;
                }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }
            return false;
        }

        internal static string Hash(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

#if CHECKS
        // Her decoder opens a WebP: a 1x1 lossy picture, the same as the files check's.
        internal static string Check()
        {
            Bitmap tiny = Decode(Convert.FromBase64String("UklGRiIAAABXRUJQVlA4IBYAAAAwAQCdASoBAAEADsD+JaQAA3AAAAAA"));
            if (tiny == null) return "her WebP decoder didn't open a WebP";
            using (tiny) return tiny.Width == 1 && tiny.Height == 1 ? null : "her WebP decoder opened it " + tiny.Width + "x" + tiny.Height;
        }
#endif
    }
}
