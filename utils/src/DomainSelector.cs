using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Threading;

namespace EgoridxeZapret
{
    internal class DomainListEntry
    {
        public string FileName;
        public string FullPath;
        public string Description;
        public long SizeBytes;
        public bool Selected;
        public bool IsCatchAll;
    }

    internal class Program
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleOutputCP(uint wCodePageID);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleCP(uint wCodePageID);

        private static readonly HashSet<string> SystemListFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "list-ultimate.txt",
            "list-exclude.txt",
            "list-exclude-base.txt",
            "list-exclude-user.txt",
            "list-general-user.txt",
            "list-google.txt"
        };

        private static readonly HashSet<string> CatchAllListFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "list-russia-blacklist.txt",
            "list-community.txt"
        };

        private static readonly Dictionary<string, string> ListHints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "list-general.txt", "База Zapret 2.0 (DoH, ECH, Discord, CF, 7TV) [Рекомендуется]" },
            { "list-discord.txt", "Discord (веб, приложение, CDN, голос)" },
            { "list-youtube.txt", "YouTube, GoogleVideo, 7TV, BetterTTV" },
            { "list-cloudflare.txt", "Cloudflare (сайты за CF, workers.dev)" },
            { "list-instagram.txt", "Instagram" },
            { "list-meta.txt", "Meta / Facebook / Threads" },
            { "list-twitter.txt", "X / Twitter" },
            { "list-tiktok.txt", "TikTok" },
            { "list-telegram.txt", "Telegram" },
            { "list-steam.txt", "Steam (авто-убирает Steam из исключений)" },
            { "list-twitch.txt", "Twitch (авто-убирает Twitch из исключений)" },
            { "list-nvidia.txt", "NVIDIA (авто-убирает NVIDIA из исключений)" },
            { "list-spotify.txt", "Spotify" },
            { "list-soundcloud.txt", "SoundCloud" },
            { "list-apple.txt", "Apple сервисы" },
            { "list-rutracker.txt", "RuTracker" },
            { "list-rutor.txt", "Rutor" },
            { "list-nnmclub.txt", "NNM-Club" },
            { "list-rezka.txt", "HDRezka" },
            { "list-rockstargames.txt", "Rockstar Games" },
            { "list-chess.txt", "Chess.com" },
            { "list-speedtest.txt", "Speedtest.net" },
            { "list-russia-blacklist.txt", "Общий реестр блокировок РФ (~124 000 доменов)" },
            { "list-community.txt", "Огромный community-список (~1.1 млн, медленный старт!)" }
        };

        static int Main(string[] args)
        {
            InitConsole();

            string rootDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            string listsDir = Path.Combine(rootDir, "lists");

            if (args != null && args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                List<DomainListEntry> testEntries = LoadEntries(listsDir);
                Console.WriteLine("DOMAIN-SELECTOR SELF-TEST OK: " + testEntries.Count + " configurable domain lists found.");
                return testEntries.Count > 10 ? 0 : 1;
            }

            if (!Directory.Exists(listsDir))
            {
                PrintColor("[X] Папка 'lists' не найдена рядом с программой!", ConsoleColor.Red);
                WaitEnter();
                return 1;
            }

            List<DomainListEntry> entries = LoadEntries(listsDir);
            if (entries.Count == 0)
            {
                PrintColor("[X] В папке 'lists' не найдено списков доменов (list-*.txt).", ConsoleColor.Red);
                WaitEnter();
                return 1;
            }

            // Menu items: 0 = СОХРАНИТЬ СПИСОК, 1 = ОТМЕНА, 2..N+1 = entries
            int cursor = 2;
            int scrollOffset = 0;

            try { Console.CursorVisible = false; } catch { }
            try
            {
                while (true)
                {
                    int windowHeight = 30;
                    try { windowHeight = Console.WindowHeight; } catch { }
                    int maxListRows = Math.Max(8, windowHeight - 13);

                    int listIdx = cursor - 2;
                    if (listIdx >= 0)
                    {
                        if (listIdx < scrollOffset) scrollOffset = listIdx;
                        if (listIdx >= scrollOffset + maxListRows) scrollOffset = listIdx - maxListRows + 1;
                    }

                    int selectedCount = 0;
                    foreach (DomainListEntry e in entries) if (e.Selected) selectedCount++;

                    Console.Clear();
                    PrintColor("  ================================================================", ConsoleColor.Cyan);
                    PrintColor("    egoridxe Zapret 2.0 - НАСТРОЙКА СПИСКА ДОМЕНОВ", ConsoleColor.Cyan);
                    PrintColor("  ================================================================", ConsoleColor.Cyan);
                    Console.WriteLine("  Управление: ↑/↓ — навигация | ПРОБЕЛ — вкл/выкл | ENTER — выполнить");
                    Console.WriteLine("              A — выбрать все базовые | ESC — отмена");
                    Console.WriteLine(string.Format("  Выбрано списков: {0} из {1}   (результат -> lists\\list-ultimate.txt)", selectedCount, entries.Count));
                    PrintColor("  ----------------------------------------------------------------", ConsoleColor.DarkGray);

                    DrawActionLine(cursor == 0, "[ СОХРАНИТЬ СПИСОК ]", ConsoleColor.Green);
                    DrawActionLine(cursor == 1, "[ ОТМЕНА ]", ConsoleColor.Red);
                    PrintColor("  ----------------------------------------------------------------", ConsoleColor.DarkGray);

                    int end = Math.Min(entries.Count, scrollOffset + maxListRows);
                    for (int i = scrollOffset; i < end; i++)
                    {
                        DomainListEntry e = entries[i];
                        bool isCur = (cursor == i + 2);
                        string box = e.Selected ? "[x] " : "[ ] ";
                        string sizeStr = FormatSize(e.SizeBytes);
                        string line = string.Format("  {0}{1}{2} ({3})",
                            isCur ? "> " : "  ",
                            box,
                            e.FileName.PadRight(26),
                            sizeStr);

                        if (!string.IsNullOrEmpty(e.Description))
                        {
                            line = line + " - " + e.Description;
                        }
                        if (line.Length > 105) line = line.Substring(0, 102) + "...";

                        if (isCur)
                        {
                            ConsoleColor pb = Console.BackgroundColor;
                            ConsoleColor pf = Console.ForegroundColor;
                            Console.BackgroundColor = ConsoleColor.DarkCyan;
                            Console.ForegroundColor = ConsoleColor.White;
                            Console.WriteLine(line);
                            Console.BackgroundColor = pb;
                            Console.ForegroundColor = pf;
                        }
                        else
                        {
                            ConsoleColor fg = e.Selected ? ConsoleColor.Green : ConsoleColor.Gray;
                            PrintColor(line, fg);
                        }
                    }

                    if (entries.Count > maxListRows)
                    {
                        PrintColor(string.Format("  ... показано {0}-{1} из {2} (используйте ↑/↓)", scrollOffset + 1, end, entries.Count), ConsoleColor.DarkGray);
                    }

                    ConsoleKeyInfo key = Console.ReadKey(true);
                    int totalItems = entries.Count + 2;

                    if (key.Key == ConsoleKey.UpArrow)
                    {
                        cursor = (cursor > 0) ? cursor - 1 : totalItems - 1;
                    }
                    else if (key.Key == ConsoleKey.DownArrow)
                    {
                        cursor = (cursor < totalItems - 1) ? cursor + 1 : 0;
                    }
                    else if (key.Key == ConsoleKey.PageUp)
                    {
                        cursor = Math.Max(0, cursor - maxListRows);
                    }
                    else if (key.Key == ConsoleKey.PageDown)
                    {
                        cursor = Math.Min(totalItems - 1, cursor + maxListRows);
                    }
                    else if (key.Key == ConsoleKey.Spacebar)
                    {
                        if (cursor >= 2)
                        {
                            entries[cursor - 2].Selected = !entries[cursor - 2].Selected;
                        }
                    }
                    else if (key.Key == ConsoleKey.A)
                    {
                        foreach (DomainListEntry e in entries)
                        {
                            if (!e.FileName.Equals("list-community.txt", StringComparison.OrdinalIgnoreCase))
                            {
                                e.Selected = true;
                            }
                        }
                    }
                    else if (key.Key == ConsoleKey.Escape)
                    {
                        return 0;
                    }
                    else if (key.Key == ConsoleKey.Enter)
                    {
                        if (cursor == 1) return 0;
                        if (cursor == 0)
                        {
                            SaveAndMerge(listsDir, entries);
                            return 0;
                        }
                        if (cursor >= 2)
                        {
                            entries[cursor - 2].Selected = !entries[cursor - 2].Selected;
                        }
                    }
                }
            }
            finally
            {
                try { Console.CursorVisible = true; } catch { }
            }
        }

        private static void DrawActionLine(bool active, string label, ConsoleColor normalColor)
        {
            string line = (active ? "  > " : "    ") + label;
            if (active)
            {
                ConsoleColor pb = Console.BackgroundColor;
                ConsoleColor pf = Console.ForegroundColor;
                Console.BackgroundColor = ConsoleColor.DarkCyan;
                Console.ForegroundColor = ConsoleColor.White;
                Console.WriteLine(line.PadRight(40));
                Console.BackgroundColor = pb;
                Console.ForegroundColor = pf;
            }
            else
            {
                PrintColor(line, normalColor);
            }
        }

        private static List<DomainListEntry> LoadEntries(string listsDir)
        {
            HashSet<string> selectedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string selectedPath = Path.Combine(listsDir, "selected.txt");
            if (File.Exists(selectedPath))
            {
                foreach (string line in File.ReadAllLines(selectedPath, Encoding.UTF8))
                {
                    string t = line.Trim();
                    if (!string.IsNullOrEmpty(t)) selectedSet.Add(t);
                }
            }

            List<DomainListEntry> entries = new List<DomainListEntry>();
            foreach (string file in Directory.GetFiles(listsDir, "list-*.txt"))
            {
                string name = Path.GetFileName(file);
                if (SystemListFiles.Contains(name)) continue;

                FileInfo fi = new FileInfo(file);
                DomainListEntry e = new DomainListEntry();
                e.FileName = name;
                e.FullPath = file;
                e.SizeBytes = fi.Length;
                e.Selected = selectedSet.Contains(name);
                e.IsCatchAll = CatchAllListFiles.Contains(name);
                string hint;
                if (ListHints.TryGetValue(name, out hint)) e.Description = hint;
                else e.Description = "";
                entries.Add(e);
            }

            // Put list-general.txt, list-discord.txt, list-youtube.txt at the top, then alphabetical
            entries.Sort(delegate(DomainListEntry a, DomainListEntry b)
            {
                int pa = GetPriority(a.FileName);
                int pb = GetPriority(b.FileName);
                if (pa != pb) return pa.CompareTo(pb);
                return string.Compare(a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase);
            });

            return entries;
        }

        private static int GetPriority(string name)
        {
            string low = name.ToLowerInvariant();
            if (low == "list-general.txt") return 1;
            if (low == "list-discord.txt") return 2;
            if (low == "list-youtube.txt") return 3;
            if (low == "list-cloudflare.txt") return 4;
            if (low == "list-community.txt") return 99;
            return 50;
        }

        private static string NormalizeDomainLine(string rawLine)
        {
            if (string.IsNullOrEmpty(rawLine)) return null;
            string s = rawLine.Trim();
            if (s.Length == 0 || s[0] == '#') return null;

            int hashIdx = s.IndexOf('#');
            if (hashIdx >= 0) s = s.Substring(0, hashIdx).Trim();
            if (s.Length == 0) return null;

            string exactPrefix = "";
            if (s[0] == '^')
            {
                exactPrefix = "^";
                s = s.Substring(1).Trim();
            }

            while (s.StartsWith("*.")) s = s.Substring(2);
            s = s.TrimStart('.');

            int slashIdx = s.IndexOf('/');
            if (slashIdx >= 0) s = s.Substring(0, slashIdx);

            int colonIdx = s.IndexOf(':');
            if (colonIdx >= 0) s = s.Substring(0, colonIdx);

            s = s.Trim().ToLowerInvariant();
            if (s.Length == 0 || s.IndexOf(' ') >= 0 || s.IndexOf('*') >= 0) return null;
            return exactPrefix + s;
        }

        private static void SaveAndMerge(string listsDir, List<DomainListEntry> entries)
        {
            Console.Clear();
            PrintColor("  ================================================================", ConsoleColor.Cyan);
            PrintColor("    egoridxe Zapret 2.0 - Сохранение и объединение списков...", ConsoleColor.Cyan);
            PrintColor("  ================================================================", ConsoleColor.Cyan);
            Console.WriteLine();

            try
            {
                UTF8Encoding utf8NoBom = new UTF8Encoding(false);
                List<string> selectedNames = new List<string>();
                HashSet<string> seenDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<string> mergedDomains = new List<string>();
                HashSet<string> specificSelected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (DomainListEntry e in entries)
                {
                    if (!e.Selected) continue;
                    selectedNames.Add(e.FileName);
                    Console.WriteLine("  [+] Обработка: " + e.FileName);

                    using (StreamReader sr = new StreamReader(e.FullPath, Encoding.UTF8))
                    {
                        string rawLine;
                        while ((rawLine = sr.ReadLine()) != null)
                        {
                            string clean = NormalizeDomainLine(rawLine);
                            if (clean == null) continue;
                            if (seenDomains.Add(clean))
                            {
                                mergedDomains.Add(clean);
                            }
                            if (!e.IsCatchAll)
                            {
                                specificSelected.Add(clean.TrimStart('^'));
                            }
                        }
                    }
                }

                // Save selected.txt
                File.WriteAllLines(Path.Combine(listsDir, "selected.txt"), selectedNames.ToArray(), utf8NoBom);

                // Ensure non-empty list-ultimate.txt
                if (mergedDomains.Count == 0)
                {
                    mergedDomains.Add("domain.example.abc");
                }
                File.WriteAllLines(Path.Combine(listsDir, "list-ultimate.txt"), mergedDomains.ToArray(), utf8NoBom);

                // Smart-sync list-exclude.txt from list-exclude-base.txt
                string exBasePath = Path.Combine(listsDir, "list-exclude-base.txt");
                string exOutPath = Path.Combine(listsDir, "list-exclude.txt");
                List<string> autoUnexcluded = new List<string>();
                if (File.Exists(exBasePath))
                {
                    List<string> finalEx = new List<string>();
                    foreach (string rawLine in File.ReadAllLines(exBasePath, Encoding.UTF8))
                    {
                        string t = rawLine.Trim();
                        if (string.IsNullOrEmpty(t) || t.StartsWith("#")) continue;
                        if (specificSelected.Contains(t.TrimStart('^')))
                        {
                            autoUnexcluded.Add(t);
                        }
                        else
                        {
                            finalEx.Add(t);
                        }
                    }
                    File.WriteAllLines(exOutPath, finalEx.ToArray(), utf8NoBom);
                }

                Console.WriteLine();
                PrintColor(string.Format("  [OK] Успешно! Объединено списков: {0} | Уникальных доменов: {1}",
                    selectedNames.Count, mergedDomains.Count), ConsoleColor.Green);

                if (autoUnexcluded.Count > 0)
                {
                    PrintColor("  [i] Автоматически убраны из list-exclude.txt (т.к. вы их выбрали): "
                        + string.Join(", ", autoUnexcluded.ToArray()), ConsoleColor.Cyan);
                }

                // Check if zapret service is running
                bool svcRunning = false;
                try
                {
                    using (ServiceController sc = new ServiceController("zapret"))
                    {
                        svcRunning = (sc.Status == ServiceControllerStatus.Running);
                    }
                }
                catch { }

                Console.WriteLine();
                if (svcRunning)
                {
                    PrintColor("  [!] Обнаружена запущенная служба 'zapret'.", ConsoleColor.Yellow);
                    Console.Write("      Перезапустить службу сейчас, чтобы применить новый список? (Y/N): ");
                    string ans = (Console.ReadLine() ?? "").Trim();
                    if (ans.Equals("y", StringComparison.OrdinalIgnoreCase) || ans.Equals("д", StringComparison.OrdinalIgnoreCase))
                    {
                        RestartZapretService();
                    }
                }
                else
                {
                    Console.WriteLine("  [i] Перезапустите .bat пре-конфиг (или службу), чтобы применить новый список.");
                }
            }
            catch (Exception ex)
            {
                PrintColor("  [X] Ошибка при объединении файлов: " + ex.Message, ConsoleColor.Red);
            }

            Console.WriteLine();
            Console.Write("  Нажмите Enter для выхода...");
            Console.ReadLine();
        }

        private static void RestartZapretService()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = "/c net stop zapret & net start zapret";
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process p = Process.Start(psi);
                if (p != null) p.WaitForExit(15000);
                PrintColor("  [OK] Служба 'zapret' перезапущена!", ConsoleColor.Green);
            }
            catch (Exception ex)
            {
                PrintColor("  [!] Не удалось перезапустить службу: " + ex.Message, ConsoleColor.Yellow);
            }
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024 * 1024) return string.Format("{0:0.0} МБ", bytes / (1024.0 * 1024.0));
            if (bytes >= 1024) return string.Format("{0:0.0} КБ", bytes / 1024.0);
            return bytes + " Б";
        }

        private static void InitConsole()
        {
            try { SetConsoleOutputCP(65001); SetConsoleCP(65001); } catch { }
            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
                Console.InputEncoding = new UTF8Encoding(false);
                Console.Title = "egoridxe Zapret 2.0 - НАСТРОИТЬ список доменов";
            }
            catch { }
        }

        private static void PrintColor(string text, ConsoleColor color)
        {
            ConsoleColor prev = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine(text);
            Console.ForegroundColor = prev;
        }

        private static void WaitEnter()
        {
            Console.WriteLine();
            Console.Write("Нажмите Enter для выхода...");
            Console.ReadLine();
        }
    }
}
