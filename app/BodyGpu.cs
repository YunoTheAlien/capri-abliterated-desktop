using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace CapriDesktop
{
    // Her body drawn by the graphics card: her strips go up once as textures, and a frame is a quad a layer, scaled,
    // turned, lifted and mirrored there, so her CPU only says where. COM through its vtables, as ClearFrame does.
    internal sealed class BodyGpu : IDisposable
    {
        private IntPtr device, context, vertex, pixel, constants, sampler, blend, raster;
        private IntPtr target, targetView, staging;
        private int wide, high;
        // An animation on the card as games keep sprites: its cells cut to what shows and packed into sheets, kept by its
        // art's name, so her art resting and loading again in memory doesn't send it up twice.
        private readonly Dictionary<object, Atlas> atlases = new Dictionary<object, Atlas>();
        // Every Direct3D 10 card takes sheets this size; a strip in one long texture drew her perch (11760 px) empty on some.
        internal const int Sheet = 4096;
        // Cells sit on a 16 px grid with 8 px clear around each, kept for the card's four smaller copies, so drawn small
        // one cell's edge never mixes with the next's. A cell keeps 8 px past what shows for the same copies' soft edge.
        private const int Grid = 16, Gutter = 8, Margin = 8, Levels = 5;

        private sealed class Atlas
        {
            // Texture, view, texture, view: one pair a sheet.
            internal IntPtr[] Pages;
            internal Placed[] Cells;
            internal int Width, Wide, High;
            internal long Bytes;
        }

        // Where a cell's art sits: Art is the part of the cell kept (empty for a cell with nothing in it), U and V its place
        // on its sheet.
        private struct Placed { internal int Page; internal Rectangle Art; internal float U0, V0, U1, V1; }

        // For the checks: acts as a PC whose Direct3D won't start.
        internal static bool Refused;
        // Her art drawn smaller as it comes, no sharpening; the probe below measures other biases.
        internal static float LodBias = 0f;

        private const string Shader =
            "cbuffer Quad : register(b0) { float4 pos[4]; float4 uv[4]; float4 tint; };\n" +
            "struct V { float4 p : SV_Position; float2 t : TEXCOORD0; };\n" +
            "V vs(uint id : SV_VertexID) { V o; o.p = float4(pos[id].xy, 0, 1); o.t = uv[id].xy; return o; }\n" +
            "Texture2D art : register(t0); SamplerState smp : register(s0);\n" +
            "float4 ps(V i) : SV_Target { return art.Sample(smp, i.t) * tint.a; }\n";

        internal BodyGpu()
        {
            if (Refused) throw new ExternalException("Direct3D failed", unchecked((int)0x887A0004));
            int level;
            System.Threading.Interlocked.Increment(ref Made);
            Check(D3D11CreateDevice(IntPtr.Zero, Hardware, IntPtr.Zero, BgraSupport, IntPtr.Zero, 0, SdkVersion, out device, out level, out context));
            // A card that is the processor in disguise (Microsoft's Basic Render Driver, or a virtual machine's adapter with no
            // video memory) draws her slower and wrongly; her own drawing is used there instead.
            string why = NotACard(device);
            if (why != null) { Release(ref context); Release(ref device); throw new ExternalException("No real graphics card: " + why, unchecked((int)0x887A0004)); }
            IntPtr code = Compile("vs", "vs_4_0"), pcode = Compile("ps", "ps_4_0");
            try
            {
                Check(Method<CreateVertexShaderFn>(device, 12)(device, BlobData(code), BlobSize(code), IntPtr.Zero, out vertex));
                Check(Method<CreatePixelShaderFn>(device, 15)(device, BlobData(pcode), BlobSize(pcode), IntPtr.Zero, out pixel));
            }
            finally { Marshal.Release(code); Marshal.Release(pcode); }
            BufferDesc buffer = new BufferDesc { ByteWidth = 144, Usage = Dynamic, BindFlags = BindConstant, CpuAccess = CpuWrite };
            Check(Method<CreateBufferFn>(device, 3)(device, ref buffer, IntPtr.Zero, out constants));
            SamplerDesc sample = new SamplerDesc { Filter = Linear, AddressU = Clamp, AddressV = Clamp, AddressW = Clamp, MaxAnisotropy = 1, Comparison = Never, MaxLod = float.MaxValue, LodBias = LodBias };
            Check(Method<CreateSamplerFn>(device, 23)(device, ref sample, out sampler));
            // Her strips are premultiplied, so a layer goes over what is under it as one, its edges faded by its alpha.
            BlendDesc mix = new BlendDesc { Target0 = new TargetBlend { Enable = 1, Source = One, Dest = InverseSourceAlpha, Op = Add, SourceAlpha = One, DestAlpha = InverseSourceAlpha, OpAlpha = Add, Mask = 0x0F } };
            Check(Method<CreateBlendFn>(device, 20)(device, ref mix, out blend));
            RasterDesc solid = new RasterDesc { Fill = 3, Cull = 1, DepthClip = 1 };
            Check(Method<CreateRasterFn>(device, 22)(device, ref solid, out raster));
        }

        // Her canvas: the size she is drawn at; made again when it changes.
        internal void Canvas(int width, int height)
        {
            if (target != IntPtr.Zero && width == wide && height == high) return;
            Release(ref staging);
            Release(ref targetView);
            Release(ref target);
            TexDesc desc = new TexDesc { Width = (uint)width, Height = (uint)height, MipLevels = 1, ArraySize = 1, Format = Bgra, SampleCount = 1, Usage = Default, BindFlags = BindRenderTarget };
            Check(Method<CreateTextureFn>(device, 5)(device, ref desc, IntPtr.Zero, out target));
            Check(Method<CreateTargetViewFn>(device, 9)(device, target, IntPtr.Zero, out targetView));
            wide = width;
            high = height;
        }

        internal void Clear()
        {
            float[] none = new float[4];
            Method<ClearTargetFn>(context, 50)(context, targetView, none);
        }

        // One cell of a strip into its box: target is centred on her canvas as CellCache's is, turned by angle degrees
        // about the canvas middle, lifted by lift pixels and mirrored when she faces left.
        internal void Cell(Bitmap strip, int cell, int width, RectangleF box, bool flip, float angle, float lift, float opacity) { Cell(null, strip, cell, width, box, flip, angle, lift, opacity, true); }

        internal void Cell(Bitmap strip, int cell, int width, RectangleF box, bool flip, float angle, float lift, float opacity, bool flipped) { Cell(null, strip, cell, width, box, flip, angle, lift, opacity, flipped); }

        // name: her art's name, kept by on the card; without one, the strip itself. flipped: the strip is her flipped one,
        // as her body's is facing left; her mouth's isn't, and is only mirrored.
        internal void Cell(string name, Bitmap strip, int cell, int width, RectangleF box, bool flip, float angle, float lift, float opacity, bool flipped)
        {
            Atlas atlas = Sheets(name, strip, width);
            if (cell < 0 || cell >= atlas.Cells.Length) return;
            Placed at = atlas.Cells[cell];
            if (at.Art.IsEmpty) return;
            // The kept part's own box inside the cell's; mirrored only (her mouth), it sits the other way along.
            float sx = box.Width / width, sy = box.Height / atlas.High;
            float partLeft = flip && !flipped ? box.Left + (width - at.Art.Right) * sx : box.Left + at.Art.Left * sx;
            RectangleF part = new RectangleF(partLeft, box.Top + at.Art.Top * sy, at.Art.Width * sx, at.Art.Height * sy);
            IntPtr view = atlas.Pages[at.Page * 2 + 1];
            // Where her CPU sampler (the frames this draws instead) puts her pixel centres: half a pixel on, the other way
            // when mirrored, as measured against it (SmokeBodyGpu).
            float cx = wide / 2f + (flip ? -0.5f : 0.5f), cy = high / 2f + 0.5f;
            float left = flip ? -part.Right : part.Left, right = flip ? -part.Left : part.Right;
            PointF[] corners = { new PointF(left, part.Top), new PointF(right, part.Top), new PointF(left, part.Bottom), new PointF(right, part.Bottom) };
            double turn = angle * Math.PI / 180, cos = Math.Cos(turn), sin = Math.Sin(turn);
            float u0 = at.U0, u1 = at.U1;
            // Facing left: her flipped strip, its cell read right to left as the mirrored box runs.
            if (flip && flipped) { float swap = u0; u0 = u1; u1 = swap; }
            float[] quad = new float[36];
            float[] us = { u0, u1, u0, u1 }, vs = { at.V0, at.V0, at.V1, at.V1 };
            for (int i = 0; i < 4; i++)
            {
                double x = corners[i].X * cos - corners[i].Y * sin, y = corners[i].X * sin + corners[i].Y * cos + lift;
                quad[i * 4] = (float)((cx + x) / wide * 2 - 1);
                quad[i * 4 + 1] = (float)(1 - (cy + y) / high * 2);
                quad[16 + i * 4] = us[i];
                quad[16 + i * 4 + 1] = vs[i];
            }
            quad[35] = opacity;
            Mapped mapped;
            Check(Method<MapFn>(context, 14)(context, constants, 0, WriteDiscard, 0, out mapped));
            Marshal.Copy(quad, 0, mapped.Data, quad.Length);
            Method<UnmapFn>(context, 15)(context, constants, 0);

            IntPtr[] one = { targetView };
            Method<SetTargetsFn>(context, 33)(context, 1, one, IntPtr.Zero);
            Viewport port = new Viewport { Width = wide, Height = high, MaxDepth = 1 };
            Method<SetViewportsFn>(context, 44)(context, 1, ref port);
            Method<SetTopologyFn>(context, 24)(context, TriangleStrip);
            Method<SetInputLayoutFn>(context, 17)(context, IntPtr.Zero);
            Method<SetShaderFn>(context, 11)(context, vertex, IntPtr.Zero, 0);
            Method<SetShaderFn>(context, 9)(context, pixel, IntPtr.Zero, 0);
            IntPtr[] buffers = { constants }, views = { view }, samplers = { sampler };
            Method<SetBuffersFn>(context, 7)(context, 0, 1, buffers);
            Method<SetBuffersFn>(context, 16)(context, 0, 1, buffers);
            Method<SetBuffersFn>(context, 8)(context, 0, 1, views);
            Method<SetBuffersFn>(context, 10)(context, 0, 1, samplers);
            Method<SetBlendFn>(context, 35)(context, blend, new float[4], 0xFFFFFFFF);
            Method<SetRasterFn>(context, 43)(context, raster);
            Method<DrawFn>(context, 13)(context, 4, 0);
        }

        // For the checks: the canvas read back, premultiplied as her CPU frames are.
        internal Bitmap Read()
        {
            if (staging == IntPtr.Zero)
            {
                TexDesc desc = new TexDesc { Width = (uint)wide, Height = (uint)high, MipLevels = 1, ArraySize = 1, Format = Bgra, SampleCount = 1, Usage = Staging, CpuAccess = CpuRead };
                Check(Method<CreateTextureFn>(device, 5)(device, ref desc, IntPtr.Zero, out staging));
            }
            Method<CopyFn>(context, 47)(context, staging, target);
            Mapped mapped;
            Check(Method<MapFn>(context, 14)(context, staging, 0, MapRead, 0, out mapped));
            Bitmap made = new Bitmap(wide, high, PixelFormat.Format32bppPArgb);
            try
            {
                BitmapData bits = made.LockBits(new Rectangle(0, 0, wide, high), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                byte[] row = new byte[wide * 4];
                for (int y = 0; y < high; y++)
                {
                    Marshal.Copy(new IntPtr(mapped.Data.ToInt64() + (long)y * mapped.RowPitch), row, 0, row.Length);
                    Marshal.Copy(row, 0, new IntPtr(bits.Scan0.ToInt64() + (long)y * bits.Stride), row.Length);
                }
                made.UnlockBits(bits);
            }
            finally { Method<UnmapFn>(context, 15)(context, staging, 0); }
            return made;
        }

        // The canvas copied straight into her frame's memory (premultiplied, four bytes a pixel, rows stride apart). False
        // when the card hasn't finished it within ReadWait: her window thread never waits longer on a stuck card.
        internal bool ReadInto(IntPtr pixels, int stride)
        {
            if (staging == IntPtr.Zero)
            {
                TexDesc desc = new TexDesc { Width = (uint)wide, Height = (uint)high, MipLevels = 1, ArraySize = 1, Format = Bgra, SampleCount = 1, Usage = Staging, CpuAccess = CpuRead };
                Check(Method<CreateTextureFn>(device, 5)(device, ref desc, IntPtr.Zero, out staging));
            }
            Method<CopyFn>(context, 47)(context, staging, target);
            // Sent to the card at once: a read that doesn't wait can leave the copy queued, each try then costing a coarse
            // tick of her window. The first tries only give the core away; a wait past them sleeps.
            Method<PlainFn>(context, 111)(context);
            Mapped mapped;
            System.Diagnostics.Stopwatch waited = System.Diagnostics.Stopwatch.StartNew();
            int result;
            while ((result = Method<MapFn>(context, 14)(context, staging, 0, MapRead, DoNotWait, out mapped)) == StillDrawing)
            {
                if (waited.ElapsedMilliseconds >= ReadWait) return false;
                if (waited.ElapsedMilliseconds < SpinMs) System.Threading.Thread.Yield(); else System.Threading.Thread.Sleep(1);
            }
            Check(result);
            try
            {
                for (int y = 0; y < high; y++)
                    MoveMemory(new IntPtr(pixels.ToInt64() + (long)y * stride), new IntPtr(mapped.Data.ToInt64() + (long)y * mapped.RowPitch), new UIntPtr((uint)(wide * 4)));
            }
            finally { Method<UnmapFn>(context, 15)(context, staging, 0); }
            return true;
        }

        // Longest a frame waits on the card, in ms; Map's do-not-wait flag and the answer it gives while the card still draws.
        internal const int ReadWait = 250;
        private const int SpinMs = 2;
        private const uint DoNotWait = 0x100000;
        private const int StillDrawing = unchecked((int)0x887A000A);

        // Nonzero once Windows has taken the card away (a driver reset, sleep, another program's crash): what it draws then is
        // nothing, with no error from the drawing itself.
        internal int Removed() { return Method<RemovedFn>(device, 39)(device); }

        // Her art changed: the sheets on the card go, made again as they are drawn.
        internal void Forget()
        {
            foreach (Atlas atlas in atlases.Values) Free(atlas);
            atlases.Clear();
        }

        private static void Free(Atlas atlas)
        {
            for (int i = atlas.Pages.Length - 1; i >= 0; i--) if (atlas.Pages[i] != IntPtr.Zero) Marshal.Release(atlas.Pages[i]);
        }

        // Whether her art by that name is on the card already.
        internal bool Has(string name) { return atlases.ContainsKey(name); }

        // Her art by that name onto the card now, ahead of its first frame.
        internal void Put(string name, Bitmap strip, int width) { Sheets(name, strip, width); }

        // What is on the card, for her log.
        internal string Said()
        {
            long bytes = 0;
            foreach (Atlas atlas in atlases.Values) bytes += atlas.Bytes;
            return atlases.Count + " animations in " + SheetCount + " sheets, " + (bytes / 1048576.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
        }

        internal int SheetCount { get { int sheets = 0; foreach (Atlas atlas in atlases.Values) sheets += atlas.Pages.Length / 2; return sheets; } }

        // An animation's sheets, packed the first time it is asked for and kept; made again only if its cells changed shape
        // (a skin's strip under the same name).
        private Atlas Sheets(string name, Bitmap strip, int width)
        {
            object key = (object)name ?? strip;
            Atlas atlas;
            if (atlases.TryGetValue(key, out atlas))
            {
                if (atlas.Width == width && atlas.Wide == strip.Width && atlas.High == strip.Height) return atlas;
                Free(atlas);
                atlases.Remove(key);
            }
            atlas = Pack(strip, width);
            atlases[key] = atlas;
            return atlas;
        }

        private static int Align(int value) { return (value + Grid - 1) / Grid * Grid; }

        private unsafe Atlas Pack(Bitmap strip, int width)
        {
            int cells = Math.Max(1, strip.Width / Math.Max(1, width)), tall = strip.Height;
            Atlas atlas = new Atlas { Width = width, Wide = strip.Width, High = tall, Cells = new Placed[cells] };
            width = Math.Max(1, Math.Min(width, strip.Width));
            BitmapData bits = strip.LockBits(new Rectangle(Point.Empty, strip.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            List<IntPtr> pages = new List<IntPtr>();
            try
            {
                uint* pixels = (uint*)bits.Scan0.ToPointer();
                int stride = bits.Stride / 4;
                // Each cell cut to what shows in it, plus Margin.
                for (int c = 0; c < cells; c++)
                {
                    int x0 = c * width, minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
                    for (int y = 0; y < tall; y++)
                    {
                        uint* row = pixels + (long)y * stride + x0;
                        for (int x = 0; x < width; x++)
                            if (row[x] >> 24 != 0)
                            {
                                if (x < minX) minX = x;
                                if (x > maxX) maxX = x;
                                if (y < minY) minY = y;
                                maxY = y;
                            }
                    }
                    atlas.Cells[c].Page = -1;
                    if (maxX >= 0) atlas.Cells[c].Art = Rectangle.FromLTRB(Math.Max(0, minX - Margin), Math.Max(0, minY - Margin), Math.Min(width, maxX + 1 + Margin), Math.Min(tall, maxY + 1 + Margin));
                }
                // Laid out in rows on a sheet near square, a new sheet when one is full.
                long area = 0;
                int widest = Grid;
                foreach (Placed placed in atlas.Cells)
                    if (!placed.Art.IsEmpty)
                    {
                        int slotWide = Align(placed.Art.Width + 2 * Gutter), slotHigh = Align(placed.Art.Height + 2 * Gutter);
                        area += (long)slotWide * slotHigh;
                        widest = Math.Max(widest, slotWide);
                    }
                int across = Math.Min(Sheet, Math.Max(widest, Align((int)Math.Ceiling(Math.Sqrt(area) * 1.05))));
                Point[] slots = new Point[cells];
                List<Size> sizes = new List<Size>();
                int px = 0, py = 0, rowHigh = 0, page = 0, pageWide = 0;
                for (int c = 0; c < cells; c++)
                {
                    if (atlas.Cells[c].Art.IsEmpty) continue;
                    int slotWide = Align(atlas.Cells[c].Art.Width + 2 * Gutter), slotHigh = Align(atlas.Cells[c].Art.Height + 2 * Gutter);
                    if (px + slotWide > across) { px = 0; py += rowHigh; rowHigh = 0; }
                    if (py + slotHigh > Sheet) { sizes.Add(new Size(pageWide, py)); page++; px = 0; py = 0; rowHigh = 0; pageWide = 0; }
                    slots[c] = new Point(px, py);
                    atlas.Cells[c].Page = page;
                    px += slotWide;
                    rowHigh = Math.Max(rowHigh, slotHigh);
                    pageWide = Math.Max(pageWide, px);
                }
                if (pageWide > 0) sizes.Add(new Size(pageWide, py + rowHigh));
                foreach (Size size in sizes)
                {
                    IntPtr texture, view, clearer;
                    TexDesc desc = new TexDesc { Width = (uint)size.Width, Height = (uint)size.Height, MipLevels = Levels, ArraySize = 1, Format = Bgra, SampleCount = 1, Usage = Default, BindFlags = BindShaderResource | BindRenderTarget, MiscFlags = GenerateMipsFlag };
                    Check(Method<CreateTextureFn>(device, 5)(device, ref desc, IntPtr.Zero, out texture));
                    pages.Add(texture);
                    Check(Method<CreateTargetViewFn>(device, 9)(device, texture, IntPtr.Zero, out clearer));
                    Method<ClearTargetFn>(context, 50)(context, clearer, new float[4]);
                    Marshal.Release(clearer);
                    Check(Method<CreateViewFn>(device, 7)(device, texture, IntPtr.Zero, out view));
                    pages.Add(view);
                    atlas.Bytes += (long)size.Width * size.Height * 4 * 4 / 3;
                }
                // Each cell into its slot: its kept part Gutter in, clear around it; where the part meets the cell's top or
                // bottom, that row carried on through the gutter, as the strip's own edge was read before.
                for (int c = 0; c < cells; c++)
                {
                    Rectangle art = atlas.Cells[c].Art;
                    if (art.IsEmpty) continue;
                    int slotWide = Align(art.Width + 2 * Gutter), slotHigh = Align(art.Height + 2 * Gutter);
                    uint[] slot = new uint[slotWide * slotHigh];
                    for (int y = 0; y < slotHigh; y++)
                    {
                        int from = y - Gutter + art.Top;
                        if (from < art.Top) { if (art.Top != 0) continue; from = art.Top; }
                        if (from >= art.Bottom) { if (art.Bottom != tall) continue; from = art.Bottom - 1; }
                        uint* row = pixels + (long)from * stride + c * width + art.Left;
                        for (int x = 0; x < art.Width; x++) slot[y * slotWide + Gutter + x] = row[x];
                    }
                    Size size = sizes[atlas.Cells[c].Page];
                    Box into = new Box { Left = (uint)slots[c].X, Top = (uint)slots[c].Y, Front = 0, Right = (uint)(slots[c].X + slotWide), Bottom = (uint)(slots[c].Y + slotHigh), Back = 1 };
                    fixed (uint* data = slot) Method<UpdateBoxFn>(context, 48)(context, pages[atlas.Cells[c].Page * 2], 0, ref into, new IntPtr(data), (uint)(slotWide * 4), 0);
                    atlas.Cells[c].U0 = (float)(slots[c].X + Gutter) / size.Width;
                    atlas.Cells[c].U1 = (float)(slots[c].X + Gutter + art.Width) / size.Width;
                    atlas.Cells[c].V0 = (float)(slots[c].Y + Gutter) / size.Height;
                    atlas.Cells[c].V1 = (float)(slots[c].Y + Gutter + art.Height) / size.Height;
                }
                // With its smaller copies made on the card, so drawn small she is averaged as her CPU drawing is, not
                // sampled to flicker at her finest edges.
                for (int i = 1; i < pages.Count; i += 2) Method<GenerateMipsFn>(context, 54)(context, pages[i]);
            }
            catch
            {
                for (int i = pages.Count - 1; i >= 0; i--) Marshal.Release(pages[i]);
                throw;
            }
            finally { strip.UnlockBits(bits); }
            atlas.Pages = pages.ToArray();
            return atlas;
        }

        // Devices made and let go of, for the checks.
        internal static int Made, Freed;

        public void Dispose()
        {
            if (device != IntPtr.Zero) System.Threading.Interlocked.Increment(ref Freed);
            Forget();
            Release(ref staging);
            Release(ref targetView);
            Release(ref target);
            Release(ref raster);
            Release(ref blend);
            Release(ref sampler);
            Release(ref constants);
            Release(ref pixel);
            Release(ref vertex);
            Settle(context);
            Release(ref context);
            Release(ref device);
        }

        private static IntPtr Compile(string entry, string profile)
        {
            byte[] text = Encoding.ASCII.GetBytes(Shader);
            IntPtr code, errors;
            int result = D3DCompile(text, (UIntPtr)text.Length, "body", IntPtr.Zero, IntPtr.Zero, entry, profile, 0, 0, out code, out errors);
            if (result < 0)
            {
                string said = errors == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(BlobData(errors));
                if (errors != IntPtr.Zero) Marshal.Release(errors);
                throw new ExternalException("Her body shader didn't compile: " + said, result);
            }
            if (errors != IntPtr.Zero) Marshal.Release(errors);
            return code;
        }

        private static IntPtr BlobData(IntPtr blob) { return Method<BlobPointerFn>(blob, 3)(blob); }
        private static UIntPtr BlobSize(IntPtr blob) { return Method<BlobSizeFn>(blob, 4)(blob); }

        // Its work let go of before the device is: released unflushed, Windows can hold on to the device a while.
        private static void Settle(IntPtr context)
        {
            if (context == IntPtr.Zero) return;
            Method<PlainFn>(context, 110)(context);
            Method<PlainFn>(context, 111)(context);
        }

        private delegate void PlainFn(IntPtr self);

        private static void Release(ref IntPtr value) { if (value != IntPtr.Zero) { Marshal.Release(value); value = IntPtr.Zero; } }

        private static void Check(int result) { if (result < 0) throw new ExternalException("Direct3D failed", result); }

        // The adapter behind a device: null when it is a real card, else why it is not.
        internal static Func<string, uint, ulong, string> Judge = delegate(string name, uint vendor, ulong memory)
        {
            if (vendor == 0x1414) return name + " is Windows' software renderer";
            if (memory == 0) return name + " reports no video memory";
            // A virtual machine's own display adapter, even with a Direct3D driver and video memory of its own, is the
            // processor underneath: reading her back off it stalls. A card passed through to a virtual machine keeps its
            // own maker's id and is taken.
            string machine = VirtualAdapter(vendor);
            if (machine != null) return name + " is " + machine + "'s virtual adapter";
            return null;
        };

        private static string VirtualAdapter(uint vendor)
        {
            switch (vendor)
            {
                case 0x80EE: return "VirtualBox";
                case 0x15AD: return "VMware";
                case 0x1AB8: return "Parallels";
                case 0x1234: return "QEMU";
                case 0x1AF4: case 0x1B36: return "a virtio machine";
                default: return null;
            }
        }

        private static string NotACard(IntPtr device)
        {
            IntPtr dxgi, adapter;
            Guid iid = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            if (Marshal.QueryInterface(device, ref iid, out dxgi) < 0) return null;
            try
            {
                if (Method<GetAdapterFn>(dxgi, 7)(dxgi, out adapter) < 0) return null;
                try
                {
                    AdapterDesc desc;
                    if (Method<GetDescFn>(adapter, 8)(adapter, out desc) < 0) return null;
                    return Judge((desc.Description ?? "").Trim(), desc.VendorId, desc.DedicatedVideoMemory.ToUInt64());
                }
                finally { Marshal.Release(adapter); }
            }
            finally { Marshal.Release(dxgi); }
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetAdapterFn(IntPtr self, out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetDescFn(IntPtr self, out AdapterDesc desc);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AdapterDesc
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
            public uint VendorId, DeviceId, SubSysId, Revision;
            public UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
            public long Luid;
        }

        private static T Method<T>(IntPtr instance, int slot) where T : class
        {
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size), typeof(T));
        }

        private const uint Bgra = 87, BgraSupport = 0x20, SdkVersion = 7, Default = 0, Dynamic = 2, Staging = 3;
        private const uint BindConstant = 0x4, BindShaderResource = 0x8, BindRenderTarget = 0x20, CpuWrite = 0x10000, CpuRead = 0x20000;
        private const uint GenerateMipsFlag = 0x1;
        private const int Hardware = 1, MapRead = 1, WriteDiscard = 4, TriangleStrip = 5;
        private const int Linear = 0x15, Clamp = 3, Never = 1, One = 2, InverseSourceAlpha = 6, Add = 1;

        [StructLayout(LayoutKind.Sequential)] private struct TexDesc { public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CpuAccess, MiscFlags; }
        [StructLayout(LayoutKind.Sequential)] private struct BufferDesc { public uint ByteWidth, Usage, BindFlags, CpuAccess, MiscFlags, Stride; }
        [StructLayout(LayoutKind.Sequential)] private struct SubresourceData { public IntPtr Memory; public uint Pitch, SlicePitch; }
        [StructLayout(LayoutKind.Sequential)] private struct Mapped { public IntPtr Data; public uint RowPitch, DepthPitch; }
        [StructLayout(LayoutKind.Sequential)] private struct Viewport { public float X, Y, Width, Height, MinDepth, MaxDepth; }
        [StructLayout(LayoutKind.Sequential)]
        private struct SamplerDesc
        {
            public int Filter, AddressU, AddressV, AddressW;
            public float LodBias;
            public uint MaxAnisotropy;
            public int Comparison;
            public float Border0, Border1, Border2, Border3, MinLod, MaxLod;
        }
        [StructLayout(LayoutKind.Sequential)] private struct TargetBlend { public int Enable, Source, Dest, Op, SourceAlpha, DestAlpha, OpAlpha, Mask; }
        [StructLayout(LayoutKind.Sequential)]
        private struct BlendDesc
        {
            public int AlphaToCoverage, Independent;
            public TargetBlend Target0, Target1, Target2, Target3, Target4, Target5, Target6, Target7;
        }
        [StructLayout(LayoutKind.Sequential)] private struct Box { public uint Left, Top, Front, Right, Bottom, Back; }
        [StructLayout(LayoutKind.Sequential)] private struct RasterDesc { public int Fill, Cull, FrontCcw, DepthBias; public float BiasClamp, SlopeBias; public int DepthClip, Scissor, Multisample, LineAa; }

        private delegate IntPtr BlobPointerFn(IntPtr self);
        private delegate UIntPtr BlobSizeFn(IntPtr self);
        private delegate int RemovedFn(IntPtr self);
        private delegate int CreateVertexShaderFn(IntPtr self, IntPtr code, UIntPtr size, IntPtr linkage, out IntPtr shader);
        private delegate int CreatePixelShaderFn(IntPtr self, IntPtr code, UIntPtr size, IntPtr linkage, out IntPtr shader);
        private delegate int CreateBufferFn(IntPtr self, ref BufferDesc desc, IntPtr initial, out IntPtr buffer);
        private delegate int CreateTextureFn(IntPtr self, ref TexDesc desc, IntPtr initial, out IntPtr texture);
        private delegate int CreateTextureDataFn(IntPtr self, ref TexDesc desc, ref SubresourceData initial, out IntPtr texture);
        private delegate int CreateViewFn(IntPtr self, IntPtr resource, IntPtr desc, out IntPtr view);
        private delegate int CreateTargetViewFn(IntPtr self, IntPtr resource, IntPtr desc, out IntPtr view);
        private delegate int CreateSamplerFn(IntPtr self, ref SamplerDesc desc, out IntPtr state);
        private delegate int CreateBlendFn(IntPtr self, ref BlendDesc desc, out IntPtr state);
        private delegate int CreateRasterFn(IntPtr self, ref RasterDesc desc, out IntPtr state);
        private delegate void ClearTargetFn(IntPtr self, IntPtr view, float[] colour);
        private delegate int MapFn(IntPtr self, IntPtr resource, uint sub, int type, uint flags, out Mapped mapped);
        private delegate void UnmapFn(IntPtr self, IntPtr resource, uint sub);
        private delegate void SetTargetsFn(IntPtr self, uint count, IntPtr[] views, IntPtr depth);
        private delegate void SetViewportsFn(IntPtr self, uint count, ref Viewport port);
        private delegate void SetTopologyFn(IntPtr self, int topology);
        private delegate void SetInputLayoutFn(IntPtr self, IntPtr layout);
        private delegate void SetShaderFn(IntPtr self, IntPtr shader, IntPtr classes, uint count);
        private delegate void SetBuffersFn(IntPtr self, uint start, uint count, IntPtr[] items);
        private delegate void SetBlendFn(IntPtr self, IntPtr state, float[] factor, uint mask);
        private delegate void SetRasterFn(IntPtr self, IntPtr state);
        private delegate void DrawFn(IntPtr self, uint count, uint start);
        private delegate void CopyFn(IntPtr self, IntPtr target, IntPtr source);
        private delegate void UpdateBoxFn(IntPtr self, IntPtr target, uint sub, ref Box box, IntPtr data, uint rowPitch, uint depthPitch);
        private delegate void GenerateMipsFn(IntPtr self, IntPtr view);

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
        private static extern void MoveMemory(IntPtr target, IntPtr source, UIntPtr count);

        [DllImport("d3d11.dll")]
        private static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, uint flags, IntPtr levels, uint levelCount, uint sdk, out IntPtr device, out int level, out IntPtr context);

        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
        private static extern int D3DCompile(byte[] source, UIntPtr size, string name, IntPtr defines, IntPtr include, string entry, string target, uint flags1, uint flags2, out IntPtr code, out IntPtr errors);
    }
}

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
#if CHECKS
        // At her smallest size: how far the card's frame is from her CPU drawing, colour and all, at a few sampler biases.
        private string GpuAtSmallest(int size)
        {
            Clip shown = idle;
            Bitmap art = shown.Strip;
            int width = art.Width / shown.Count;
            float tall = size * shown.Height, wide = tall * width / art.Height;
            RectangleF box = new RectangleF(-wide / 2f + shown.ShiftX * size, -tall / 2f + shown.ShiftY * size, wide, tall);
            Size canvas = Size;
            List<string> said = new List<string>();
            float biasWas = BodyGpu.LodBias;
            try
            {
                foreach (float bias in new[] { 0f, -0.25f, -0.5f, -0.75f })
                {
                    BodyGpu.LodBias = bias;
                    using (BodyGpu gpu = new BodyGpu())
                    using (Native.Surface cpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                    using (Native.Surface gpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                    {
                        gpu.Canvas(canvas.Width, canvas.Height);
                        cpuSurface.ClearBody();
                        bodySampler.Copy(cpuSurface, art, 0, width, box, new PointF(canvas.Width / 2f, canvas.Height / 2f), 0.6f, 0.4f, false);
                        gpu.Clear();
                        gpu.Cell(art, 0, width, box, false, 0.6f, 0.4f, 1);
                        gpu.ReadInto(gpuSurface.Pixels, canvas.Width * 4);
                        // All of her, and her solid inside alone: GetPixel takes the alpha back out, so a faint edge's rounding reads large.
                        long sum = 0, counted = 0, solidSum = 0, solid = 0;
                        for (int y = 0; y < canvas.Height; y++)
                            for (int x = 0; x < canvas.Width; x++)
                            {
                                Color a = cpuSurface.Image.GetPixel(x, y), b = gpuSurface.Image.GetPixel(x, y);
                                if (a.A == 0 && b.A == 0) continue;
                                int off = (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) + Math.Abs(a.A - b.A)) / 4;
                                sum += off;
                                counted++;
                                if (a.A > 200 && b.A > 200) { solidSum += off; solid++; }
                            }
                        System.Globalization.CultureInfo plain = System.Globalization.CultureInfo.InvariantCulture;
                        said.Add(bias.ToString("0.00", plain) + ": " + (counted == 0 ? "nothing" : ((double)sum / counted).ToString("0.00", plain) + ", solid " + (solid == 0 ? "none" : ((double)solidSum / solid).ToString("0.00", plain))));
                    }
                }
            }
            finally { BodyGpu.LodBias = biasWas; }
            return "at size " + size + ", mean off her CPU drawing over her by sampler bias " + string.Join(", ", said.ToArray());
        }

        // Her body drawn by the graphics card matches her CPU sampler, upright and turned, facing either way: under 2 levels
        // a pixel on average and at most 4% of her far off (bicubic against the card's filter at her finest edges).
        private void SmokeBodyGpu(System.Collections.Generic.List<string> checks, string output)
        {
            // Only a real card draws her: Windows' software renderer and a virtual machine's adapter with no video memory don't.
            if (BodyGpu.Judge("Microsoft Basic Render Driver", 0x1414, 0) == null || BodyGpu.Judge("VirtualBox Graphics Adapter (WDDM)", 0x80EE, 0) == null || BodyGpu.Judge("VirtualBox Graphics Adapter (WDDM)", 0x80EE, 128UL << 20) == null
                || BodyGpu.Judge("VMware SVGA 3D", 0x15AD, 256UL << 20) == null || BodyGpu.Judge("NVIDIA GeForce RTX 3060", 0x10DE, 12UL << 30) != null)
                throw new Exception("A card was judged wrongly: the software renderer, a card with no video memory or a virtual machine's adapter was taken, or a real one refused.");
            checks.Add("PASS her body only goes on a real card: Windows' software renderer, an adapter with no video memory and a virtual machine's own adapter (VirtualBox or VMware, even with a Direct3D driver and video memory) draw her on the processor instead");
            BodyGpu gpu;
            try { gpu = new BodyGpu(); }
            catch (Exception error) { checks.Add("LIMIT her body on the graphics card: Direct3D wouldn't start here (" + error.Message + ")"); return; }
            using (gpu)
            {
                Clip shown = idle;
                Bitmap art = shown.Strip;
                int width = art.Width / shown.Count;
                float tall = preferences.Size * shown.Height, wide = tall * width / art.Height;
                RectangleF box = new RectangleF(-wide / 2f + shown.ShiftX * preferences.Size, -tall / 2f + shown.ShiftY * preferences.Size, wide, tall);
                Size canvas = Size;
                List<string> said = new List<string>(), wrong = new List<string>();
                // The frames it draws instead of her CPU drawing: turned a little or lifted by part of a pixel (her breathing
                // and sway), and turned further (a lean, a drag), each facing either way.
                float[][] looks = { new[] { 0.6f, 0.4f }, new[] { -0.8f, 1.3f }, new[] { 6f, 0.5f } };
                gpu.Canvas(canvas.Width, canvas.Height);
                foreach (float[] look in looks)
                    foreach (bool flip in new[] { false, true })
                    {
                        Bitmap strip = (flip ? shown.Flipped : null) ?? art;
                        using (Native.Surface cpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                        using (Native.Surface gpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                        {
                            cpuSurface.ClearBody();
                            bodySampler.Copy(cpuSurface, strip, 0, width, box, new PointF(canvas.Width / 2f, canvas.Height / 2f), look[0], look[1], flip);
                            gpu.Clear();
                            gpu.Cell(strip, 0, width, box, flip, look[0], look[1], 1);
                            gpu.ReadInto(gpuSurface.Pixels, canvas.Width * 4);
                            long sum = 0, far = 0, solid = 0;
                            for (int y = 0; y < canvas.Height; y += 2)
                                for (int x = 0; x < canvas.Width; x += 2)
                                {
                                    int a = cpuSurface.Image.GetPixel(x, y).A, b = gpuSurface.Image.GetPixel(x, y).A;
                                    sum += Math.Abs(a - b);
                                    if (Math.Abs(a - b) > 96) far++;
                                    if (a > 128) solid++;
                                }
                            long looked = (long)((canvas.Width + 1) / 2) * ((canvas.Height + 1) / 2);
                            double mean = (double)sum / looked, farShare = solid == 0 ? 1 : (double)far / solid;
                            said.Add(look[0] + " deg " + look[1] + " px " + (flip ? "facing left" : "facing right") + ": mean " + mean.ToString("0.00") + ", far off " + (farShare * 100).ToString("0.0") + "%");
                            if (solid == 0 || mean > 2 || farShare > 0.04) wrong.Add(said[said.Count - 1]);
                        }
                    }
                // Talking: her body and a mouth cell over it, against the same two drawn in Draw's transform.
                Bitmap lips = (idle.Old ? mouth : idleMouth).Strip;
                foreach (bool flip in new[] { false, true })
                {
                    Bitmap strip = (flip ? shown.Flipped : null) ?? art;
                    using (Native.Surface cpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                    using (Native.Surface gpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                    {
                        cpuSurface.ClearBody();
                        using (Graphics paint = Graphics.FromImage(cpuSurface.Image))
                        {
                            paint.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceOver;
                            paint.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
                            paint.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            paint.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                            paint.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                            paint.TranslateTransform(canvas.Width / 2f, canvas.Height / 2f + 0.6f);
                            paint.RotateTransform(-0.5f);
                            if (flip) paint.ScaleTransform(-1, 1);
                            paint.DrawImage(strip, box, new RectangleF(0, 0, width, strip.Height), GraphicsUnit.Pixel);
                            paint.DrawImage(lips, box, new RectangleF(2 * width, 0, width, lips.Height), GraphicsUnit.Pixel);
                        }
                        gpu.Clear();
                        gpu.Cell(strip, 0, width, box, flip, -0.5f, 0.6f, 1);
                        gpu.Cell(lips, 2, width, box, flip, -0.5f, 0.6f, 1, false);
                        gpu.ReadInto(gpuSurface.Pixels, canvas.Width * 4);
                        long sum = 0, far = 0, solid = 0;
                        for (int y = 0; y < canvas.Height; y += 2)
                            for (int x = 0; x < canvas.Width; x += 2)
                            {
                                Color a = cpuSurface.Image.GetPixel(x, y), b = gpuSurface.Image.GetPixel(x, y);
                                int d = (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) + Math.Abs(a.A - b.A)) / 4;
                                sum += d;
                                if (d > 96) far++;
                                if (a.A > 128) solid++;
                            }
                        long looked = (long)((canvas.Width + 1) / 2) * ((canvas.Height + 1) / 2);
                        double mean = (double)sum / looked, farShare = solid == 0 ? 1 : (double)far / solid;
                        said.Add("talking " + (flip ? "facing left" : "facing right") + ": mean " + mean.ToString("0.00") + ", far off " + (farShare * 100).ToString("0.0") + "%");
                        if (solid == 0 || mean > 2 || farShare > 0.04) wrong.Add(said[said.Count - 1]);
                    }
                }
                double each;
                using (Native.Surface into = new Native.Surface(canvas.Width, canvas.Height))
                {
                    System.Diagnostics.Stopwatch timed = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < 100; i++) { gpu.Clear(); gpu.Cell(art, i % shown.Count, width, box, false, i % 7, i % 3, 1); gpu.ReadInto(into.Pixels, canvas.Width * 4); }
                    each = timed.Elapsed.TotalMilliseconds / 100;
                }
                if (wrong.Count > 0) throw new Exception("Her body on the graphics card didn't match her CPU drawing: " + string.Join("; ", wrong.ToArray()));
                foreach (int size in new[] { MinSize, 200, 241, MaxSize }) checks.Add("INFO " + GpuAtSmallest(size));
                checks.Add("PASS her body on the graphics card matches her CPU drawing (" + string.Join("; ", said.ToArray()) + "), and a frame drawn there and copied into hers takes " + each.ToString("0.000") + " ms");
            }
        }

        // Her art as atlases on the card: every cell of every animation draws there, perch and lying match her CPU
        // drawing, and art loaded again after resting goes up no second time.
        private void SmokeCardAtlas(List<string> checks)
        {
            string skinWas = SkinFolder, asked = Environment.GetEnvironmentVariable("CAPRI_SKIN_CHECK");
            try
            {
                CardAtlasLook(checks, null);
                if (!string.IsNullOrEmpty(asked) && System.IO.Directory.Exists(asked)) { SkinFolder = asked; Reskinned(); CardAtlasLook(checks, System.IO.Path.GetFileName(asked)); }
            }
            finally { if (SkinFolder != skinWas) { SkinFolder = skinWas; Reskinned(); } }
        }

        private unsafe void CardAtlasLook(List<string> checks, string skin)
        {
            BodyGpu gpu;
            try { gpu = new BodyGpu(); }
            catch (Exception error) { checks.Add("LIMIT her art on the graphics card: Direct3D wouldn't start here (" + error.Message + ")"); return; }
            using (gpu)
            {
                Size canvas = Size;
                gpu.Canvas(canvas.Width, canvas.Height);
                List<string> wrong = new List<string>(), matched = new List<string>();
                int animations = 0, drawnCells = 0;
                double slowest = 0;
                string slowestName = "";
                using (Native.Surface cpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                using (Native.Surface gpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                {
                    foreach (Clip each in Clip.Every())
                        foreach (bool left in new[] { false, true })
                        {
                            Bitmap strip = left ? each.FlippedNow : each.Strip;
                            if (strip == null || each.IsFlipped(strip) != left) continue;
                            string name = each.ArtName(left);
                            if (gpu.Has(name)) continue;
                            animations++;
                            int width = strip.Width / Math.Max(1, each.Count);
                            float tall = preferences.Size * each.Height, wide = tall * width / strip.Height;
                            RectangleF box = new RectangleF(-wide / 2f + each.ShiftX * preferences.Size, -tall / 2f + each.ShiftY * preferences.Size, wide, tall);
                            bool compare = each == perch || each == laydown;
                            double worst = 0;
                            System.Diagnostics.Stopwatch packing = System.Diagnostics.Stopwatch.StartNew();
                            gpu.Put(name, strip, width);
                            if (packing.Elapsed.TotalMilliseconds > slowest) { slowest = packing.Elapsed.TotalMilliseconds; slowestName = name.Replace("Capri.Sprite.", ""); }
                            for (int cell = 0; cell < each.Count; cell++)
                            {
                                gpu.Clear();
                                gpu.Cell(name, strip, cell, width, box, left, 0.6f, 0.4f, 1, true);
                                gpu.ReadInto(gpuSurface.Pixels, canvas.Width * 4);
                                uint* drawn = (uint*)gpuSurface.Pixels.ToPointer();
                                long solid = 0, count = (long)canvas.Width * canvas.Height;
                                // Half her CPU's mark: a fading frame's faint pixels come out a touch fainter filtered, not missing.
                                for (long i = 0; i < count; i++) if (drawn[i] >> 24 >= 32) solid++;
                                cpuSurface.ClearBody();
                                bodySampler.Copy(cpuSurface, strip, cell, width, box, new PointF(canvas.Width / 2f, canvas.Height / 2f), 0.6f, 0.4f, left);
                                uint* cpu = (uint*)cpuSurface.Pixels.ToPointer();
                                long held = 0, sum = 0;
                                for (long i = 0; i < count; i++)
                                {
                                    if (cpu[i] >> 24 >= 64) held++;
                                    sum += Math.Abs((int)(drawn[i] >> 24) - (int)(cpu[i] >> 24));
                                }
                                // Under half of what her CPU draws of the cell is her missing there.
                                if (held >= 20 && solid < held / 2) wrong.Add(name + " cell " + cell + " drew " + solid + " px of her CPU's " + held);
                                else if (held >= 20) drawnCells++;
                                if (compare) worst = Math.Max(worst, (double)sum / count);
                            }
                            if (compare)
                            {
                                matched.Add(name.Replace("Capri.Sprite.", "") + " worst mean " + worst.ToString("0.00"));
                                if (worst > 2) wrong.Add(name + " off her CPU drawing by " + worst.ToString("0.00") + " a pixel");
                            }
                        }
                }
                int sheets = gpu.SheetCount;
                string said = gpu.Said();
                // Her art in memory again after resting is another picture of the same art: kept by its name, it isn't sent again.
                Bitmap again = (Bitmap)perch.Strip.Clone();
                try { gpu.Put(perch.ArtName(false), again, again.Width / perch.Count); }
                finally { again.Dispose(); }
                if (gpu.SheetCount != sheets) wrong.Add("her perch loaded again went up again (" + sheets + " sheets, then " + gpu.SheetCount + ")");
                if (animations < 20) wrong.Add("only " + animations + " animations looked at");
                if (wrong.Count > 0) throw new Exception("Her art on the graphics card" + (skin == null ? "" : " in " + skin) + ": " + string.Join("; ", wrong.GetRange(0, Math.Min(8, wrong.Count)).ToArray()));
                checks.Add("PASS her art" + (skin == null ? "" : " in " + skin) + " on the graphics card as atlases: " + said + ", every one of " + drawnCells + " cells with art draws there, both ways round; " + string.Join(", ", matched.ToArray()) + "; loaded again it goes up no second time; the slowest to pack and send, " + slowestName + ", " + slowest.ToString("0") + " ms");
            }
        }

#endif
    }
}
