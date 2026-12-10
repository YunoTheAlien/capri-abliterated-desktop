#if !CROSS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Windows.Forms;
using Windows.Data.Pdf;
using Windows.Storage.Streams;

namespace CapriDesktop
{
    // A mod's books: a PDF they pick, read a page at a time by Windows' own text recognition on this PC. Only a book they
    // picked for that mod, or one in the mod's own folder, is read; nothing is sent anywhere.
    internal static class Books
    {
        // How many pages, or -1 when it can't be read.
        internal static int Pages(string pdf)
        {
            try
            {
                using (FileStream input = File.OpenRead(pdf))
                using (IRandomAccessStream stream = input.AsRandomAccessStream())
                    return (int)PdfDocument.LoadFromStreamAsync(stream).AsTask().GetAwaiter().GetResult().PageCount;
            }
            catch (Exception error) { Brain.Log("books", -1, "A book couldn't be opened: " + error.Message); return -1; }
        }

        // One page's words, top to bottom, or null when it can't be read. Slow: a second or two a page.
        internal static string Page(string pdf, int number)
        {
            if (!Ocr.Ready) return null;
            try
            {
                using (FileStream input = File.OpenRead(pdf))
                using (IRandomAccessStream stream = input.AsRandomAccessStream())
                {
                    PdfDocument document = PdfDocument.LoadFromStreamAsync(stream).AsTask().GetAwaiter().GetResult();
                    if (number < 1 || number > document.PageCount) return null;
                    using (PdfPage page = document.GetPage((uint)(number - 1)))
                    using (InMemoryRandomAccessStream rendered = new InMemoryRandomAccessStream())
                    {
                        page.RenderToStreamAsync(rendered, new PdfPageRenderOptions { DestinationWidth = 1600 }).AsTask().GetAwaiter().GetResult();
                        rendered.Seek(0);
                        using (Stream image = rendered.AsStreamForRead())
                        using (Bitmap bitmap = new Bitmap(image)) return string.Join("\n", Ocr.Lines(bitmap, 1, 15000).ToArray());
                    }
                }
            }
            catch (Exception error) { Brain.Log("books", -1, "A book's page couldn't be read: " + error.Message); return null; }
        }
    }

    internal sealed partial class Companion
    {
        private sealed partial class ModHost : ICapriBooks
        {
            ICapriBooks ICapriHost.Books { get { Need("books"); return this; } }

            private readonly HashSet<string> picked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // A book they picked for this mod, or one in the mod's own folder.
            private string Readable(string pdf)
            {
                if (string.IsNullOrWhiteSpace(pdf) || pdf.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null;
                string asked = Path.GetFullPath(pdf), own = Path.GetFullPath(Folder) + Path.DirectorySeparatorChar;
                lock (picked) if (!picked.Contains(asked) && !asked.StartsWith(own, StringComparison.OrdinalIgnoreCase)) return null;
                return File.Exists(asked) ? asked : null;
            }

            void ICapriBooks.Pick(string title, Action<string> chosen)
            {
                capri.Post(delegate
                {
                    string path = null;
                    using (OpenFileDialog dialog = new OpenFileDialog { Filter = "PDF books (*.pdf)|*.pdf", Title = string.IsNullOrWhiteSpace(title) ? "Pick a book" : title })
                        if (dialog.ShowDialog() == DialogResult.OK) path = Path.GetFullPath(dialog.FileName);
                    if (path != null) lock (picked) picked.Add(path);
                    if (over || chosen == null) return;
                    try { chosen(path); }
                    catch (Exception error) { Failed(error); }
                });
            }

            int ICapriBooks.Pages(string pdf)
            {
                string book = Readable(pdf);
                return book == null ? -1 : Books.Pages(book);
            }

            void ICapriBooks.Page(string pdf, int number, Action<string> read)
            {
                string book = Readable(pdf);
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string words = book == null ? null : Books.Page(book, number);
                    capri.Post(delegate
                    {
                        if (over || read == null) return;
                        try { read(words); }
                        catch (Exception error) { Failed(error); }
                    });
                });
            }

#if CHECKS
            // A check's own book, as if they had picked it.
            internal void PickedForCheck(string pdf) { lock (picked) picked.Add(Path.GetFullPath(pdf)); }
#endif
        }
    }
}
#endif
