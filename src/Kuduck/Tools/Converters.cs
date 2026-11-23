// Turning documents into other kinds: PDF to Word and Excel with the document helper; Word to PDF with Word or
// LibreOffice when one is installed.
using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kuduck.Services;

namespace Kuduck.Tools
{
    /// <summary>Runs the bundled document helper for PDF → Word and PDF → Excel.</summary>
    public static class HelperRunner
    {
        /// <summary>
        /// Runs the document helper (pdf2word or pdf2excel) on a file. Returns the result's path; throws with the
        /// helper's message when it fails.
        /// </summary>
        public static async Task<string> ConvertAsync(string command, string input, string output, string password)
        {
            if (!File.Exists(AppPaths.HelperPath))
                throw new InvalidOperationException("The document converter is missing. Please reinstall KUDUCK.");

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = AppPaths.HelperPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                StandardInputEncoding = new System.Text.UTF8Encoding(false),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(AppPaths.HelperPath)
            };
            psi.ArgumentList.Add(command);
            psi.ArgumentList.Add(input);
            psi.ArgumentList.Add(output);
            // The password goes through the helper's input, not its command line, where other programs could read it.
            if (!string.IsNullOrEmpty(password)) psi.ArgumentList.Add("--password-stdin");

            using (Process p = Process.Start(psi))
            {
                if (p == null) throw new InvalidOperationException("Couldn't start the document converter.");
                using (StreamWriter stdin = p.StandardInput)
                {
                    if (!string.IsNullOrEmpty(password)) await stdin.WriteLineAsync(password);
                }
                Task<string> stdout = p.StandardOutput.ReadToEndAsync();
                Task<string> stderr = p.StandardError.ReadToEndAsync();
                using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromMinutes(10)))
                {
                    try { await p.WaitForExitAsync(cts.Token); }
                    catch (OperationCanceledException)
                    {
                        try { p.Kill(true); } catch { }
                        throw new TimeoutException("The conversion took too long and was stopped.");
                    }
                }
                string text = (await stdout).Trim();
                await stderr;
                string last = text.Length == 0 ? "" : text.Substring(text.LastIndexOf('\n') + 1);
                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(last))
                    {
                        bool ok = doc.RootElement.GetProperty("ok").GetBoolean();
                        string message = doc.RootElement.GetProperty("message").GetString();
                        if (!ok) throw new InvalidOperationException(message);
                        return message;
                    }
                }
                catch (JsonException)
                {
                    throw new InvalidOperationException("The document converter stopped unexpectedly.");
                }
            }
        }
    }

    /// <summary>Word → PDF using Microsoft Word if installed, otherwise LibreOffice if installed.</summary>
    public static class WordConverter
    {
        /// <summary>True when Microsoft Word is installed.</summary>
        public static bool WordInstalled => Type.GetTypeFromProgID("Word.Application") != null;

        /// <summary>Where LibreOffice is installed, or null.</summary>
        public static string FindLibreOffice()
        {
            string[] roots =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            };
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root)) continue;
                string path = Path.Combine(root, "LibreOffice", "program", "soffice.exe");
                if (File.Exists(path)) return path;
            }
            return null;
        }

        /// <summary>True when a Word document can be turned into a PDF here.</summary>
        public static bool Available => WordInstalled || FindLibreOffice() != null;

        /// <summary>Turns a Word document into a PDF (with Word, else LibreOffice). Returns the PDF's path.</summary>
        public static Task<string> ConvertAsync(string input)
        {
            string output = FileHelpers.OutputPath(input, "", ".pdf");
            if (WordInstalled) return RunOnStaThread(() => { ViaWord(input, output); return output; });
            string soffice = FindLibreOffice();
            if (soffice != null) return Task.Run(() => ViaLibreOffice(soffice, input, output));
            throw new InvalidOperationException(
                "Word → PDF needs Microsoft Word or the free LibreOffice installed on this PC.");
        }

        /// <summary>Has Word save the document as a PDF.</summary>
        private static void ViaWord(string input, string output)
        {
            Type t = Type.GetTypeFromProgID("Word.Application");
            dynamic word = Activator.CreateInstance(t);
            dynamic doc = null;
            try
            {
                word.Visible = false;
                word.DisplayAlerts = 0;
                doc = word.Documents.Open(input, false, true, false);
                doc.ExportAsFixedFormat(output, 17); // 17 = PDF
            }
            finally
            {
                try { if (doc != null) doc.Close(false); } catch { }
                try { word.Quit(false); } catch { }
            }
        }

        /// <summary>Has LibreOffice (without its window) save the document as a PDF.</summary>
        private static string ViaLibreOffice(string soffice, string input, string output)
        {
            string tempDir = Path.Combine(AppPaths.TempDir, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = soffice,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                psi.ArgumentList.Add("--headless");
                psi.ArgumentList.Add("--convert-to");
                psi.ArgumentList.Add("pdf");
                psi.ArgumentList.Add("--outdir");
                psi.ArgumentList.Add(tempDir);
                psi.ArgumentList.Add(input);
                using (Process p = Process.Start(psi))
                {
                    if (p == null || !p.WaitForExit(5 * 60 * 1000))
                        throw new TimeoutException("LibreOffice took too long to convert the file.");
                }
                string produced = Path.Combine(tempDir, Path.GetFileNameWithoutExtension(input) + ".pdf");
                if (!File.Exists(produced)) throw new InvalidOperationException("LibreOffice couldn't convert this file.");
                File.Move(produced, output);
                return output;
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        /// <summary>Does work on a thread of its own of the kind Word needs.</summary>
        private static Task<string> RunOnStaThread(Func<string> work)
        {
            TaskCompletionSource<string> tcs = new TaskCompletionSource<string>();
            Thread thread = new Thread(() =>
            {
                try { tcs.SetResult(work()); }
                catch (Exception ex) { tcs.SetException(ex); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            return tcs.Task;
        }
    }
}
