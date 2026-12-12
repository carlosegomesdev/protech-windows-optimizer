using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;

namespace WinDevOptimizer
{
    public class ThermalSensorReading
    {
        public string Name { get; set; }
        public string Category { get; set; }      // CPU, GPU, SSD NVMe, Ventoinha, Sistema
        public double Value { get; set; }
        public string Unit { get; set; }          // °C, RPM, W, MHz
        public string DisplayValue { get; set; }
        public double MinValue { get; set; }
        public double MaxValue { get; set; }
        public string MinMaxText { get; set; }
        public string Source { get; set; }
        public string Status { get; set; }        // NORMAL, AQUECIDO, QUENTE, ATIVO
        public string StatusColor { get; set; }
    }

    public class ThermalSnapshot
    {
        public bool HasCpuTemp { get; set; }
        public double CpuTempC { get; set; }
        public string CpuTempSource { get; set; }

        public bool HasGpuTemp { get; set; }
        public double GpuTempC { get; set; }
        public string GpuInfo { get; set; }

        public bool HasSsdTemp { get; set; }
        public double SsdTempC { get; set; }
        public string SsdName { get; set; }
        public string SsdExtra { get; set; }

        public int CpuFanRpm { get; set; }
        public int GpuFanRpm { get; set; }
        public bool HasFans { get; set; }

        public bool HasAcpiTemp { get; set; }
        public double AcpiTempC { get; set; }
        public string AcpiInfo { get; set; }

        public List<ThermalSensorReading> Sensors { get; set; }

        public ThermalSnapshot()
        {
            Sensors = new List<ThermalSensorReading>();
            CpuTempSource = "Aguardando sensor";
            GpuInfo = "GPU NVIDIA";
            SsdName = "SSD NVMe";
            SsdExtra = "Requer privilégios Admin";
            AcpiInfo = "Zonas ACPI / Placa-mãe";
        }
    }

    public static class HardwareSensors
    {
        private static readonly Dictionary<string, double> _minHistory = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, double> _maxHistory = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        public static void ResetMinMax()
        {
            lock (_minHistory)
            {
                _minHistory.Clear();
                _maxHistory.Clear();
            }
        }

        public static string GetTempStatus(double tempC, bool isSsd)
        {
            if (isSsd)
            {
                if (tempC >= 70) return "QUENTE";
                if (tempC >= 55) return "AQUECIDO";
                return "NORMAL";
            }
            if (tempC >= 85) return "QUENTE";
            if (tempC >= 68) return "AQUECIDO";
            return "NORMAL";
        }

        public static string GetTempColor(double tempC, bool isSsd)
        {
            if (isSsd)
            {
                if (tempC >= 70) return "#EF4444";
                if (tempC >= 55) return "#F59E0B";
                return "#22C55E";
            }
            if (tempC >= 85) return "#EF4444";
            if (tempC >= 68) return "#F59E0B";
            return "#22C55E";
        }

        private static void RecordSensor(ThermalSnapshot snap, string name, string category, double val, string unit, string source, bool isSsd)
        {
            double minV = val;
            double maxV = val;
            string key = category + "|" + name;
            lock (_minHistory)
            {
                double prevMin;
                if (_minHistory.TryGetValue(key, out prevMin))
                    minV = Math.Min(prevMin, val);
                _minHistory[key] = minV;

                double prevMax;
                if (_maxHistory.TryGetValue(key, out prevMax))
                    maxV = Math.Max(prevMax, val);
                _maxHistory[key] = maxV;
            }

            string status = "ATIVO";
            string color = "#38BDF8";
            if (unit == "°C")
            {
                status = GetTempStatus(val, isSsd);
                color = GetTempColor(val, isSsd);
            }

            string fmt = (unit == "°C") ? "{0:0.0} {1}" : "{0:0} {1}";
            snap.Sensors.Add(new ThermalSensorReading
            {
                Name = name,
                Category = category,
                Value = Math.Round(val, 1),
                Unit = unit,
                DisplayValue = string.Format(fmt, val, unit),
                MinValue = Math.Round(minV, 1),
                MaxValue = Math.Round(maxV, 1),
                MinMaxText = string.Format(fmt + " / " + fmt, minV, unit, maxV, unit),
                Source = source,
                Status = status,
                StatusColor = color
            });
        }

