using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace CapriDesktop
{
#if CHECKS
    internal sealed partial class Companion
    {
        // Anything of hers in the frame at all.
        private static unsafe bool SurfaceHasHer(Native.Surface surface)
        {
            int wide = surface.Image.Width, high = surface.Image.Height;
            uint* pixels = (uint*)surface.Pixels.ToPointer();
            for (long i = 0, all = (long)wide * high; i < all; i++) if ((pixels[i] >> 24) != 0) return true;
            return false;
        }

        // Every perch frame, as tweened above 30 fps or not, on the card and on her CPU, in her own art and in a skin named by
        // CAPRI_SKIN_CHECK (an unzipped skin folder, for one a user wears): none may come out empty.
        private void SmokeBodyPerch(List<string> checks)
        {
            string skinWas = SkinFolder;
            bool refusedWas = cardRefused;
            int mixWas = perchMix;
            Clip clipWas = clip;
            List<string> empty = new List<string>(), failed = new List<string>(), looks = new List<string> { null };
            string asked = Environment.GetEnvironmentVariable("CAPRI_SKIN_CHECK");
            if (!string.IsNullOrEmpty(asked) && Directory.Exists(asked)) looks.Add(asked);
            int drawn = 0, onCardCount = 0;
            try
            {
                foreach (string look in looks)
                {
                    SkinFolder = look;
                    Reskinned();
                    foreach (Clip loop in new[] { perch, laydown })
                    foreach (bool onCard in new[] { true, false })
                        foreach (int mix in new[] { 0, 128 })
                        {
                            cardRefused = !onCard;
                            perchMix = mix;
                            clip = loop;
                            drawnClip = null;
                            RenderFrame();
                            clip = loop;
                            blinkWith = null;
                            double now = clock.Elapsed.TotalSeconds;
                            for (int cell = 0; cell < loop.Count; cell++)
                            {
                                bodySurface.ClearBody();
                                string where = (look == null ? "hers" : Path.GetFileName(look)) + (loop == perch ? " perch" : " lying") + (onCard ? " card" : " cpu") + (mix > 0 ? " tween" : "") + " cell " + cell;
                                try
                                {
                                    Bitmap tween = mix > 0 ? Tween(loop, cell, (cell + 1) % loop.Count) : null;
                                    if (!CopyBody(bodySurface, loop, cell, -1, tween, now))
                                        using (Graphics graphics = Graphics.FromImage(frame)) Draw(graphics, loop, cell, -1, tween, true, now);
                                }
                                catch (Exception error) { failed.Add(where + ": " + error.Message + Where(error)); continue; }
                                drawn++;
                                if (!SurfaceHasHer(bodySurface)) empty.Add(where);
                            }
                        }
                }
            }
            finally
            {
                SkinFolder = skinWas;
                Reskinned();
                cardRefused = refusedWas;
                perchMix = mixWas;
                clip = clipWas;
                drawnClip = null;
            }
            if (failed.Count > 0) throw new Exception(failed.Count + " perch frames threw: " + string.Join(" | ", failed.GetRange(0, Math.Min(4, failed.Count)).ToArray()));
            if (empty.Count > 0) throw new Exception(empty.Count + " of " + drawn + " perch frames came out empty: " + string.Join(", ", empty.GetRange(0, Math.Min(12, empty.Count)).ToArray()));
            // On the card itself, every cell of the strips wider than one texture piece, turned a little as her breathing
            // turns her: each has her in it, so a strip in pieces reads the right piece.
            BodyGpu gpu = null;
            try { gpu = new BodyGpu(); } catch (Exception) { }
            if (gpu != null)
                using (gpu)
                using (Native.Surface drawnOn = new Native.Surface(Width, Height))
                {
                    gpu.Canvas(Width, Height);
                    foreach (Clip loop in new[] { perch, laydown })
                    {
                        Bitmap art = loop.Strip;
                        int width = art.Width / loop.Count;
                        float tall = preferences.Size * loop.Height, wide = tall * width / art.Height;
                        RectangleF box = new RectangleF(-wide / 2f + loop.ShiftX * preferences.Size, -tall / 2f + loop.ShiftY * preferences.Size, wide, tall);
                        for (int cell = 0; cell < loop.Count; cell++)
                        {
                            gpu.Clear();
                            gpu.Cell(art, cell, width, box, false, 0.6f, 0.4f, 1);
                            gpu.ReadInto(drawnOn.Pixels, Width * 4);
                            onCardCount++;
                            if (!SurfaceHasHer(drawnOn)) empty.Add((loop == perch ? "perch" : "lying") + " on the card itself, cell " + cell);
                        }
                    }
                    if (empty.Count > 0) throw new Exception(empty.Count + " frames drawn on the card itself came out empty: " + string.Join(", ", empty.GetRange(0, Math.Min(12, empty.Count)).ToArray()));
                }
            checks.Add("PASS every perch and lying frame has her in it, tweened or not, on the card and her CPU (" + drawn + " frames, and " + onCardCount + " drawn on the card itself" + (looks.Count > 1 ? ", her art and " + Path.GetFileName(looks[1]) : "") + ")");
        }
    }
#endif
}
