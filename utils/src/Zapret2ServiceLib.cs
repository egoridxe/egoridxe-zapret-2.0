using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace EgoridxeZapret
{
    public class GameFilterConfig
    {
        public string Mode = "disabled";
        public string TcpRange = "1024-65535";
        public string UdpRange = "1024-65535";
        public string StatusText = "ВЫКЛЮЧЕН";
        public string GameFilter = "12";
        public string GameFilterTCP = "12";
        public string GameFilterUDP = "12";
    }

    public class YoutubeWSConfig
    {
        public string Mode = "ws-disorder";
        public string Options = "";
        public string Profile = "";
    }

    public class ServiceInfo
    {
        public bool Installed;
        public bool Running;
        public string StatusText;
        public string StrategyName;
    }

    public static class Zapret2Core
    {
        public const string ServiceName = "zapret";
        public const string DisplayName = "egoridxe zapret";
        public const string ServiceDescription = "egoridxe Zapret 2.0 DPI bypass service";
        public static readonly string[] LegacyServices = new string[] { "discordfix_zapret", "egoridxe_zapret" };

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleOutputCP(uint wCodePageID);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleCP(uint wCodePageID);

        public static void InitConsole(string title)
        {
            try
            {
                SetConsoleOutputCP(65001);
                SetConsoleCP(65001);
            }
            catch { }
            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
                Console.InputEncoding = new UTF8Encoding(false);
            }
            catch { }
            try
            {
                Console.Title = title;
            }
            catch { }
        }

        public static string GetRootDir()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(dir))
            {
                dir = dir.TrimEnd('\\', '/');
            }
            return dir;
        }

        public static bool IsAdministrator()
        {
            try
            {
                WindowsIdentity id = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(id);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public static bool RelaunchAsAdmin(string[] args)
        {
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                List<string> argList = new List<string>();
                argList.Add("--elevated");
                if (args != null)
                {
                    foreach (string a in args)
                    {
                        if (!string.Equals(a, "--elevated", StringComparison.OrdinalIgnoreCase))
                        {
                            argList.Add(QuoteArg(a));
                        }
                    }
                }
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exePath;
                psi.Arguments = string.Join(" ", argList.ToArray());
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WorkingDirectory = GetRootDir();
                Process.Start(psi);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string QuoteArg(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "\"\"";
            if (arg.IndexOf(' ') >= 0 || arg.IndexOf('"') >= 0)
            {
                return "\"" + arg.Replace("\"", "\\\"") + "\"";
            }
            return arg;
        }

        public static string NaturalSortKey(string input)
        {
            return Regex.Replace(input, @"\d+", delegate(Match m) { return m.Value.PadLeft(8, '0'); });
        }

        public static List<string> GetPreConfigFiles(string rootDir)
        {
            string preDir = Path.Combine(rootDir, "pre-configs");
            List<string> result = new List<string>();
            if (!Directory.Exists(preDir)) return result;

            string[] files = Directory.GetFiles(preDir, "*.bat");
            foreach (string f in files)
            {
                string name = Path.GetFileName(f);
                if (name.StartsWith("service", StringComparison.OrdinalIgnoreCase)) continue;
                result.Add(f);
            }
            result.Sort(delegate(string a, string b)
            {
                return string.Compare(
                    NaturalSortKey(Path.GetFileName(a)),
                    NaturalSortKey(Path.GetFileName(b)),
                    StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        public static void EnsureUserLists(string rootDir)
        {
            string listsDir = Path.Combine(rootDir, "lists");
            if (!Directory.Exists(listsDir)) Directory.CreateDirectory(listsDir);
            UTF8Encoding utf8NoBom = new UTF8Encoding(false);

            string ipsetExUser = Path.Combine(listsDir, "ipset-exclude-user.txt");
            if (!File.Exists(ipsetExUser))
            {
                File.WriteAllText(ipsetExUser, "203.0.113.113/32\r\n", utf8NoBom);
            }

            string listGenUser = Path.Combine(listsDir, "list-general-user.txt");
            if (!File.Exists(listGenUser))
            {
                File.WriteAllText(listGenUser, "# Never leave this file empty\r\ndomain.example.abc\r\n", utf8NoBom);
            }

            string listExUser = Path.Combine(listsDir, "list-exclude-user.txt");
            if (!File.Exists(listExUser))
            {
                File.WriteAllText(listExUser, "domain.example.abc\r\n", utf8NoBom);
            }

            string listUltimate = Path.Combine(listsDir, "list-ultimate.txt");
            if (!File.Exists(listUltimate))
            {
                string listGeneral = Path.Combine(listsDir, "list-general.txt");
                if (File.Exists(listGeneral))
                {
                    File.Copy(listGeneral, listUltimate, true);
                }
                else
                {
                    File.WriteAllText(listUltimate, "domain.example.abc\r\n", utf8NoBom);
                }
            }
        }

        private static bool IsValidPortRangeList(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string cleaned = raw.Replace(" ", "");
            string[] parts = cleaned.Split(',');
            foreach (string p in parts)
            {
                Match m = Regex.Match(p, @"^([1-9][0-9]{0,4})(?:-([1-9][0-9]{0,4}))?$");
                if (!m.Success) return false;
                int a = int.Parse(m.Groups[1].Value);
                int b = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : a;
                if (a < 1 || a > 65535 || b < 1 || b > 65535 || a > b) return false;
            }
            return true;
        }

        public static GameFilterConfig LoadGameFilter(string rootDir)
        {
            GameFilterConfig cfg = new GameFilterConfig();
            string flagFile = Path.Combine(Path.Combine(rootDir, "utils"), "game_filter.enabled");
            if (!File.Exists(flagFile)) return cfg;

            string tcpCandidate = null;
            string udpCandidate = null;
            foreach (string rawLine in File.ReadAllLines(flagFile, Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line)) continue;
                int eq = line.IndexOf('=');
                string key = eq >= 0 ? line.Substring(0, eq).Trim().ToLowerInvariant() : line.ToLowerInvariant();
                string val = eq >= 0 ? line.Substring(eq + 1).Trim() : "";

                if (key == "mode") cfg.Mode = val.ToLowerInvariant();
                else if (key == "all") cfg.Mode = "all";
                else if (key == "tcp")
                {
                    if (string.IsNullOrEmpty(val)) cfg.Mode = "tcp";
                    else tcpCandidate = val.Replace(" ", "");
                }
                else if (key == "udp")
                {
                    if (string.IsNullOrEmpty(val)) cfg.Mode = "udp";
                    else udpCandidate = val.Replace(" ", "");
                }
            }

            if (IsValidPortRangeList(tcpCandidate)) cfg.TcpRange = tcpCandidate;
            if (IsValidPortRangeList(udpCandidate)) cfg.UdpRange = udpCandidate;

            if (cfg.Mode == "all")
            {
                cfg.StatusText = "ВКЛЮЧЕН (TCP и UDP)";
                cfg.GameFilter = cfg.TcpRange;
                cfg.GameFilterTCP = cfg.TcpRange;
                cfg.GameFilterUDP = cfg.UdpRange;
            }
            else if (cfg.Mode == "tcp")
            {
                cfg.StatusText = "ВКЛЮЧЕН (только TCP)";
                cfg.GameFilter = cfg.TcpRange;
                cfg.GameFilterTCP = cfg.TcpRange;
                cfg.GameFilterUDP = "12";
            }
            else if (cfg.Mode == "udp")
            {
                cfg.StatusText = "ВКЛЮЧЕН (только UDP)";
                cfg.GameFilter = cfg.UdpRange;
                cfg.GameFilterTCP = "12";
                cfg.GameFilterUDP = cfg.UdpRange;
            }
            else
            {
                cfg.Mode = "disabled";
                cfg.StatusText = "ВЫКЛЮЧЕН";
            }

            return cfg;
        }

        public static YoutubeWSConfig LoadYoutubeWS(string rootDir)
        {
            YoutubeWSConfig cfg = new YoutubeWSConfig();
            string utilsDir = Path.Combine(rootDir, "utils");
            if (!Directory.Exists(utilsDir)) Directory.CreateDirectory(utilsDir);
            string flagFile = Path.Combine(utilsDir, "youtube_ws.enabled");

            string requested = "ws-disorder";
            bool fileExisted = File.Exists(flagFile);
            if (fileExisted)
            {
                requested = "disabled";
                foreach (string rawLine in File.ReadAllLines(flagFile, Encoding.UTF8))
                {
                    Match m = Regex.Match(rawLine.Trim(), @"^mode=([a-z][a-z0-9-]*)$", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        requested = m.Groups[1].Value.ToLowerInvariant();
                    }
                }
            }
            else
            {
                try
                {
                    File.WriteAllText(flagFile, "mode=ws-disorder\r\n", new UTF8Encoding(false));
                }
                catch { }
            }

            string actions = "";
            string extra = "";
            if (requested == "ws-fake")
            {
                cfg.Mode = "ws-fake";
                actions = "--lua-desync=fake:blob=gz:tcp_seq=-10000:tcp_ack=-66000:ip_id=zero:repeats=5 --lua-desync=multidisorder:pos=1,midsld:ip_id=zero";
                extra = "--blob=gz:0x00000000";
            }
            else if (requested == "ws-disorder")
            {
                cfg.Mode = "ws-disorder";
                actions = "--lua-desync=multidisorder:pos=1,midsld-1:ip_id=zero";
            }
            else if (requested == "ws-disorder2")
            {
                cfg.Mode = "ws-disorder2";
                actions = "--lua-desync=multidisorder:pos=1,sld+2,midsld+2,endhost-3:ip_id=zero";
            }
            else
            {
                cfg.Mode = "disabled";
                cfg.Options = "";
                cfg.Profile = "";
                return cfg;
            }

            cfg.Options = "--wf-tcp-empty=1 --ipcache-hostname=1 --lua-init=@\"..\\lua\\wssize-compensate.lua\" --lua-init=@\"..\\lua\\wssize-retry.lua\"";
            if (!string.IsNullOrEmpty(extra))
            {
                cfg.Options = cfg.Options + " " + extra;
            }
            cfg.Profile = "--name=GooglevideoWS --filter-tcp=443 --hostlist-domains=googlevideo.com --payload=all --in-range=-s1 --lua-desync=wssize_first_retry --lua-desync=wssize_compensate --in-range=x --lua-desync=wssize:wsize=1:scale=1 --payload=tls_client_hello " + actions + " --new";
            return cfg;
        }

        public static string BuildWinws2ServiceArgs(string rootDir, string batFilePath)
        {
            GameFilterConfig gf = LoadGameFilter(rootDir);
            YoutubeWSConfig yws = LoadYoutubeWS(rootDir);

            StringBuilder sb = new StringBuilder();
            sb.Append("--chdir");

            int capture = 0;
            string[] lines = File.ReadAllLines(batFilePath, Encoding.UTF8);
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line)) continue;

                if (capture == 0)
                {
                    if (line.StartsWith("start ", StringComparison.OrdinalIgnoreCase))
                    {
                        int idx = line.IndexOf("winws2.exe\"", StringComparison.OrdinalIgnoreCase);
                        if (idx >= 0)
                        {
                            line = line.Substring(idx + "winws2.exe\"".Length).Trim();
                            capture = 1;
                        }
                    }
                }

                if (capture == 1)
                {
                    if (line.EndsWith("^"))
                    {
                        line = line.Substring(0, line.Length - 1).Trim();
                    }
                    else
                    {
                        capture = 2;
                    }

                    line = line.Replace("%BIN%", ".\\");
                    line = line.Replace("%LISTS%", "..\\lists\\");
                    line = line.Replace("%LUA%", "..\\lua\\");
                    line = line.Replace("%GameFilter%", gf.GameFilter);
                    line = line.Replace("%GameFilterTCP%", gf.GameFilterTCP);
                    line = line.Replace("%GameFilterUDP%", gf.GameFilterUDP);
                    line = line.Replace("%YoutubeWSOptions%", yws.Options);
                    line = line.Replace("%YoutubeWSProfile%", yws.Profile);
                    line = line.Trim();

                    if (!string.IsNullOrEmpty(line))
                    {
                        sb.Append(' ');
                        sb.Append(line);
                    }
                }

                if (capture == 2) break;
            }

            if (capture != 2)
            {
                throw new InvalidOperationException("Не удалось прочитать команду winws2.exe из файла: " + Path.GetFileName(batFilePath));
            }

            return sb.ToString();
        }

        public static string EscapeForScBinPath(string rawArgs)
        {
            return rawArgs.Replace("\"", "\\\"");
        }

        public static int RunHiddenProcess(string fileName, string arguments, out string stdout, out string stderr, int timeoutMs)
        {
            stdout = "";
            stderr = "";
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = fileName;
            psi.Arguments = arguments;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;

            using (Process p = Process.Start(psi))
            {
                StringBuilder outSb = new StringBuilder();
                StringBuilder errSb = new StringBuilder();
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data != null) outSb.AppendLine(e.Data);
                };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data != null) errSb.AppendLine(e.Data);
                };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    stdout = outSb.ToString();
                    stderr = errSb.ToString();
                    return -1;
                }
                p.WaitForExit();
                stdout = outSb.ToString();
                stderr = errSb.ToString();
                return p.ExitCode;
            }
        }

        public static void KillWinwsProcesses()
        {
            string[] names = new string[] { "winws2", "winws" };
            foreach (string name in names)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(name);
                    foreach (Process p in procs)
                    {
                        try
                        {
                            p.Kill();
                            p.WaitForExit(3000);
                        }
                        catch { }
                        finally
                        {
                            p.Dispose();
                        }
                    }
                }
                catch { }
            }
        }

        public static bool ServiceExists(string serviceName)
        {
            try
            {
                using (ServiceController sc = new ServiceController(serviceName))
                {
                    ServiceControllerStatus st = sc.Status;
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static ServiceInfo GetZapretServiceInfo()
        {
            ServiceInfo info = new ServiceInfo();
            info.Installed = false;
            info.Running = false;
            info.StatusText = "НЕ УСТАНОВЛЕНА";
            info.StrategyName = "";

            try
            {
                using (ServiceController sc = new ServiceController(ServiceName))
                {
                    ServiceControllerStatus st = sc.Status;
                    info.Installed = true;
                    info.Running = (st == ServiceControllerStatus.Running);
                    if (st == ServiceControllerStatus.Running) info.StatusText = "РАБОТАЕТ";
                    else if (st == ServiceControllerStatus.Stopped) info.StatusText = "ОСТАНОВЛЕНА";
                    else info.StatusText = st.ToString();
                }
            }
            catch
            {
                return info;
            }

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + ServiceName))
                {
                    if (key != null)
                    {
                        object v1 = key.GetValue("egoridxe-strategy");
                        object v2 = key.GetValue("zapret-discord-youtube");
                        if (v1 != null && !string.IsNullOrEmpty(v1.ToString())) info.StrategyName = v1.ToString();
                        else if (v2 != null && !string.IsNullOrEmpty(v2.ToString())) info.StrategyName = v2.ToString();
                    }
                }
            }
            catch { }

            return info;
        }

        public static void StopAndDeleteService(string name)
        {
            if (!ServiceExists(name)) return;
            string o, e;
            RunHiddenProcess("sc.exe", "stop \"" + name + "\"", out o, out e, 10000);
            for (int i = 0; i < 15; i++)
            {
                try
                {
                    using (ServiceController sc = new ServiceController(name))
                    {
                        if (sc.Status == ServiceControllerStatus.Stopped) break;
                    }
                }
                catch { break; }
                Thread.Sleep(200);
            }
            RunHiddenProcess("sc.exe", "delete \"" + name + "\"", out o, out e, 10000);
            Thread.Sleep(300);
        }

        public static void EnableTcpTimestamps()
        {
            string o, e;
            RunHiddenProcess("netsh.exe", "interface tcp set global timestamps=enabled", out o, out e, 5000);
        }

        public static bool RemoveAllZapretServices(Action<string> log)
        {
            if (log != null) log("Остановка и удаление службы '" + ServiceName + "'...");
            StopAndDeleteService(ServiceName);

            foreach (string legacy in LegacyServices)
            {
                if (ServiceExists(legacy))
                {
                    if (log != null) log("Удаление старой службы '" + legacy + "'...");
                    StopAndDeleteService(legacy);
                }
            }

            if (log != null) log("Завершение процессов winws2.exe / winws.exe...");
            KillWinwsProcesses();
            Thread.Sleep(400);

            if (ServiceExists("WinDivert"))
            {
                if (log != null) log("Остановка и удаление драйвера WinDivert...");
                StopAndDeleteService("WinDivert");
            }
            if (ServiceExists("WinDivert14"))
            {
                StopAndDeleteService("WinDivert14");
            }

            return !ServiceExists(ServiceName);
        }

        public static bool InstallBatAsService(string rootDir, string batFilePath, Action<string> log, out string errorMsg)
        {
            errorMsg = "";
            string winws2Path = Path.Combine(Path.Combine(rootDir, "bin"), "winws2.exe");
            if (!File.Exists(winws2Path))
            {
                errorMsg = "Файл bin\\winws2.exe не найден!";
                return false;
            }

            EnsureUserLists(rootDir);

            string rawArgs;
            try
            {
                rawArgs = BuildWinws2ServiceArgs(rootDir, batFilePath);
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
                return false;
            }

            string strategyName = Path.GetFileNameWithoutExtension(batFilePath);

            if (log != null) log("Включение TCP Timestamps...");
            EnableTcpTimestamps();

            if (log != null) log("Удаление предыдущей службы и процессов...");
            StopAndDeleteService(ServiceName);
            foreach (string legacy in LegacyServices)
            {
                if (ServiceExists(legacy)) StopAndDeleteService(legacy);
            }
            KillWinwsProcesses();
            Thread.Sleep(500);

            string escapedArgs = EscapeForScBinPath(rawArgs);
            string binPathValue = "\\\"" + winws2Path + "\\\" " + escapedArgs;
            string createCmd = string.Format(
                "create {0} binPath= \"{1}\" DisplayName= \"{2}\" start= auto",
                ServiceName,
                binPathValue,
                DisplayName);

            if (log != null) log("Создание службы Windows '" + ServiceName + "' (" + DisplayName + ")...");
            string stdout, stderr;
            int code = RunHiddenProcess("sc.exe", createCmd, out stdout, out stderr, 15000);
            if (code != 0)
            {
                errorMsg = "Ошибка sc create (код " + code + "): " + (stdout + " " + stderr).Trim();
                return false;
            }

            RunHiddenProcess("sc.exe", string.Format("description {0} \"{1}\"", ServiceName, ServiceDescription), out stdout, out stderr, 5000);

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + ServiceName, true))
                {
                    if (key != null)
                    {
                        key.SetValue("egoridxe-strategy", strategyName, RegistryValueKind.String);
                        key.SetValue("zapret-discord-youtube", strategyName, RegistryValueKind.String);
                    }
                }
            }
            catch { }

            if (log != null) log("Запуск службы '" + ServiceName + "'...");
            int startCode = RunHiddenProcess("sc.exe", "start " + ServiceName, out stdout, out stderr, 15000);
            if (startCode != 0)
            {
                errorMsg = "Служба создана, но не запустилась (код " + startCode + "): " + (stdout + " " + stderr).Trim();
                return false;
            }

            // Wait up to 5 seconds to verify RUNNING + winws2.exe alive
            bool running = false;
            for (int i = 0; i < 25; i++)
            {
                ServiceInfo info = GetZapretServiceInfo();
                if (info.Running && Process.GetProcessesByName("winws2").Length > 0)
                {
                    running = true;
                    break;
                }
                Thread.Sleep(200);
            }

            if (!running)
            {
                errorMsg = "Служба создана, но процесс winws2.exe не подтвердил запуск. Проверьте антивирус или запустите диагностику в service.bat.";
                return false;
            }

            return true;
        }
    }
}
