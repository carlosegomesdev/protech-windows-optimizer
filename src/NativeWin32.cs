using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace WinDevOptimizer
{
    public class MemorySnapshot
    {
        public double TotalGB { get; set; }
        public double UsedGB { get; set; }
        public double FreeGB { get; set; }
        public int LoadPercent { get; set; }
    }

    public class GpuSnapshot
    {
        public bool Available { get; set; }
        public string Name { get; set; }
        public int GpuUtilPercent { get; set; }
        public int MemUtilPercent { get; set; }
        public int VramUsedMB { get; set; }
        public int VramTotalMB { get; set; }
        public int TempC { get; set; }
        public string PowerWatts { get; set; }
        public string ClockGraphicsMHz { get; set; }
        public string ClockMemMHz { get; set; }
    }

    public class ProcessSummary
    {
        public string Name { get; set; }
        public int Count { get; set; }
        public double RamMB { get; set; }
        public double PrivateMB { get; set; }
        public double CpuSec { get; set; }
        public string Tag { get; set; }
        public string TagColor { get; set; }
        public bool IsProtected { get; set; }
    }

    public static class NativeWin32
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;

            public MEMORYSTATUSEX()
            {
                this.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("psapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("ntdll.dll")]
        private static extern uint NtSetSystemInformation(int InfoClass, IntPtr Info, int Length);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr h, int acc, ref IntPtr phtok);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool LookupPrivilegeValue(string host, string name, ref long pluid);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr htok, bool disall, ref TokPriv1Luid newst, int len, IntPtr prev, IntPtr relen);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct TokPriv1Luid
        {
            public int Count;
            public long Luid;
            public int Attr;
        }

        private const int SE_PRIVILEGE_ENABLED = 0x00000002;
        private const int TOKEN_QUERY = 0x00000008;
        private const int TOKEN_ADJUST_PRIVILEGES = 0x00000020;
        private const int SystemMemoryListInformation = 80;
        private const int MemoryPurgeStandbyList = 4;
        private const int MemoryFlushModifiedList = 3;
        private const int MemoryEmptyWorkingSets = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS sps);

        /// <summary>True quando o notebook está rodando na bateria (fora da tomada).</summary>
        public static bool IsOnBattery()
        {
            try
            {
                SYSTEM_POWER_STATUS sps;
                if (GetSystemPowerStatus(out sps)) return sps.ACLineStatus == 0;
            }
            catch { }
            return false;
        }

        public static bool IsAdministrator()
        {
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        public static void EnableDarkTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int useImmersiveDarkMode = 1;
                DwmSetWindowAttribute(hwnd, 20, ref useImmersiveDarkMode, sizeof(int));
                DwmSetWindowAttribute(hwnd, 19, ref useImmersiveDarkMode, sizeof(int));
            }
            catch { }
        }

        public static MemorySnapshot GetMemorySnapshot()
        {
            MEMORYSTATUSEX mem = new MEMORYSTATUSEX();
            if (GlobalMemoryStatusEx(mem))
            {
                double total = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                double avail = mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
                return new MemorySnapshot
                {
                    TotalGB = Math.Round(total, 2),
                    FreeGB = Math.Round(avail, 2),
                    UsedGB = Math.Round(total - avail, 2),
                    LoadPercent = (int)mem.dwMemoryLoad
                };
            }
            return new MemorySnapshot();
        }

        private static bool EnablePrivilege(string privilegeName)
        {
            IntPtr hToken = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(Process.GetCurrentProcess().Handle, TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, ref hToken))
                    return false;

                TokPriv1Luid tp = new TokPriv1Luid();
                tp.Count = 1;
                tp.Luid = 0;
                tp.Attr = SE_PRIVILEGE_ENABLED;

                if (!LookupPrivilegeValue(null, privilegeName, ref tp.Luid))
                    return false;

                return AdjustTokenPrivileges(hToken, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
            }
            catch
            {
                return false;
            }
            finally
            {
                if (hToken != IntPtr.Zero) CloseHandle(hToken);
            }
        }

        public static string PurgeStandbyAndWorkingSets(out double freedMB)
        {
            MemorySnapshot before = GetMemorySnapshot();
            int trimmedCount = 0;

            // 1. Trim working sets of accessible processes
            Process[] procs = Process.GetProcesses();
            foreach (Process p in procs)
            {
                try
                {
                    if (p.Id <= 4) continue;
                    if (EmptyWorkingSet(p.Handle))
                    {
                        trimmedCount++;
                    }
                }
                catch { }
                finally
                {
                    try { p.Dispose(); } catch { }
                }
            }

            // 2. Purge OS Standby List & Modified List (requires Admin + SeProfileSingleProcessPrivilege)
            bool standbyOk = false;
            if (EnablePrivilege("SeProfileSingleProcessPrivilege"))
            {
                IntPtr ptr = Marshal.AllocHGlobal(sizeof(int));
                try
                {
                    Marshal.WriteInt32(ptr, MemoryEmptyWorkingSets);
                    NtSetSystemInformation(SystemMemoryListInformation, ptr, sizeof(int));

                    Marshal.WriteInt32(ptr, MemoryFlushModifiedList);
                    NtSetSystemInformation(SystemMemoryListInformation, ptr, sizeof(int));

                    Marshal.WriteInt32(ptr, MemoryPurgeStandbyList);
                    uint status = NtSetSystemInformation(SystemMemoryListInformation, ptr, sizeof(int));
                    standbyOk = (status == 0);
                }
                catch { }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }

            System.Threading.Thread.Sleep(250);
            MemorySnapshot after = GetMemorySnapshot();
            freedMB = Math.Round((after.FreeGB - before.FreeGB) * 1024.0, 0);
            if (freedMB < 0) freedMB = 0;

            return string.Format(
                "Working sets otimizados em {0} processos. Standby RAM purgada: {1}. RAM livre: {2:0.00} GB -> {3:0.00} GB (+{4:0} MB).",
                trimmedCount,
                standbyOk ? "Sim" : "Parcial (requer Admin)",
                before.FreeGB,
                after.FreeGB,
                freedMB);
        }

        public static GpuSnapshot QueryNvidiaGpu()
        {
            GpuSnapshot snap = new GpuSnapshot { Available = false, Name = "GPU não detectada", PowerWatts = "-" };
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "nvidia-smi";
                psi.Arguments = "--query-gpu=name,utilization.gpu,utilization.memory,memory.used,memory.total,temperature.gpu,power.draw,clocks.current.graphics,clocks.current.memory --format=csv,noheader,nounits";
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;

                using (Process p = Process.Start(psi))
                {
                    if (p != null)
                    {
                        string output = p.StandardOutput.ReadToEnd().Trim();
                        p.WaitForExit(2000);
                        if (!string.IsNullOrEmpty(output))
                        {
                            string firstLine = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
                            string[] parts = firstLine.Split(',');
                            if (parts.Length >= 7)
                            {
                                snap.Available = true;
                                snap.Name = parts[0].Trim();
                                int v;
                                if (int.TryParse(parts[1].Trim(), out v)) snap.GpuUtilPercent = v;
                                if (int.TryParse(parts[2].Trim(), out v)) snap.MemUtilPercent = v;
                                if (int.TryParse(parts[3].Trim(), out v)) snap.VramUsedMB = v;
                                if (int.TryParse(parts[4].Trim(), out v)) snap.VramTotalMB = v;
                                if (int.TryParse(parts[5].Trim(), out v)) snap.TempC = v;
                                snap.PowerWatts = parts[6].Trim() + " W";
                                if (parts.Length >= 9)
                                {
                                    snap.ClockGraphicsMHz = parts[7].Trim();
                                    snap.ClockMemMHz = parts[8].Trim();
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return snap;
        }

        private static readonly HashSet<string> BloatProcessNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SupportAssistAgent", "Dell.TechHub", "Dell.TechHub.Instrumentation.SubAgent",
            "Dell.TechHub.Analytics.SubAgent", "Dell.TechHub.Diagnostics.SubAgent",
            "Dell.CoreServices.Client", "AlienFXSubAgent", "AWPerformance.UCSubAgent",
            "AWCC.UCSubAgent", "GameEyeApp", "WidgetBoard", "copilotapphost", "copilotapp",
            "jusched", "OneDrive", "SearchHost", "GameBar", "GameBarFTServer",
            "PhoneExperienceHost", "YourPhone", "DellUpdate", "ServiceShell"
        };

        private static readonly HashSet<string> ProtectedProcessNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Idle", "svchost", "csrss", "wininit", "winlogon", "services", "lsass",
            "smss", "dwm", "explorer", "MsMpEng", "NisSrv", "MpDefenderCoreService",
            "SecurityHealthService", "Memory Compression", "Registry", "sihost", "ctfmon",
            "Code", "Antigravity", "claude", "cowork-svc", "WebAgent", "FortiClient",
            "FortiTray", "scheduler", "dotnet", "devenv", "rider64", "idea64", "docker",
            "wsl", "vmmem", "WinDevOptimizer", "PROTech", "PROTech-Setup", "language_server"
        };

        public static List<ProcessSummary> GetTopProcesses(int maxCount)
        {
            Dictionary<string, ProcessSummary> grouped = new Dictionary<string, ProcessSummary>(StringComparer.OrdinalIgnoreCase);
            Process[] procs = Process.GetProcesses();
            foreach (Process p in procs)
            {
                try
                {
                    string name = p.ProcessName;
                    ProcessSummary sum;
                    if (!grouped.TryGetValue(name, out sum))
                    {
                        bool isBloat = BloatProcessNames.Contains(name) ||
                            name.StartsWith("Dell.", StringComparison.OrdinalIgnoreCase) ||
                            name.StartsWith("AW", StringComparison.OrdinalIgnoreCase) ||
                            name.StartsWith("AlienFX", StringComparison.OrdinalIgnoreCase);
                        bool isProt = ProtectedProcessNames.Contains(name);

                        sum = new ProcessSummary
                        {
                            Name = name,
                            Count = 0,
                            RamMB = 0,
                            PrivateMB = 0,
                            CpuSec = 0,
                            IsProtected = isProt,
                            Tag = isBloat ? "BLOAT / ALVO" : (isProt ? "PROTEGIDO" : "APP"),
                            TagColor = isBloat ? "#F87171" : (isProt ? "#38BDF8" : "#94A3B8")
                        };
                        grouped[name] = sum;
                    }
                    sum.Count++;
                    sum.RamMB += p.WorkingSet64 / (1024.0 * 1024.0);
                    sum.PrivateMB += p.PrivateMemorySize64 / (1024.0 * 1024.0);
                    try { sum.CpuSec += p.TotalProcessorTime.TotalSeconds; } catch { }
                }
                catch { }
                finally
                {
                    try { p.Dispose(); } catch { }
                }
            }

            List<ProcessSummary> list = new List<ProcessSummary>(grouped.Values);
            foreach (ProcessSummary s in list)
            {
                s.RamMB = Math.Round(s.RamMB, 1);
                s.PrivateMB = Math.Round(s.PrivateMB, 1);
                s.CpuSec = Math.Round(s.CpuSec, 1);
            }

            list.Sort(delegate(ProcessSummary a, ProcessSummary b)
            {
                return b.RamMB.CompareTo(a.RamMB);
            });

            if (list.Count > maxCount)
                return list.GetRange(0, maxCount);
            return list;
        }
    }
}