        // =========================================================================
        // MAIN POLL ENTRY POINT (SAFE, NEVER THROWS)
        // =========================================================================
        public static ThermalSnapshot PollAll(GpuSnapshot existingGpu)
        {
            ThermalSnapshot snap = new ThermalSnapshot();

            // 1. NVIDIA GPU (temp + clocks)
            PollNvidiaExtended(snap, existingGpu);

            // 2. Dell / Alienware Native BIOS Thermal WMI (AWCCWmiMethodFunction)
            PollDellBiosWmi(snap);

            // 3. NVMe / SATA SSD Temperatures (Win32 IOCTL + WMI Storage)
            PollStorageTemperatures(snap);

            // 4. Universal Windows ACPI Thermal Zones & Battery
            PollAcpiAndPerfCounters(snap);

            // 5. Optional LibreHardwareMonitor / OpenHardwareMonitor WMI bridge (if running)
            PollExternalHardwareMonitorWmi(snap);

            // Fallback: if CPU temp wasn't found via Dell BIOS / LHM, use ACPI thermal zone
            if (!snap.HasCpuTemp && snap.HasAcpiTemp)
            {
                snap.HasCpuTemp = true;
                snap.CpuTempC = snap.AcpiTempC;
                snap.CpuTempSource = "ACPI Thermal Zone";
            }

            return snap;
        }

        // =========================================================================
        // 1. NVIDIA GPU (nvidia-smi)
        // =========================================================================
        private static void PollNvidiaExtended(ThermalSnapshot snap, GpuSnapshot gpu)
        {
            // Reaproveita o snapshot já obtido por NativeWin32.QueryNvidiaGpu():
            // antes eram 2 execuções de nvidia-smi por ciclo, o que mantinha a RTX
            // acordada (sem entrar em repouso D3) e gerava calor/consumo extra.
            if (gpu == null || !gpu.Available || gpu.TempC <= 0 || gpu.TempC >= 120) return;

            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            System.Globalization.NumberStyles ns = System.Globalization.NumberStyles.Any;
            string gpuName = gpu.Name ?? "GPU NVIDIA";
            string pwr = (gpu.PowerWatts ?? "").Replace("W", "").Trim();
            string clkG = gpu.ClockGraphicsMHz ?? "";
            string clkM = gpu.ClockMemMHz ?? "";

            snap.HasGpuTemp = true;
            snap.GpuTempC = gpu.TempC;
            snap.GpuInfo = string.IsNullOrEmpty(clkG)
                ? gpuName
                : string.Format("{0} • {1} MHz • {2} W", gpuName.Replace("NVIDIA GeForce ", ""), clkG, pwr);
            RecordSensor(snap, gpuName, "GPU", gpu.TempC, "°C", "NVIDIA NVML", false);

            double v;
            if (double.TryParse(pwr, ns, inv, out v) && v > 0)
                RecordSensor(snap, "Consumo GPU (TDP)", "GPU", v, "W", "NVIDIA NVML", false);
            if (double.TryParse(clkG, ns, inv, out v) && v > 0)
                RecordSensor(snap, "Clock GPU Core", "GPU", v, "MHz", "NVIDIA NVML", false);
            if (double.TryParse(clkM, ns, inv, out v) && v > 0)
                RecordSensor(snap, "Clock VRAM", "GPU", v, "MHz", "NVIDIA NVML", false);
        }

