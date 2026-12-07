using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace EgoridxeZapret
{
    internal class MenuItem
    {
        public string Label;
        public string Kind; // "remove", "blockcheck", "bat"
        public string FilePath;

        public MenuItem(string label, string kind, string filePath)
        {
            Label = label;
            Kind = kind;
            FilePath = filePath;
        }
    }

    internal class Program
    {
        static int Main(string[] args)
        {
            Zapret2Core.InitConsole("egoridxe Zapret 2.0 - Установить как службу в АВТОЗАПУСК");

            if (args != null && args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                string r = Zapret2Core.GetRootDir();
                List<string> c = Zapret2Core.GetPreConfigFiles(r);
                Console.WriteLine("SERVICE-INSTALLER SELF-TEST OK: " + c.Count + " configs ready.");
                return c.Count == 24 ? 0 : 1;
            }

            if (!Zapret2Core.IsAdministrator())
            {
                Console.WriteLine("Запрос прав администратора...");
                if (Zapret2Core.RelaunchAsAdmin(args))
                {
                    return 0;
                }
                PrintColor("[X] Для установки или удаления службы требуются права администратора!", ConsoleColor.Red);
                WaitEnter();
                return 1;
            }

            string rootDir = Zapret2Core.GetRootDir();

            while (true)
            {
                List<string> bats = Zapret2Core.GetPreConfigFiles(rootDir);
                List<MenuItem> items = new List<MenuItem>();
                items.Add(new MenuItem("УДАЛИТЬ СЛУЖБУ С АВТОЗАПУСКА", "remove", null));
                items.Add(new MenuItem("ЗАПУСТИТЬ BLOCKCHECK (АВТО-ПОДБОР ПАРАМЕТРОВ)", "blockcheck", null));

                foreach (string bat in bats)
                {
                    items.Add(new MenuItem(Path.GetFileName(bat), "bat", bat));
                }

                int selected = ShowInteractiveMenu(rootDir, items);
                if (selected < 0) return 0;

                MenuItem chosen = items[selected];
                Console.Clear();
                PrintBanner();

                if (chosen.Kind == "remove")
                {
                    PrintColor("=== Удаление существующей службы ===", ConsoleColor.Yellow);
                    Console.WriteLine();
                    bool removed = Zapret2Core.RemoveAllZapretServices(delegate(string msg)
                    {
                        Console.WriteLine("  " + msg);
                    });
                    Console.WriteLine();
                    if (removed)
                    {
                        PrintColor("[OK] Служба автозапуска и драйвер WinDivert успешно удалены.", ConsoleColor.Green);
                    }
                    else
                    {
                        PrintColor("[!] Не удалось полностью удалить службу. Попробуйте перезагрузить ПК.", ConsoleColor.Yellow);
                    }
                    WaitKey("Нажмите любую клавишу для возврата в меню...");
                }
                else if (chosen.Kind == "blockcheck")
                {
                    string bc = Path.Combine(rootDir, "blockcheck.cmd");
                    if (!File.Exists(bc))
                    {
                        PrintColor("[X] Файл blockcheck.cmd не найден!", ConsoleColor.Red);
                    }
                    else
                    {
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo();
                            psi.FileName = bc;
                            psi.WorkingDirectory = rootDir;
                            psi.UseShellExecute = true;
                            Process.Start(psi);
                            PrintColor("[OK] Blockcheck успешно запущен!", ConsoleColor.Green);
                        }
                        catch (Exception ex)
                        {
                            PrintColor("[X] Ошибка при запуске Blockcheck: " + ex.Message, ConsoleColor.Red);
                        }
                    }
                    WaitKey("Нажмите любую клавишу для возврата в меню...");
                }
                else if (chosen.Kind == "bat")
                {
                    PrintColor("=== Установка новой службы Zapret 2.0 (egoridxe) ===", ConsoleColor.Cyan);
                    Console.WriteLine("  Выбранный пре-конфиг: " + chosen.Label);
                    Console.WriteLine();

                    string err;
                    bool ok = Zapret2Core.InstallBatAsService(rootDir, chosen.FilePath, delegate(string msg)
                    {
                        Console.WriteLine("  " + msg);
                    }, out err);

                    Console.WriteLine();
                    if (ok)
                    {
                        PrintColor("[OK] Служба '" + Zapret2Core.DisplayName + "' успешно установлена и запущена!", ConsoleColor.Green);
                        Console.WriteLine("     Стратегия: " + Path.GetFileNameWithoutExtension(chosen.Label));
                        Console.WriteLine("     Обход будет автоматически запускаться при каждом старте Windows.");
                    }
                    else
                    {
                        PrintColor("[X] Ошибка установки службы: " + err, ConsoleColor.Red);
                    }
                    WaitKey("Нажмите любую клавишу для возврата в меню...");
                }
            }
        }

        private static int ShowInteractiveMenu(string rootDir, List<MenuItem> items)
        {
            int idx = 0;
            int scrollOffset = 0;

            try { Console.CursorVisible = false; } catch { }
            try
            {
                while (true)
                {
                    ServiceInfo svc = Zapret2Core.GetZapretServiceInfo();
                    GameFilterConfig gf = Zapret2Core.LoadGameFilter(rootDir);
                    YoutubeWSConfig yws = Zapret2Core.LoadYoutubeWS(rootDir);

                    int windowHeight = 30;
                    try { windowHeight = Console.WindowHeight; } catch { }
                    int maxVisible = Math.Max(8, windowHeight - 13);

                    if (idx < scrollOffset) scrollOffset = idx;
                    if (idx >= scrollOffset + maxVisible) scrollOffset = idx - maxVisible + 1;

                    Console.Clear();
                    PrintBanner();

                    Console.Write("  Служба:        ");
                    if (svc.Installed)
                    {
                        string strat = string.IsNullOrEmpty(svc.StrategyName) ? "" : (" (" + svc.StrategyName + ")");
                        PrintColor(svc.StatusText + strat, svc.Running ? ConsoleColor.Green : ConsoleColor.Yellow);
                    }
                    else
                    {
                        PrintColor("НЕ УСТАНОВЛЕНА", ConsoleColor.DarkGray);
                    }
                    Console.WriteLine("  Игровой режим: " + gf.StatusText + "   |   YouTube WS: " + yws.Mode);
                    Console.WriteLine("  Управление:    СТРЕЛКИ (↑/↓) — выбор | ENTER — применить | ESC — выход");
                    PrintColor("  ----------------------------------------------------------------", ConsoleColor.DarkGray);

                    int end = Math.Min(items.Count, scrollOffset + maxVisible);
                    for (int i = scrollOffset; i < end; i++)
                    {
                        MenuItem it = items[i];
                        bool isSel = (i == idx);

                        string prefix = isSel ? "  > " : "    ";
                        string tag = it.Kind == "remove" ? "[УДАЛИТЬ] "
                                   : (it.Kind == "blockcheck" ? "[БЛОКЧЕК] " : "[2.0]     ");

                        if (isSel)
                        {
                            ConsoleColor prevBg = Console.BackgroundColor;
                            ConsoleColor prevFg = Console.ForegroundColor;
                            Console.BackgroundColor = ConsoleColor.DarkCyan;
                            Console.ForegroundColor = ConsoleColor.White;
                            Console.WriteLine((prefix + tag + it.Label).PadRight(66));
                            Console.BackgroundColor = prevBg;
                            Console.ForegroundColor = prevFg;
                        }
                        else
                        {
                            ConsoleColor fg = it.Kind == "remove" ? ConsoleColor.Red
                                            : (it.Kind == "blockcheck" ? ConsoleColor.Yellow : ConsoleColor.Gray);
                            PrintColor(prefix + tag + it.Label, fg);
                        }
                    }

                    if (items.Count > maxVisible)
                    {
                        PrintColor(string.Format("  ... показано {0}-{1} из {2} (используйте ↑/↓)", scrollOffset + 1, end, items.Count), ConsoleColor.DarkGray);
                    }

                    ConsoleKeyInfo key = Console.ReadKey(true);
                    if (key.Key == ConsoleKey.UpArrow)
                    {
                        idx = (idx > 0) ? idx - 1 : items.Count - 1;
                    }
                    else if (key.Key == ConsoleKey.DownArrow)
                    {
                        idx = (idx < items.Count - 1) ? idx + 1 : 0;
                    }
                    else if (key.Key == ConsoleKey.PageUp)
                    {
                        idx = Math.Max(0, idx - maxVisible);
                    }
                    else if (key.Key == ConsoleKey.PageDown)
                    {
                        idx = Math.Min(items.Count - 1, idx + maxVisible);
                    }
                    else if (key.Key == ConsoleKey.Home)
                    {
                        idx = 0;
                    }
                    else if (key.Key == ConsoleKey.End)
                    {
                        idx = items.Count - 1;
                    }
                    else if (key.Key == ConsoleKey.Enter)
                    {
                        return idx;
                    }
                    else if (key.Key == ConsoleKey.Escape)
                    {
                        return -1;
                    }
                }
            }
            finally
            {
                try { Console.CursorVisible = true; } catch { }
            }
        }

        private static void PrintBanner()
        {
            PrintColor("  ================================================================", ConsoleColor.Cyan);
            PrintColor("    egoridxe Zapret 2.0 - Установка службы в АВТОЗАПУСК", ConsoleColor.Cyan);
            PrintColor("  ================================================================", ConsoleColor.Cyan);
            Console.WriteLine("  Автор сборки: egoridxe  |  Ядро: Zapret 2.0 (winws2.exe)");
            Console.WriteLine();
        }

        private static void PrintColor(string text, ConsoleColor color)
        {
            ConsoleColor prev = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine(text);
            Console.ForegroundColor = prev;
        }

        private static void WaitKey(string msg)
        {
            Console.WriteLine();
            Console.Write(msg);
            Console.ReadKey(true);
        }

        private static void WaitEnter()
        {
            Console.WriteLine();
            Console.Write("Нажмите Enter для выхода...");
            Console.ReadLine();
        }
    }
}
