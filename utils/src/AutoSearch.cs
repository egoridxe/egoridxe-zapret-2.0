using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace EgoridxeZapret
{
    internal class TargetEndpoint
    {
        public string Label;
        public string Url;

        public TargetEndpoint(string label, string url)
        {
            Label = label;
            Url = url;
        }
    }

    internal class ConfigTestResult
    {
        public string FilePath;
        public string FileName;
        public int PassedChecks;
        public int TotalChecks;
        public double AvgMs;
        public string Detail;
        public bool FailedToStart;
    }

    internal class Program
    {
        private static volatile bool _cancelled = false;

        static int Main(string[] args)
        {
            Zapret2Core.InitConsole("egoridxe Zapret 2.0 - АВТО-ПОИСК пре-конфига");

            // Check for hidden --self-test flag for automated verification without elevation
            if (args != null && args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                return RunSelfTest();
            }

            if (!Zapret2Core.IsAdministrator())
            {
                Console.WriteLine("Запрос прав администратора...");
                if (Zapret2Core.RelaunchAsAdmin(args))
                {
                    return 0;
                }
                PrintColor("[X] Для работы авто-поиска требуются права администратора!", ConsoleColor.Red);
                WaitEnter();
                return 1;
            }

            Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                _cancelled = true;
                Console.WriteLine();
                PrintColor("[!] Тестирование прервано пользователем. Завершаем текущую проверку...", ConsoleColor.Yellow);
            };

            string rootDir = Zapret2Core.GetRootDir();
            List<string> configs = Zapret2Core.GetPreConfigFiles(rootDir);

            PrintHeader();

            if (configs.Count == 0)
            {
                PrintColor("[X] Пре-конфиги не найдены в папке 'pre-configs'!", ConsoleColor.Red);
                Console.WriteLine("Убедитесь, что:");
                Console.WriteLine("  1. Архив полностью распакован");
                Console.WriteLine("  2. Папка 'pre-configs' находится рядом с программой и содержит .bat файлы");
                WaitEnter();
                return 1;
            }

            string winws2Path = Path.Combine(Path.Combine(rootDir, "bin"), "winws2.exe");
            if (!File.Exists(winws2Path))
            {
                PrintColor("[X] Файл bin\\winws2.exe не найден! Проверьте, не удалил ли его антивирус.", ConsoleColor.Red);
                WaitEnter();
                return 1;
            }

            Console.WriteLine(string.Format("[i] Найдено пре-конфигов Zapret 2.0: {0}", configs.Count));

            // Check if service is running and offer to stop temporarily
            ServiceInfo svc = Zapret2Core.GetZapretServiceInfo();
            bool stoppedService = false;
            if (svc.Running || Zapret2Core.ServiceExists("discordfix_zapret"))
            {
                Console.WriteLine();
                PrintColor("[!] Обнаружена запущенная служба автозапуска (" + (string.IsNullOrEmpty(svc.StrategyName) ? "zapret" : svc.StrategyName) + ").", ConsoleColor.Yellow);
                Console.WriteLine("    Для точного подбора службу нужно временно остановить.");
                Console.Write("    Остановить службу на время теста? (Y/N, по умолчанию Y): ");
                string ans = (Console.ReadLine() ?? "").Trim();
                if (string.IsNullOrEmpty(ans) || ans.Equals("y", StringComparison.OrdinalIgnoreCase) || ans.Equals("д", StringComparison.OrdinalIgnoreCase))
                {
                    string o, e;
                    Zapret2Core.RunHiddenProcess("sc.exe", "stop zapret", out o, out e, 10000);
                    Zapret2Core.RunHiddenProcess("sc.exe", "stop discordfix_zapret", out o, out e, 5000);
                    Zapret2Core.KillWinwsProcesses();
                    Thread.Sleep(500);
                    stoppedService = true;
                    PrintColor("[OK] Служба временно остановлена.", ConsoleColor.Green);
                }
                else
                {
                    PrintColor("[!] Авто-поиск невозможен, пока активна служба автозапуска. Остановите её и запустите снова.", ConsoleColor.Red);
                    WaitEnter();
                    return 0;
                }
            }

            Zapret2Core.EnsureUserLists(rootDir);

            // Domain selection menu
            string targetDisplayName;
            List<TargetEndpoint> endpoints = SelectTargets(out targetDisplayName);
            if (endpoints == null || endpoints.Count == 0)
            {
                return 0;
            }

            string curlPath = FindCurlPath(rootDir);
            Console.WriteLine();
            PrintColor(string.Format("[i] Целевая проверка: {0}", targetDisplayName), ConsoleColor.Cyan);
            Console.WriteLine(string.Format("[i] Метод проверки: {0}", string.IsNullOrEmpty(curlPath) ? ".NET HTTPS (TLS 1.2/1.3)" : "curl.exe (" + Path.GetFileName(curlPath) + ")"));

            // Ensure clean state before baseline check
            Zapret2Core.KillWinwsProcesses();
            Thread.Sleep(300);

            Console.WriteLine();
            Console.Write("  [~] Проверка соединения без обхода... ");
            int basePassed;
            double baseAvg;
            string baseDetail;
            TestEndpointsOnce(curlPath, endpoints, out basePassed, out baseAvg, out baseDetail);
            if (basePassed == endpoints.Count)
            {
                PrintColor(string.Format("ДОСТУПНО ({0}/{1}, {2:0} мс)", basePassed, endpoints.Count, baseAvg), ConsoleColor.Yellow);
                Console.WriteLine("  [i] Выбранный домен уже отвечает без обхода (возможно, режется только видео/голос).");
                Console.Write("  Продолжить тестирование пре-конфигов всё равно? (Y/N, по умолчанию Y): ");
                string cont = (Console.ReadLine() ?? "").Trim();
                if (cont.Equals("n", StringComparison.OrdinalIgnoreCase) || cont.Equals("н", StringComparison.OrdinalIgnoreCase))
                {
                    if (stoppedService) RestartPreviousService();
                    return 0;
                }
            }
            else
            {
                PrintColor(string.Format("ЗАБЛОКИРОВАНО ({0}/{1})", basePassed, endpoints.Count), ConsoleColor.Red);
            }

            Console.WriteLine();
            PrintColor("======================================================", ConsoleColor.Cyan);
            PrintColor("           ТЕСТИРОВАНИЕ ПРЕ-КОНФИГОВ (2.0)", ConsoleColor.Cyan);
            PrintColor("       Нажмите Ctrl+C для досрочной остановки", ConsoleColor.DarkGray);
            PrintColor("======================================================", ConsoleColor.Cyan);
            Console.WriteLine();

            List<ConfigTestResult> allResults = new List<ConfigTestResult>();
            List<ConfigTestResult> workingResults = new List<ConfigTestResult>();

            for (int i = 0; i < configs.Count; i++)
            {
                if (_cancelled) break;

                string batPath = configs[i];
                string batName = Path.GetFileName(batPath);

                Console.Write(string.Format("[{0,2}/{1}] {2} ", i + 1, configs.Count, batName.PadRight(36)));

                Zapret2Core.KillWinwsProcesses();
                Thread.Sleep(250);

                Process launcher = StartBatConfig(rootDir, batPath);
                if (launcher == null || !WaitForWinws2(5000))
                {
                    PrintColor("[ОШИБКА] winws2.exe не запустился", ConsoleColor.Red);
                    ConfigTestResult failRes = new ConfigTestResult();
                    failRes.FilePath = batPath;
                    failRes.FileName = batName;
                    failRes.FailedToStart = true;
                    failRes.Detail = "winws2.exe не запустился";
                    allResults.Add(failRes);
                    CleanupAfterTest(launcher);
                    continue;
                }

                // Wait for WinDivert & Lua init
                Thread.Sleep(700);

                // Round 1 test
                int pass1;
                double avg1;
                string detail1;
                TestEndpointsOnce(curlPath, endpoints, out pass1, out avg1, out detail1);

                ConfigTestResult res = new ConfigTestResult();
                res.FilePath = batPath;
                res.FileName = batName;

                if (pass1 == 0)
                {
                    res.PassedChecks = 0;
                    res.TotalChecks = endpoints.Count;
                    res.AvgMs = 0;
                    res.Detail = detail1;
                    PrintColor("[ПРОВАЛ] " + detail1, ConsoleColor.Red);
                }
                else
                {
                    // Stability verification round (run 2nd pass to filter flukes and measure latency!)
                    int totalPassed = pass1;
                    int totalChecks = endpoints.Count;
                    double sumMs = avg1 * pass1;

                    if (!_cancelled)
                    {
                        int pass2;
                        double avg2;
                        string detail2;
                        TestEndpointsOnce(curlPath, endpoints, out pass2, out avg2, out detail2);
                        totalPassed += pass2;
                        totalChecks += endpoints.Count;
                        sumMs += avg2 * pass2;
                    }

                    res.PassedChecks = totalPassed;
                    res.TotalChecks = totalChecks;
                    res.AvgMs = totalPassed > 0 ? (sumMs / totalPassed) : 0;
                    res.Detail = string.Format("{0}/{1}, {2:0} мс", totalPassed, totalChecks, res.AvgMs);

                    if (totalPassed == totalChecks)
                    {
                        PrintColor(string.Format("[УСПЕХ]  {0}/{1} OK  ({2:0} мс)", totalPassed, totalChecks, res.AvgMs), ConsoleColor.Green);
                        workingResults.Add(res);
                    }
                    else
                    {
                        PrintColor(string.Format("[ЧАСТИЧ] {0}/{1} OK  ({2:0} мс)", totalPassed, totalChecks, res.AvgMs), ConsoleColor.Yellow);
                        if (totalPassed * 2 >= totalChecks)
                        {
                            workingResults.Add(res);
                        }
                    }
                }

                allResults.Add(res);
                CleanupAfterTest(launcher);
            }

            Zapret2Core.KillWinwsProcesses();

            // Sort working results by pass ratio DESC, then average latency ASC
            workingResults.Sort(delegate(ConfigTestResult a, ConfigTestResult b)
            {
                double ra = a.TotalChecks > 0 ? (double)a.PassedChecks / a.TotalChecks : 0;
                double rb = b.TotalChecks > 0 ? (double)b.PassedChecks / b.TotalChecks : 0;
                int cmp = rb.CompareTo(ra);
                if (cmp != 0) return cmp;
                return a.AvgMs.CompareTo(b.AvgMs);
            });

            Console.WriteLine();
            PrintColor("======================================================", ConsoleColor.Cyan);
            PrintColor("                 ИТОГИ АВТО-ПОИСКА", ConsoleColor.Cyan);
            PrintColor("======================================================", ConsoleColor.Cyan);
            Console.WriteLine(string.Format("  Протестировано:   {0} из {1}", allResults.Count, configs.Count));
            Console.WriteLine(string.Format("  Рабочих конфигов: {0}", workingResults.Count));
            Console.WriteLine();

            string reportPath = SaveReport(rootDir, targetDisplayName, allResults, workingResults);
            if (!string.IsNullOrEmpty(reportPath))
            {
                PrintColor("  [i] Отчёт сохранён: " + reportPath, ConsoleColor.DarkGray);
                Console.WriteLine();
            }

            if (workingResults.Count == 0)
            {
                PrintColor("[:(] К сожалению, ни один пре-конфиг не обошёл блокировку для " + targetDisplayName + ".", ConsoleColor.Red);
                Console.WriteLine();
                Console.WriteLine("  Что можно попробовать:");
                Console.WriteLine("    1. Включите DoH / публичный DNS (1.1.1.1 или 8.8.8.8) в браузере и системе");
                Console.WriteLine("    2. Переключите IPSet Filter в service.bat (пункт 5 -> 'any' или 'loaded')");
                Console.WriteLine("    3. Запустите blockcheck.cmd для подбора параметров под вашего провайдера");
                Console.WriteLine("    4. Запустите диагностику в service.bat (пункт 12)");
                if (stoppedService) RestartPreviousService();
                WaitEnter();
                return 0;
            }

            PrintColor("[+] РАБОЧИЕ ПРЕ-КОНФИГИ (отсортированы по стабильности и скорости):", ConsoleColor.Green);
            Console.WriteLine();
            int showCount = Math.Min(workingResults.Count, 15);
            for (int i = 0; i < showCount; i++)
            {
                ConfigTestResult w = workingResults[i];
                ConsoleColor col = (w.PassedChecks == w.TotalChecks) ? ConsoleColor.Green : ConsoleColor.Yellow;
                PrintColor(string.Format("  {0,2}. {1}  [{2}/{3} OK | {4:0} мс]",
                    i + 1, w.FileName.PadRight(36), w.PassedChecks, w.TotalChecks, w.AvgMs), col);
            }

            ConfigTestResult best = workingResults[0];
            Console.WriteLine();
            PrintColor("  Лучший найденный пре-конфиг: " + best.FileName, ConsoleColor.Cyan);
            Console.WriteLine();
            Console.WriteLine("  Что сделать с найденным пре-конфигом?");
            Console.WriteLine("    1. Установить '" + best.FileName + "' в АВТОЗАПУСК (как службу Windows)");
            Console.WriteLine("    2. Просто запустить '" + best.FileName + "' сейчас (в свёрнутом окне)");
            Console.WriteLine("    3. Выбрать другой рабочий пре-конфиг из списка выше и установить в службу");
            Console.WriteLine("    0. Выход");
            Console.WriteLine();
            Console.Write("  Ваш выбор (0-3): ");
            string action = (Console.ReadLine() ?? "").Trim();

            if (action == "1")
            {
                InstallWinnerService(rootDir, best);
            }
            else if (action == "2")
            {
                LaunchBatForUser(rootDir, best.FilePath);
                PrintColor("  [OK] Пре-конфиг '" + best.FileName + "' запущен в фоновом окне!", ConsoleColor.Green);
            }
            else if (action == "3")
            {
                Console.Write(string.Format("  Введите номер конфига (1-{0}): ", showCount));
                int idx;
                if (int.TryParse((Console.ReadLine() ?? "").Trim(), out idx) && idx >= 1 && idx <= showCount)
                {
                    InstallWinnerService(rootDir, workingResults[idx - 1]);
                }
                else
                {
                    PrintColor("  [!] Неверный номер.", ConsoleColor.Yellow);
                }
            }
            else
            {
                if (stoppedService) RestartPreviousService();
            }

            WaitEnter();
            return 0;
        }

        private static void InstallWinnerService(string rootDir, ConfigTestResult chosen)
        {
            Console.WriteLine();
            string err;
            bool ok = Zapret2Core.InstallBatAsService(rootDir, chosen.FilePath, delegate(string msg)
            {
                Console.WriteLine("  " + msg);
            }, out err);

            if (ok)
            {
                PrintColor("  [OK] Пре-конфиг '" + chosen.FileName + "' установлен в автозапуск и уже работает!", ConsoleColor.Green);
            }
            else
            {
                PrintColor("  [X] Не удалось установить службу: " + err, ConsoleColor.Red);
            }
        }

        private static void RestartPreviousService()
        {
            string o, e;
            Zapret2Core.RunHiddenProcess("sc.exe", "start zapret", out o, out e, 10000);
        }

        private static void PrintHeader()
        {
            Console.Clear();
            PrintColor("======================================================", ConsoleColor.Cyan);
            PrintColor("     egoridxe Zapret 2.0 - АВТО-ПОИСК пре-конфига", ConsoleColor.Cyan);
            PrintColor("======================================================", ConsoleColor.Cyan);
            Console.WriteLine();
        }

        private static List<TargetEndpoint> SelectTargets(out string displayName)
        {
            displayName = "";
            while (true)
            {
                Console.WriteLine();
                Console.WriteLine("Выберите домен / сервис для проверки:");
                Console.WriteLine("  1. discord.com");
                Console.WriteLine("  2. youtube.com");
                Console.WriteLine("  3. Discord + YouTube (комплексная проверка) [Рекомендуется]");
                Console.WriteLine("  4. spotify.com");
                Console.WriteLine("  5. speedtest.net");
                Console.WriteLine("  6. Ввести свой домен");
                Console.WriteLine("  0. Выход");
                Console.WriteLine();
                Console.Write("Введите номер (0-6): ");

                string input = (Console.ReadLine() ?? "").Trim();
                if (input == "0") return null;

                List<TargetEndpoint> list = new List<TargetEndpoint>();
                if (input == "1")
                {
                    displayName = "discord.com";
                    list.Add(new TargetEndpoint("Discord", "https://discord.com"));
                    list.Add(new TargetEndpoint("Discord Gateway", "https://gateway.discord.gg"));
                    return list;
                }
                if (input == "2")
                {
                    displayName = "youtube.com";
                    list.Add(new TargetEndpoint("YouTube", "https://www.youtube.com"));
                    list.Add(new TargetEndpoint("GoogleVideo", "https://redirector.googlevideo.com"));
                    return list;
                }
                if (input == "3")
                {
                    displayName = "Discord + YouTube";
                    list.Add(new TargetEndpoint("Discord", "https://discord.com"));
                    list.Add(new TargetEndpoint("Discord Gateway", "https://gateway.discord.gg"));
                    list.Add(new TargetEndpoint("YouTube", "https://www.youtube.com"));
                    list.Add(new TargetEndpoint("GoogleVideo", "https://redirector.googlevideo.com"));
                    return list;
                }
                if (input == "4")
                {
                    displayName = "spotify.com";
                    list.Add(new TargetEndpoint("Spotify", "https://open.spotify.com"));
                    return list;
                }
                if (input == "5")
                {
                    displayName = "speedtest.net";
                    list.Add(new TargetEndpoint("Speedtest", "https://www.speedtest.net"));
                    return list;
                }
                if (input == "6")
                {
                    Console.Write("Введите домен (например, instagram.com или x.com): ");
                    string domain = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();
                    domain = Regex.Replace(domain, @"^https?://", "");
                    int slash = domain.IndexOf('/');
                    if (slash >= 0) domain = domain.Substring(0, slash);

                    if (!Regex.IsMatch(domain, @"^[a-z0-9]([a-z0-9-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+$"))
                    {
                        PrintColor("Неверный формат домена. Используйте формат domain.com", ConsoleColor.Yellow);
                        continue;
                    }
                    displayName = domain;
                    list.Add(new TargetEndpoint(domain, "https://" + domain));
                    return list;
                }

                PrintColor("Неверный выбор. Пожалуйста, выберите число от 0 до 6.", ConsoleColor.Yellow);
            }
        }

        private static string FindCurlPath(string rootDir)
        {
            string sysCurl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "curl.exe");
            if (File.Exists(sysCurl)) return sysCurl;

            string cygCurl = Path.Combine(rootDir, @"bin\cygwin\usr\local\bin\curl.exe");
            if (File.Exists(cygCurl)) return cygCurl;

            return null;
        }

        private static void TestEndpointsOnce(string curlPath, List<TargetEndpoint> endpoints, out int passed, out double avgMs, out string detail)
        {
            passed = 0;
            double totalMs = 0;
            string lastErr = "";

            foreach (TargetEndpoint ep in endpoints)
            {
                if (_cancelled) break;
                double ms;
                string err;
                bool ok = !string.IsNullOrEmpty(curlPath)
                    ? TestUrlWithCurl(curlPath, ep.Url, out ms, out err)
                    : TestUrlWithDotNet(ep.Url, out ms, out err);

                if (ok)
                {
                    passed++;
                    totalMs += ms;
                }
                else
                {
                    lastErr = err;
                }
            }

            avgMs = passed > 0 ? (totalMs / passed) : 0;
            detail = passed == endpoints.Count ? "OK" : (string.IsNullOrEmpty(lastErr) ? "Таймаут / DPI сброс" : lastErr);
        }

        private static bool TestUrlWithCurl(string curlPath, string url, out double ms, out string error)
        {
            ms = 0;
            error = "";
            string args = "-q --noproxy \"*\" -I -s --show-error -m 4 --connect-timeout 3 -o NUL -w \"%{http_code} %{time_total}\" "
                + "-A \"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36\" \"" + url + "\"";

            Stopwatch sw = Stopwatch.StartNew();
            string stdout, stderr;
            int exitCode = Zapret2Core.RunHiddenProcess(curlPath, args, out stdout, out stderr, 6000);
            sw.Stop();

            string errLow = (stderr ?? "").ToLowerInvariant();
            if (exitCode == 6 || errLow.Contains("could not resolve host"))
            {
                error = "DNS ошибка";
                return false;
            }
            if (exitCode == 35 || exitCode == 51 || exitCode == 60 || errLow.Contains("certificate") || errLow.Contains("ssl"))
            {
                error = "SSL/TLS сброс";
                return false;
            }
            if (exitCode == 28 || exitCode == -1)
            {
                error = "Таймаут";
                return false;
            }
            if (exitCode != 0)
            {
                error = "Сброс соединения (" + exitCode + ")";
                return false;
            }

            string outTrim = (stdout ?? "").Trim();
            string[] parts = outTrim.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int httpCode = 0;
            if (parts.Length >= 1) int.TryParse(parts[0], out httpCode);
            double sec = 0;
            if (parts.Length >= 2)
            {
                double.TryParse(parts[1].Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out sec);
            }

            ms = sec > 0 ? sec * 1000.0 : sw.ElapsedMilliseconds;
            if (httpCode >= 100 && httpCode < 600)
            {
                return true;
            }
            error = "Пустой ответ";
            return false;
        }

        private static bool TestUrlWithDotNet(string url, out double ms, out string error)
        {
            ms = 0;
            error = "";
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288;
            }
            catch
            {
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
            }

            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "HEAD";
                req.Proxy = null;
                req.KeepAlive = false;
                req.ConnectionGroupName = Guid.NewGuid().ToString("N");
                req.Timeout = 4000;
                req.ReadWriteTimeout = 4000;
                req.AllowAutoRedirect = false;
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/126.0.0.0 Safari/537.36";

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    sw.Stop();
                    ms = sw.ElapsedMilliseconds;
                    return ((int)resp.StatusCode >= 100 && (int)resp.StatusCode < 600);
                }
            }
            catch (WebException wex)
            {
                sw.Stop();
                if (wex.Response != null)
                {
                    wex.Response.Close();
                    ms = sw.ElapsedMilliseconds;
                    return true;
                }
                error = wex.Status == WebExceptionStatus.Timeout ? "Таймаут" : "Сброс DPI";
                return false;
            }
            catch
            {
                error = "Ошибка сети";
                return false;
            }
        }

        private static Process StartBatConfig(string rootDir, string batPath)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = "/c \"\"" + batPath + "\"\"";
                psi.WorkingDirectory = rootDir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.EnvironmentVariables["NO_UPDATE_CHECK"] = "1";
                return Process.Start(psi);
            }
            catch
            {
                return null;
            }
        }

        private static void LaunchBatForUser(string rootDir, string batPath)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = "cmd.exe";
            psi.Arguments = "/c \"\"" + batPath + "\"\"";
            psi.WorkingDirectory = rootDir;
            psi.UseShellExecute = true;
            psi.WindowStyle = ProcessWindowStyle.Minimized;
            Process.Start(psi);
        }

        private static bool WaitForWinws2(int timeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (_cancelled) return false;
                if (Process.GetProcessesByName("winws2").Length > 0)
                {
                    return true;
                }
                Thread.Sleep(150);
            }
            return false;
        }

        private static void CleanupAfterTest(Process launcher)
        {
            Zapret2Core.KillWinwsProcesses();
            if (launcher != null)
            {
                try
                {
                    if (!launcher.HasExited) launcher.Kill();
                }
                catch { }
                finally
                {
                    launcher.Dispose();
                }
            }
        }

        private static string SaveReport(string rootDir, string target, List<ConfigTestResult> all, List<ConfigTestResult> working)
        {
            try
            {
                string dir = Path.Combine(Path.Combine(rootDir, "utils"), "test results");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "autosearch_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".txt");
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("=== egoridxe Zapret 2.0 Auto-Search Report ===");
                sb.AppendLine("Date   : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("Target : " + target);
                sb.AppendLine("Tested : " + all.Count);
                sb.AppendLine("Working: " + working.Count);
                sb.AppendLine();
                sb.AppendLine("--- WORKING CONFIGS (SORTED) ---");
                for (int i = 0; i < working.Count; i++)
                {
                    ConfigTestResult w = working[i];
                    sb.AppendLine(string.Format("{0,2}. {1}  [{2}/{3} OK, {4:0} ms]", i + 1, w.FileName, w.PassedChecks, w.TotalChecks, w.AvgMs));
                }
                sb.AppendLine();
                sb.AppendLine("--- ALL RESULTS ---");
                foreach (ConfigTestResult r in all)
                {
                    sb.AppendLine(string.Format("  {0} : {1}", r.FileName.PadRight(36), r.Detail));
                }
                File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
                return file;
            }
            catch
            {
                return null;
            }
        }

        private static int RunSelfTest()
        {
            string rootDir = Zapret2Core.GetRootDir();
            List<string> configs = Zapret2Core.GetPreConfigFiles(rootDir);
            Console.WriteLine("SELF-TEST: Found " + configs.Count + " pre-configs.");
            if (configs.Count != 24)
            {
                Console.WriteLine("SELF-TEST FAIL: Expected 24 pre-configs.");
                return 2;
            }
            foreach (string c in configs)
            {
                string args = Zapret2Core.BuildWinws2ServiceArgs(rootDir, c);
                if (!args.StartsWith("--chdir ") || !args.Contains("blobs.lua") || !args.Contains("list-ultimate.txt") || args.Contains("%BIN%") || args.Contains("%LISTS%") || args.Contains("%LUA%") || args.Contains("%GameFilter"))
                {
                    Console.WriteLine("SELF-TEST FAIL on " + Path.GetFileName(c) + ": " + args);
                    return 3;
                }
            }
            Console.WriteLine("SELF-TEST OK: All 24 Zapret 2.0 pre-configs parsed cleanly!");
            return 0;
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