        // =========================================================================
        // 2. DELL / ALIENWARE BIOS THERMAL WMI (AWCCWmiMethodFunction)
        // =========================================================================
        private static void PollDellBiosWmi(ThermalSnapshot snap)
        {
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\wmi");
                scope.Connect();
                ObjectQuery query = new ObjectQuery("SELECT * FROM AWCCWmiMethodFunction");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                {
                    foreach (ManagementObject mo in searcher.Get())
                    {
                        uint counts = InvokeAwccMethod(mo, "Thermal_Information", 0x02);
                        if (counts == 0 || counts == 0xFFFFFFFF) break;

                        int fanCount = (int)(counts & 0xFF);
                        int sensorCount = (int)((counts >> 8) & 0xFF);
                        if (fanCount > 8) fanCount = 0;
                        if (sensorCount > 12) sensorCount = 0;

                        // Enumerate Fans (0 .. fanCount - 1)
                        for (int i = 0; i < fanCount; i++)
                        {
                            uint idRaw = InvokeAwccMethod(mo, "Thermal_Information", (uint)((i << 8) | 0x03));
                            uint fanId = idRaw & 0xFF;
                            if (fanId == 0 || fanId == 0xFF) continue;

                            uint rpm = InvokeAwccMethod(mo, "Thermal_Information", (uint)((fanId << 8) | 0x05));
                            if (rpm < 15000)
                            {
                                snap.HasFans = true;
                                string fanLabel = (i == 0) ? "Ventoinha CPU" : ((i == 1) ? "Ventoinha GPU" : "Ventoinha #" + (i + 1));
                                if (i == 0) snap.CpuFanRpm = (int)rpm;
                                if (i == 1) snap.GpuFanRpm = (int)rpm;
                                RecordSensor(snap, fanLabel, "Ventoinha", rpm, "RPM", "Dell BIOS WMI", false);
                            }
                        }

                        // Enumerate Thermal Sensors (fanCount .. fanCount + sensorCount - 1)
                        for (int s = 0; s < sensorCount; s++)
                        {
                            int idx = fanCount + s;
                            uint idRaw = InvokeAwccMethod(mo, "Thermal_Information", (uint)((idx << 8) | 0x03));
                            uint sensorId = idRaw & 0xFF;
                            if (sensorId == 0 || sensorId == 0xFF) continue;

                            uint tempRaw = InvokeAwccMethod(mo, "Thermal_Information", (uint)((sensorId << 8) | 0x04));
                            if (tempRaw >= 10 && tempRaw <= 120)
                            {
                                string label;
                                string cat;
                                if (s == 0 || sensorId == 0x01)
                                {
                                    label = "Processador (CPU Package)";
                                    cat = "CPU";
                                    if (!snap.HasCpuTemp)
                                    {
                                        snap.HasCpuTemp = true;
                                        snap.CpuTempC = tempRaw;
                                        snap.CpuTempSource = "Dell BIOS EC";
                                    }
                                }
                                else if (s == 1 || sensorId == 0x06)
                                {
                                    label = "GPU Sensor (Dell BIOS)";
                                    cat = "GPU";
                                    if (!snap.HasGpuTemp)
                                    {
                                        snap.HasGpuTemp = true;
                                        snap.GpuTempC = tempRaw;
                                        snap.GpuInfo = "Dell BIOS EC";
                                    }
                                }
                                else
                                {
                                    label = string.Format("Sensor Placa-Mãe #0x{0:X2}", sensorId);
                                    cat = "Sistema";
                                    if (!snap.HasAcpiTemp)
                                    {
                                        snap.HasAcpiTemp = true;
                                        snap.AcpiTempC = tempRaw;
                                        snap.AcpiInfo = label;
                                    }
                                }
                                RecordSensor(snap, label, cat, tempRaw, "°C", "Dell BIOS WMI", false);
                            }
                        }
                        break;
                    }
                }
            }
            catch { }
        }

        private static uint InvokeAwccMethod(ManagementObject mo, string methodName, uint arg2)
        {
            try
            {
                ManagementBaseObject inParams = mo.GetMethodParameters(methodName);
                inParams["arg2"] = arg2;
                ManagementBaseObject outParams = mo.InvokeMethod(methodName, inParams, null);
                if (outParams != null && outParams["argr"] != null)
                {
                    return Convert.ToUInt32(outParams["argr"]);
                }
            }
            catch { }
            return 0xFFFFFFFF;
        }

        // =========================================================================
        // 3. NVMe / STORAGE TEMPERATURES (Win32 IOCTL_STORAGE_QUERY_PROPERTY + WMI)
        // =========================================================================
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeviceIoControl(
            IntPtr hDevice,
            uint dwIoControlCode,
            IntPtr lpInBuffer,
            uint nInBufferSize,
            IntPtr lpOutBuffer,
            uint nOutBufferSize,
            out uint lpBytesReturned,
            IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private const uint FILE_SHARE_READ = 1;
        private const uint FILE_SHARE_WRITE = 2;
        private const uint OPEN_EXISTING = 3;
        private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
        private const int StorageDeviceTemperatureProperty = 49;

        [StructLayout(LayoutKind.Sequential)]
        private struct STORAGE_PROPERTY_QUERY
        {
            public int PropertyId;
            public int QueryType;
            public byte AdditionalParameters;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct STORAGE_TEMPERATURE_INFO
        {
            public ushort Index;
            public short Temperature;
            public short OverThreshold;
            public short UnderThreshold;
            public byte OverThresholdChangable;
            public byte UnderThresholdChangable;
            public byte EventGenerated;
            public byte Reserved0;
            public uint Reserved1;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct STORAGE_TEMPERATURE_DATA_DESCRIPTOR
        {
            public uint Version;
            public uint Size;
            public short CriticalTemperature;
            public short WarningTemperature;
            public ushort InfoCount;
            public ushort Reserved0;
            public uint Reserved1;
            public uint Reserved2;
            public STORAGE_TEMPERATURE_INFO TemperatureInfo0;
        }

        private static void PollStorageTemperatures(ThermalSnapshot snap)
        {
            // First map friendly disk names via WMI Storage
            Dictionary<int, string> diskNames = new Dictionary<int, string>();
            try
            {
                ManagementScope stScope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
                stScope.Connect();
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(stScope, new ObjectQuery("SELECT DeviceId, FriendlyName FROM MSFT_PhysicalDisk")))
                {
                    foreach (ManagementObject disk in s.Get())
                    {
                        int id;
                        if (disk["DeviceId"] != null && int.TryParse(disk["DeviceId"].ToString(), out id))
                        {
                            string fn = disk["FriendlyName"] != null ? disk["FriendlyName"].ToString().Trim() : ("Disk " + id);
                            diskNames[id] = fn;
                        }
                    }
                }
            }
            catch { }

            // Direct NVMe/Storage Temperature IOCTL on PhysicalDrive0..3
            for (int driveIdx = 0; driveIdx < 4; driveIdx++)
            {
                string path = @"\\.\PhysicalDrive" + driveIdx;
                IntPtr hDev = CreateFileW(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                if (hDev == IntPtr.Zero || hDev == new IntPtr(-1)) continue;

                try
                {
                    STORAGE_PROPERTY_QUERY query = new STORAGE_PROPERTY_QUERY();
                    query.PropertyId = StorageDeviceTemperatureProperty;
                    query.QueryType = 0; // PropertyStandardQuery

                    int inSize = Marshal.SizeOf(typeof(STORAGE_PROPERTY_QUERY));
                    int outSize = 512;
                    IntPtr inBuf = Marshal.AllocHGlobal(inSize);
                    IntPtr outBuf = Marshal.AllocHGlobal(outSize);
                    try
                    {
                        Marshal.StructureToPtr(query, inBuf, false);
                        uint returned = 0;
                        if (DeviceIoControl(hDev, IOCTL_STORAGE_QUERY_PROPERTY, inBuf, (uint)inSize, outBuf, (uint)outSize, out returned, IntPtr.Zero) && returned >= 24)
                        {
                            STORAGE_TEMPERATURE_DATA_DESCRIPTOR desc = (STORAGE_TEMPERATURE_DATA_DESCRIPTOR)Marshal.PtrToStructure(outBuf, typeof(STORAGE_TEMPERATURE_DATA_DESCRIPTOR));
                            if (desc.InfoCount > 0)
                            {
                                short tempC = desc.TemperatureInfo0.Temperature;
                                if (tempC > 5 && tempC < 110)
                                {
                                    string diskName;
                                    if (!diskNames.TryGetValue(driveIdx, out diskName))
                                        diskName = "SSD NVMe #" + driveIdx;

                                    if (!snap.HasSsdTemp)
                                    {
                                        snap.HasSsdTemp = true;
                                        snap.SsdTempC = tempC;
                                        snap.SsdName = diskName;
                                        snap.SsdExtra = (desc.WarningTemperature > 0)
                                            ? string.Format("{0} • Limite aviso: {1}°C", diskName, desc.WarningTemperature)
                                            : diskName;
                                    }
                                    RecordSensor(snap, diskName, "SSD NVMe", tempC, "°C", "Windows NVMe IOCTL", true);
                                }
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(inBuf);
                        Marshal.FreeHGlobal(outBuf);
                    }
                }
                catch { }
                finally
                {
                    CloseHandle(hDev);
                }
            }

            // Fallback via MSFT_StorageReliabilityCounter (also retrieves Wear % if available)
            try
            {
                ManagementScope stScope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
                stScope.Connect();
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(stScope, new ObjectQuery("SELECT DeviceId, Temperature, TemperatureMax, Wear, PowerOnHours FROM MSFT_StorageReliabilityCounter")))
                {
                    foreach (ManagementObject rel in s.Get())
                    {
                        if (rel["Temperature"] == null) continue;
                        double t = Convert.ToDouble(rel["Temperature"]);
                        if (t > 5 && t < 110)
                        {
                            int id = 0;
                            if (rel["DeviceId"] != null) int.TryParse(rel["DeviceId"].ToString(), out id);
                            string diskName;
                            if (!diskNames.TryGetValue(id, out diskName)) diskName = "SSD NVMe #" + id;

                            string wearTxt = "";
                            if (rel["Wear"] != null)
                            {
                                int wear = Convert.ToInt32(rel["Wear"]);
                                wearTxt = string.Format(" • Saúde: {0}%", Math.Max(0, 100 - wear));
                            }

                            if (!snap.HasSsdTemp)
                            {
                                snap.HasSsdTemp = true;
                                snap.SsdTempC = t;
                                snap.SsdName = diskName;
                                snap.SsdExtra = diskName + wearTxt;
                                RecordSensor(snap, diskName, "SSD NVMe", t, "°C", "Storage WMI", true);
                            }
                            else if (!string.IsNullOrEmpty(wearTxt) && snap.SsdExtra.IndexOf("Saúde", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                snap.SsdExtra += wearTxt;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        // =========================================================================
        // 4. UNIVERSAL WINDOWS ACPI THERMAL ZONES & PERF COUNTERS
        // =========================================================================
        private static void PollAcpiAndPerfCounters(ThermalSnapshot snap)
        {
            // MSAcpi_ThermalZoneTemperature (root\wmi)
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\wmi");
                scope.Connect();
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT InstanceName, CurrentTemperature FROM MSAcpi_ThermalZoneTemperature")))
                {
                    int idx = 1;
                    foreach (ManagementObject mo in s.Get())
                    {
                        if (mo["CurrentTemperature"] == null) continue;
                        double kelvinTenths = Convert.ToDouble(mo["CurrentTemperature"]);
                        double c = Math.Round((kelvinTenths / 10.0) - 273.15, 1);
                        if (c > 5 && c < 120)
                        {
                            string inst = mo["InstanceName"] != null ? mo["InstanceName"].ToString() : ("ACPI Zone #" + idx);
                            if (inst.Length > 28) inst = "Zona ACPI #" + idx;
                            if (!snap.HasAcpiTemp)
                            {
                                snap.HasAcpiTemp = true;
                                snap.AcpiTempC = c;
                                snap.AcpiInfo = inst;
                            }
                            RecordSensor(snap, inst, "Sistema", c, "°C", "ACPI WMI", false);
                            idx++;
                        }
                    }
                }
            }
            catch { }

            // PerformanceCounter: Thermal Zone Information
            try
            {
                PerformanceCounterCategory cat = new PerformanceCounterCategory("Thermal Zone Information");
                string[] instances = cat.GetInstanceNames();
                foreach (string inst in instances)
                {
                    try
                    {
                        using (PerformanceCounter pc = new PerformanceCounter("Thermal Zone Information", "High Precision Temperature", inst))
                        {
                            float raw = pc.NextValue();
                            double c = Math.Round((raw / 10.0) - 273.15, 1);
                            if (c > 5 && c < 120)
                            {
                                string shortName = inst.Replace(@"\_TZ.", "TZ ");
                                if (!snap.HasAcpiTemp)
                                {
                                    snap.HasAcpiTemp = true;
                                    snap.AcpiTempC = c;
                                    snap.AcpiInfo = shortName;
                                }
                                RecordSensor(snap, shortName, "Sistema", c, "°C", "PerfCounter", false);
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        // =========================================================================
        // 5. OPTIONAL LIBREHARDWAREMONITOR / OPENHARDWAREMONITOR WMI BRIDGE
        // =========================================================================
        private static void PollExternalHardwareMonitorWmi(ThermalSnapshot snap)
        {
            string[] namespaces = new string[] { @"\\.\root\LibreHardwareMonitor", @"\\.\root\OpenHardwareMonitor" };
            foreach (string ns in namespaces)
            {
                try
                {
                    ManagementScope scope = new ManagementScope(ns);
                    scope.Connect();
                    using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT Name, SensorType, Value FROM Sensor WHERE SensorType='Temperature' OR SensorType='Fan'")))
                    {
                        foreach (ManagementObject mo in s.Get())
                        {
                            string name = mo["Name"] != null ? mo["Name"].ToString() : "";
                            string stype = mo["SensorType"] != null ? mo["SensorType"].ToString() : "";
                            if (mo["Value"] == null) continue;
                            double val = Convert.ToDouble(mo["Value"]);
                            if (stype == "Temperature" && val > 5 && val < 120)
                            {
                                string cat = name.IndexOf("CPU", StringComparison.OrdinalIgnoreCase) >= 0 ? "CPU" :
                                             (name.IndexOf("GPU", StringComparison.OrdinalIgnoreCase) >= 0 ? "GPU" : "Sistema");
                                if (cat == "CPU" && !snap.HasCpuTemp)
                                {
                                    snap.HasCpuTemp = true;
                                    snap.CpuTempC = val;
                                    snap.CpuTempSource = "HardwareMonitor WMI";
                                }
                                RecordSensor(snap, name, cat, val, "°C", "HardwareMonitor", false);
                            }
                            else if (stype == "Fan" && val >= 0 && val < 15000)
                            {
                                RecordSensor(snap, name, "Ventoinha", val, "RPM", "HardwareMonitor", false);
                            }
                        }
                    }
                    break;
                }
                catch { }
            }
        }
    }
}
