using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace WinDevOptimizer
{
    public class AppController
    {
        private Window _window;
        private OptimizationEngine _engine;
        private List<OptimizationItem> _allTweaks;
        private ObservableCollection<OptimizationItem> _filteredTweaks;
        private ObservableCollection<AppxBloatItem> _appxItems;
        private string _activeCategory = "Todas";
        private PerformanceCounter _cpuCounter;
        private DispatcherTimer _telemetryTimer;
        private bool _telemetryBusy;

        // Monitor adaptativo (baixo consumo): sensores pesados (nvidia-smi + WMI) só
        // rodam quando a aba exibe esses dados, em intervalo maior, e nada roda com a
        // janela minimizada. Assim o próprio PROTech não mantém CPU/GPU acordadas.
        private string _currentTab = "Dashboard";
        private bool _windowActive = true;
        private DateTime _lastSensorPoll = DateTime.MinValue;
        private const double FastTickSec = 2.5;       // janela em foco
        private const double BackgroundTickSec = 10;  // janela sem foco
        private const double SensorIntervalSec = 10;  // nvidia-smi/WMI no Dashboard
        private const double ThermalTabSensorSec = 5; // aba Temperaturas
        private const double BatterySensorSec = 30;   // na bateria
        private bool _isBusy;

        // Atualização automática (GitHub Releases)
        private bool _updateChecking;

        // Bandeja do sistema (minimizar -> roda ao lado do relógio)
        private System.Windows.Forms.NotifyIcon _trayIcon;
        private bool _trayHintShown;
        private bool _exiting;
        private WindowState _lastVisibleState = WindowState.Normal;
        private string _pendingUpdateExe;
        private Version _pendingUpdateVersion;

        // UI Controls
        private Button _navDashboard, _navThermals, _navTweaks, _navProcesses, _navAppx, _navDev, _navBackup;
        private FrameworkElement _viewDashboard, _viewThermals, _viewTweaks, _viewProcesses, _viewAppx, _viewDev, _viewBackup;
        private TextBlock _txtPageTitle, _txtPageSubtitle, _txtStatusFooter, _txtSidebarHw, _txtAdminBadge;
        private Border _adminBadgeBorder;

        private TextBlock _txtCpuPercent, _txtCpuInfo, _txtRamPercent, _txtRamDetail, _txtGpuPercent, _txtGpuDetail;
        private TextBlock _txtDashSummary, _txtOptimizedScore;
        private ProgressBar _barCpu, _barRam, _barGpu;

        // Thermal UI Controls
        private TextBlock _txtDashCpuTemp, _txtDashCpuTempStatus, _txtDashCpuFan;
        private TextBlock _txtDashGpuTemp, _txtDashGpuTempStatus, _txtDashGpuFan;
        private TextBlock _txtDashSsdTemp, _txtDashSsdTempStatus, _txtDashSsdInfo;
        private TextBlock _txtDashAcpiTemp, _txtDashAcpiStatus, _txtDashAcpiInfo;
        private TextBlock _txtThermCpuVal, _txtThermCpuStatus, _txtThermCpuSub;
        private TextBlock _txtThermGpuVal, _txtThermGpuStatus, _txtThermGpuSub;
        private TextBlock _txtThermSsdVal, _txtThermSsdStatus, _txtThermSsdSub;
        private TextBlock _txtThermFansVal, _txtThermFansSub;
        private ProgressBar _barThermCpu, _barThermGpu, _barThermSsd;
        private DataGrid _gridThermalSensors;

        private DataGrid _gridDashProcs, _gridAllProcs, _gridBackups;
        private ItemsControl _listTweaks, _listAppx;
        private TextBox _txtSearchTweaks, _txtDefenderFolders, _txtLogConsole;

        private Button _btnCatAll, _btnCatDell, _btnCatTel, _btnCatSvc, _btnCatStart, _btnCatGpu, _btnCatEco, _btnCatDev;

        [STAThread]
        public static int Main(string[] args)
        {
            bool selfTest = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase))
                        selfTest = true;
                }
            }

            try
            {
                AppController controller = new AppController();
                return controller.Run(selfTest);
            }
            catch (Exception ex)
            {
                if (selfTest)
                {
                    Console.Error.WriteLine("SELF-TEST FAILED: " + ex.ToString());
                    return 1;
                }
                MessageBox.Show("Erro fatal ao iniciar PROTech:\n\n" + ex.Message, "PROTech — Erro", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }

        private string LoadEmbeddedXaml()
        {
            Assembly asm = typeof(AppController).Assembly;
            string[] names = asm.GetManifestResourceNames();
            foreach (string n in names)
            {
                if (n.EndsWith("MainWindow.xaml", StringComparison.OrdinalIgnoreCase))
                {
                    using (Stream s = asm.GetManifestResourceStream(n))
                    using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                    {
                        return sr.ReadToEnd();
                    }
                }
            }
            string baseDir = Path.GetDirectoryName(asm.Location);
            string localPath = Path.Combine(baseDir ?? AppDomain.CurrentDomain.BaseDirectory, "src", "MainWindow.xaml");
            if (File.Exists(localPath)) return File.ReadAllText(localPath, Encoding.UTF8);
            throw new FileNotFoundException("MainWindow.xaml não encontrado nos recursos embutidos.");
        }

        public int Run(bool selfTest)
        {
            _engine = new OptimizationEngine();
            _engine.OnLog += AppendLog;

            _allTweaks = OptimizationCatalog.BuildCatalog();
            _filteredTweaks = new ObservableCollection<OptimizationItem>(_allTweaks);
            _appxItems = new ObservableCollection<AppxBloatItem>();

            string xaml = LoadEmbeddedXaml();
            _window = (Window)XamlReader.Parse(xaml);

            BindControls();
            LoadBrandAssets();
            InitSystemInfo();
            WireEvents();

            if (selfTest)
            {
                MemorySnapshot mem = NativeWin32.GetMemorySnapshot();
                List<ProcessSummary> procs = NativeWin32.GetTopProcesses(5);
                GpuSnapshot gpu = NativeWin32.QueryNvidiaGpu();
                ThermalSnapshot therm = HardwareSensors.PollAll(gpu);
                _engine.RefreshStatuses(_allTweaks);
                Console.WriteLine("SELF-TEST OK");
                Console.WriteLine("Catalog items: " + _allTweaks.Count);
                Console.WriteLine("RAM Total GB: " + mem.TotalGB.ToString("0.00") + " | Load: " + mem.LoadPercent + "%");
                Console.WriteLine("Thermal sensors detected: " + therm.Sensors.Count + (therm.HasGpuTemp ? (" | GPU=" + therm.GpuTempC + "C") : ""));
                Console.WriteLine("Top processes enumerated: " + procs.Count);
                Console.WriteLine("XAML Window Title: " + _window.Title);
                return 0;
            }

            _window.SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(_window).Handle;
                NativeWin32.EnableDarkTitleBar(hwnd);
            };

            _window.Activated += delegate
            {
                _windowActive = true;
                UpdateTelemetryInterval();
                PollTelemetryAsync();
            };
            _window.Deactivated += delegate
            {
                _windowActive = false;
                UpdateTelemetryInterval();
            };
            _window.StateChanged += delegate
            {
                if (_window.WindowState == WindowState.Minimized)
                {
                    if (_telemetryTimer != null) _telemetryTimer.Stop();
                    MinimizeToTray();
                }
                else
                {
                    _lastVisibleState = _window.WindowState;
                    if (_telemetryTimer != null && !_telemetryTimer.IsEnabled)
                    {
                        _telemetryTimer.Start();
                        PollTelemetryAsync(true);
                    }
                }
            };

            _window.Loaded += delegate
            {
                InitTrayIcon();
                StartTelemetry();
                RefreshEverythingAsync();
                CheckForUpdatesAsync(false);
            };

            _window.Closing += delegate
            {
                _exiting = true;
                DisposeTrayIcon();
                if (_telemetryTimer != null) _telemetryTimer.Stop();
                // Atualização baixada e não aplicada: instala ao fechar (sem reiniciar).
                if (_pendingUpdateExe != null)
                {
                    try { AutoUpdater.ApplyUpdate(_pendingUpdateExe, _pendingUpdateVersion); } catch { }
                    _pendingUpdateExe = null;
                }
                if (_cpuCounter != null)
                {
                    try { _cpuCounter.Dispose(); } catch { }
                }
            };

            Application app = new Application();
            app.Run(_window);
            return 0;
        }

        private T Find<T>(string name) where T : class
        {
            return _window.FindName(name) as T;
        }

        private void BindControls()
        {
            _navDashboard = Find<Button>("NavDashboard");
            _navThermals = Find<Button>("NavThermals");
            _navTweaks = Find<Button>("NavTweaks");
            _navProcesses = Find<Button>("NavProcesses");
            _navAppx = Find<Button>("NavAppx");
            _navDev = Find<Button>("NavDev");
            _navBackup = Find<Button>("NavBackup");

            _viewDashboard = Find<FrameworkElement>("ViewDashboard");
            _viewThermals = Find<FrameworkElement>("ViewThermals");
            _viewTweaks = Find<FrameworkElement>("ViewTweaks");
            _viewProcesses = Find<FrameworkElement>("ViewProcesses");
            _viewAppx = Find<FrameworkElement>("ViewAppx");
            _viewDev = Find<FrameworkElement>("ViewDev");
            _viewBackup = Find<FrameworkElement>("ViewBackup");

            _txtDashCpuTemp = Find<TextBlock>("TxtDashCpuTemp");
            _txtDashCpuTempStatus = Find<TextBlock>("TxtDashCpuTempStatus");
            _txtDashCpuFan = Find<TextBlock>("TxtDashCpuFan");
            _txtDashGpuTemp = Find<TextBlock>("TxtDashGpuTemp");
            _txtDashGpuTempStatus = Find<TextBlock>("TxtDashGpuTempStatus");
            _txtDashGpuFan = Find<TextBlock>("TxtDashGpuFan");
            _txtDashSsdTemp = Find<TextBlock>("TxtDashSsdTemp");
            _txtDashSsdTempStatus = Find<TextBlock>("TxtDashSsdTempStatus");
            _txtDashSsdInfo = Find<TextBlock>("TxtDashSsdInfo");
            _txtDashAcpiTemp = Find<TextBlock>("TxtDashAcpiTemp");
            _txtDashAcpiStatus = Find<TextBlock>("TxtDashAcpiStatus");
            _txtDashAcpiInfo = Find<TextBlock>("TxtDashAcpiInfo");

            _txtThermCpuVal = Find<TextBlock>("TxtThermCpuVal");
            _txtThermCpuStatus = Find<TextBlock>("TxtThermCpuStatus");
            _txtThermCpuSub = Find<TextBlock>("TxtThermCpuSub");
            _txtThermGpuVal = Find<TextBlock>("TxtThermGpuVal");
            _txtThermGpuStatus = Find<TextBlock>("TxtThermGpuStatus");
            _txtThermGpuSub = Find<TextBlock>("TxtThermGpuSub");
            _txtThermSsdVal = Find<TextBlock>("TxtThermSsdVal");
            _txtThermSsdStatus = Find<TextBlock>("TxtThermSsdStatus");
            _txtThermSsdSub = Find<TextBlock>("TxtThermSsdSub");
            _txtThermFansVal = Find<TextBlock>("TxtThermFansVal");
            _txtThermFansSub = Find<TextBlock>("TxtThermFansSub");
            _barThermCpu = Find<ProgressBar>("BarThermCpu");
            _barThermGpu = Find<ProgressBar>("BarThermGpu");
            _barThermSsd = Find<ProgressBar>("BarThermSsd");
            _gridThermalSensors = Find<DataGrid>("GridThermalSensors");

            _txtPageTitle = Find<TextBlock>("TxtPageTitle");
            _txtPageSubtitle = Find<TextBlock>("TxtPageSubtitle");
            _txtStatusFooter = Find<TextBlock>("TxtStatusFooter");
            _txtSidebarHw = Find<TextBlock>("TxtSidebarHw");
            _txtAdminBadge = Find<TextBlock>("TxtAdminBadge");
            _adminBadgeBorder = Find<Border>("AdminBadgeBorder");

            _txtCpuPercent = Find<TextBlock>("TxtCpuPercent");
            _txtCpuInfo = Find<TextBlock>("TxtCpuInfo");
            _txtRamPercent = Find<TextBlock>("TxtRamPercent");
            _txtRamDetail = Find<TextBlock>("TxtRamDetail");
            _txtGpuPercent = Find<TextBlock>("TxtGpuPercent");
            _txtGpuDetail = Find<TextBlock>("TxtGpuDetail");
            _txtDashSummary = Find<TextBlock>("TxtDashSummary");
            _txtOptimizedScore = Find<TextBlock>("TxtOptimizedScore");

            _barCpu = Find<ProgressBar>("BarCpu");
            _barRam = Find<ProgressBar>("BarRam");
            _barGpu = Find<ProgressBar>("BarGpu");

            _gridDashProcs = Find<DataGrid>("GridDashProcs");
            _gridAllProcs = Find<DataGrid>("GridAllProcs");
            _gridBackups = Find<DataGrid>("GridBackups");

            _listTweaks = Find<ItemsControl>("ListTweaks");
            _listAppx = Find<ItemsControl>("ListAppx");
            _txtSearchTweaks = Find<TextBox>("TxtSearchTweaks");
            _txtDefenderFolders = Find<TextBox>("TxtDefenderFolders");
            _txtLogConsole = Find<TextBox>("TxtLogConsole");

            _btnCatAll = Find<Button>("BtnCatAll");
            _btnCatDell = Find<Button>("BtnCatDell");
            _btnCatTel = Find<Button>("BtnCatTel");
            _btnCatSvc = Find<Button>("BtnCatSvc");
            _btnCatStart = Find<Button>("BtnCatStart");
            _btnCatGpu = Find<Button>("BtnCatGpu");
            _btnCatEco = Find<Button>("BtnCatEco");
            _btnCatDev = Find<Button>("BtnCatDev");

            _listTweaks.ItemsSource = _filteredTweaks;
            _listAppx.ItemsSource = _appxItems;
        }

        private void LoadBrandAssets()
        {
            try
            {
                Assembly asm = typeof(AppController).Assembly;
                string[] names = asm.GetManifestResourceNames();
                foreach (string n in names)
                {
                    if (n.EndsWith("PROTech.png", StringComparison.OrdinalIgnoreCase))
                    {
                        using (Stream s = asm.GetManifestResourceStream(n))
                        {
                            if (s != null)
                            {
                                BitmapImage bmp = new BitmapImage();
                                bmp.BeginInit();
                                bmp.CacheOption = BitmapCacheOption.OnLoad;
                                bmp.StreamSource = s;
                                bmp.EndInit();
                                bmp.Freeze();

                                Image imgLogo = Find<Image>("ImgSidebarLogo");
                                if (imgLogo != null) imgLogo.Source = bmp;
                                _window.Icon = bmp;
                            }
                        }
                        break;
                    }
                }
            }
            catch { }
        }

        private void InitSystemInfo()
        {
            bool isAdmin = NativeWin32.IsAdministrator();
            if (!isAdmin)
            {
                _txtAdminBadge.Text = "⚠ Modo Limitado (Sem Admin)";
                _txtAdminBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FDE68A"));
                _adminBadgeBorder.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#78350F"));
            }

            string cpuName = "Intel/AMD Processor";
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    if (k != null)
                    {
                        object val = k.GetValue("ProcessorNameString");
                        if (val != null) cpuName = val.ToString().Trim();
                    }
                }
            }
            catch { }

            MemorySnapshot mem = NativeWin32.GetMemorySnapshot();
            _txtCpuInfo.Text = string.Format("{0} ({1} threads)", cpuName, Environment.ProcessorCount);
            _txtSidebarHw.Text = string.Format("{0}\n{1} threads • {2:0.0} GB RAM", Environment.MachineName, Environment.ProcessorCount, mem.TotalGB);

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            _txtDefenderFolders.Text = string.Join(Environment.NewLine, new string[]
            {
                Path.Combine(userProfile, "source"),
                Path.Combine(userProfile, "projects"),
                Path.Combine(userProfile, ".nuget"),
                Path.Combine(userProfile, ".m2"),
                Path.Combine(userProfile, "AppData", "Roaming", "npm"),
                Path.Combine(userProfile, "AppData", "Local", "npm-cache"),
                @"C:\dev",
                @"C:\Projects"
            });

            TextBlock verFooter = Find<TextBlock>("TxtVersionFooter");
            if (verFooter != null)
                verFooter.Text = string.Format("PROTech v{0}{1} • Developed by Carlos Batista", AutoUpdater.CurrentVersionText, AutoUpdater.IsDevBuild ? " (dev)" : "");
            AppendLog("[INIT] PROTech v" + AutoUpdater.CurrentVersionText + " (Developed by Carlos Batista) iniciado. Privilegios Admin: " + (isAdmin ? "SIM" : "NAO"));
        }

        private void WireEvents()
        {
            // Navigation
            _navDashboard.Click += delegate { SwitchTab("Dashboard"); };
            _navThermals.Click += delegate { SwitchTab("Thermals"); PollTelemetryAsync(true); };
            _navTweaks.Click += delegate { SwitchTab("Tweaks"); };
            _navProcesses.Click += delegate { SwitchTab("Processes"); RefreshProcessesAsync(); };
            _navAppx.Click += delegate
            {
                SwitchTab("Appx");
                if (_appxItems.Count == 0) ScanAppxAsync();
            };
            _navDev.Click += delegate { SwitchTab("Dev"); };
            _navBackup.Click += delegate { SwitchTab("Backup"); RefreshBackups(); };

            // Thermals buttons
            Find<Button>("BtnDashOpenThermals").Click += delegate { SwitchTab("Thermals"); PollTelemetryAsync(true); };
            Find<Button>("BtnThermRefresh").Click += delegate { PollTelemetryAsync(true); };
            Find<Button>("BtnThermResetMinMax").Click += delegate
            {
                HardwareSensors.ResetMinMax();
                PollTelemetryAsync();
                SetFooter("Mínimas e máximas de temperatura zeradas.");
            };

            // Top bar quick actions
            Find<Button>("BtnTopTrimRam").Click += delegate { TrimRamAsync(); };
            Find<Button>("BtnTopApplySafe").Click += delegate { ApplySafeProfile(); };

            // Dashboard buttons
            Find<Button>("BtnDashRestorePoint").Click += delegate { CreateRestorePointAsync(); };
            Find<Button>("BtnDashCleanTemp").Click += delegate { CleanTempAsync(); };
            Find<Button>("BtnDashGoTweaks").Click += delegate { SwitchTab("Tweaks"); };
            Find<Button>("BtnDashRefreshProcs").Click += delegate { RefreshProcessesAsync(); };

            // Category Filters
            _btnCatAll.Click += delegate { SetCategory("Todas"); };
            _btnCatDell.Click += delegate { SetCategory("Dell & OEM"); };
            _btnCatTel.Click += delegate { SetCategory("Telemetria & IA"); };
            _btnCatSvc.Click += delegate { SetCategory("Serviços"); };
            _btnCatStart.Click += delegate { SetCategory("Inicialização"); };
            _btnCatGpu.Click += delegate { SetCategory("GPU & Energia"); };
            _btnCatEco.Click += delegate { SetCategory("Eco & Térmico"); };
            _btnCatDev.Click += delegate { SetCategory("Perfil Dev"); };
            _txtSearchTweaks.TextChanged += delegate { ApplyTweakFilter(); };

            // Tweaks actions
            Find<Button>("BtnSelectRecommended").Click += delegate
            {
                foreach (OptimizationItem it in _allTweaks) it.IsSelected = it.RecommendedDefault;
                SetFooter("Marcadas apenas otimizações Seguras e Recomendadas para Desenvolvedores.");
            };
            Find<Button>("BtnSelectEco").Click += delegate
            {
                // Recomendados + itens Eco; nunca itens que se opõem ao Modo Eco.
                foreach (OptimizationItem it in _allTweaks)
                    it.IsSelected = (it.RecommendedDefault || it.EcoPreset) && !ConflictsWithEco(it);
                SetCategory("Eco & Térmico");
                SetFooter("Modo Eco marcado: menos carga, calor e consumo. Revise o item 'Desativar Turbo Boost' antes de aplicar.");
            };
            Find<Button>("BtnSelectNone").Click += delegate
            {
                foreach (OptimizationItem it in _allTweaks) it.IsSelected = false;
                SetFooter("Seleção limpa.");
            };
            Find<Button>("BtnRefreshStatuses").Click += delegate { RefreshEverythingAsync(); };
            Find<Button>("BtnApplySelected").Click += delegate { ApplySelectedTweaks(); };

            // Processes actions
            Find<Button>("BtnProcTrimRam").Click += delegate { TrimRamAsync(); };
            Find<Button>("BtnProcRefresh").Click += delegate { RefreshProcessesAsync(); };
            Find<Button>("BtnProcKillSelected").Click += delegate { KillSelectedProcess(); };

            // Appx actions
            Find<Button>("BtnScanAppx").Click += delegate { ScanAppxAsync(); };
            Find<Button>("BtnRemoveAppx").Click += delegate { RemoveSelectedAppxAsync(); };

            // Dev Defender exclusions
            Find<Button>("BtnApplyDefenderExcl").Click += delegate { ApplyDefenderExclusionsAsync(); };

            // Backup & Logs
            Find<Button>("BtnBackupRestorePoint").Click += delegate { CreateRestorePointAsync(); };
            Find<Button>("BtnRestoreSelectedBackup").Click += delegate { RestoreSelectedBackupAsync(); };
            Find<Button>("BtnClearLog").Click += delegate { _txtLogConsole.Clear(); };
            Find<Button>("BtnCheckUpdates").Click += delegate { CheckForUpdatesAsync(true); };
        }

        private void SwitchTab(string tab)
        {
            bool needsSensorRefresh = tab != _currentTab && (tab == "Dashboard" || tab == "Thermals");
            _currentTab = tab;
            if (needsSensorRefresh && _telemetryTimer != null) PollTelemetryAsync(true);
            _viewDashboard.Visibility = (tab == "Dashboard") ? Visibility.Visible : Visibility.Collapsed;
            _viewThermals.Visibility = (tab == "Thermals") ? Visibility.Visible : Visibility.Collapsed;
            _viewTweaks.Visibility = (tab == "Tweaks") ? Visibility.Visible : Visibility.Collapsed;
            _viewProcesses.Visibility = (tab == "Processes") ? Visibility.Visible : Visibility.Collapsed;
            _viewAppx.Visibility = (tab == "Appx") ? Visibility.Visible : Visibility.Collapsed;
            _viewDev.Visibility = (tab == "Dev") ? Visibility.Visible : Visibility.Collapsed;
            _viewBackup.Visibility = (tab == "Backup") ? Visibility.Visible : Visibility.Collapsed;

            Button[] allNavs = new Button[] { _navDashboard, _navThermals, _navTweaks, _navProcesses, _navAppx, _navDev, _navBackup };
            foreach (Button b in allNavs)
            {
                b.Background = Brushes.Transparent;
                b.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#CBD5E1"));
            }

            Button active = _navDashboard;
            if (tab == "Dashboard")
            {
                active = _navDashboard;
                _txtPageTitle.Text = "Dashboard & Monitor em Tempo Real";
                _txtPageSubtitle.Text = "Monitore CPU, Memória RAM, GPU NVIDIA RTX e temperaturas de hardware com 1 clique.";
            }
            else if (tab == "Thermals")
            {
                active = _navThermals;
                _txtPageTitle.Text = "Temperaturas de Hardware & Sensores Térmicos";
                _txtPageSubtitle.Text = "Acompanhe CPU, GPU RTX, SSD NVMe, ventoinhas (RPM) e zonas térmicas ACPI em tempo real.";
            }
            else if (tab == "Tweaks")
            {
                active = _navTweaks;
                _txtPageTitle.Text = "Otimizações do Sistema (Dell G15 + Windows 11 Dev)";
                _txtPageSubtitle.Text = "Marque os ajustes desejados. Todo ajuste gera um Snapshot JSON de reversão antes de aplicar.";
            }
            else if (tab == "Processes")
            {
                active = _navProcesses;
                _txtPageTitle.Text = "Memória RAM & Gerenciador de Processos";
                _txtPageSubtitle.Text = "Purgue memória Standby, reduza Working Set e encerre bloatwares sem tocar em processos protegidos.";
            }
            else if (tab == "Appx")
            {
                active = _navAppx;
                _txtPageTitle.Text = "Removedor de Apps UWP (Bloatware Pré-Instalado)";
                _txtPageSubtitle.Text = "Desinstale apps promocionais, Xbox Overlays e Widgets WebExperience sem quebrar a Microsoft Store.";
            }
            else if (tab == "Dev")
            {
                active = _navDev;
                _txtPageTitle.Text = "Perfil Desenvolvedor & Exclusões Defender";
                _txtPageSubtitle.Text = "Acelere compilações mantendo o Microsoft Defender 100% ativo e configure a GPU híbrida.";
            }
            else if (tab == "Backup")
            {
                active = _navBackup;
                _txtPageTitle.Text = "Backups Automáticos, Restauração & Logs";
                _txtPageSubtitle.Text = "Reverta qualquer alteração aplicada com 1 clique ou crie um Ponto de Restauração nativo do Windows.";
            }

            active.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E293B"));
            active.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#38BDF8"));
        }

        private void SetCategory(string cat)
        {
            _activeCategory = cat;
            Button[] catBtns = new Button[] { _btnCatAll, _btnCatDell, _btnCatTel, _btnCatSvc, _btnCatStart, _btnCatGpu, _btnCatEco, _btnCatDev };
            string[] catNames = new string[] { "Todas", "Dell & OEM", "Telemetria & IA", "Serviços", "Inicialização", "GPU & Energia", "Eco & Térmico", "Perfil Dev" };

            Style primary = (Style)_window.FindResource("PrimaryBtn");
            Style secondary = (Style)_window.FindResource("SecondaryBtn");
            for (int i = 0; i < catBtns.Length; i++)
            {
                catBtns[i].Style = (catNames[i] == cat) ? primary : secondary;
            }
            ApplyTweakFilter();
        }

        private void ApplyTweakFilter()
        {
            string q = (_txtSearchTweaks.Text ?? "").Trim();
            _filteredTweaks.Clear();
            foreach (OptimizationItem item in _allTweaks)
            {
                bool catMatch = (_activeCategory == "Todas" || string.Equals(item.Category, _activeCategory, StringComparison.OrdinalIgnoreCase));
                bool searchMatch = string.IsNullOrEmpty(q) ||
                    item.Title.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    item.Description.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    item.Category.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                if (catMatch && searchMatch)
                {
                    _filteredTweaks.Add(item);
                }
            }
        }

        // =========================================================================
        // REAL-TIME TELEMETRY (CPU / RAM / NVIDIA GPU)
        // =========================================================================
        private void StartTelemetry()
        {
            try
            {
                _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                _cpuCounter.NextValue(); // prime
            }
            catch { }

            // Prioridade Background: os ticks do monitor nunca competem com a UI.
            _telemetryTimer = new DispatcherTimer(DispatcherPriority.Background);
            _telemetryTimer.Tick += delegate { PollTelemetryAsync(); };
            UpdateTelemetryInterval();
            _telemetryTimer.Start();
            PollTelemetryAsync(true);
        }

        private void UpdateTelemetryInterval()
        {
            if (_telemetryTimer == null) return;
            _telemetryTimer.Interval = TimeSpan.FromSeconds(_windowActive ? FastTickSec : BackgroundTickSec);
        }

        private bool ShouldPollSensors(bool force)
        {
            if (_currentTab != "Dashboard" && _currentTab != "Thermals") return false;
            if (force) return true;
            double interval = (_currentTab == "Thermals") ? ThermalTabSensorSec : SensorIntervalSec;
            if (NativeWin32.IsOnBattery()) interval = Math.Max(interval, BatterySensorSec);
            return (DateTime.UtcNow - _lastSensorPoll).TotalSeconds >= interval;
        }

        private void PollTelemetryAsync()
        {
            PollTelemetryAsync(false);
        }

        private void PollTelemetryAsync(bool forceSensors)
        {
            if (_telemetryBusy) return;
            if (_window != null && _window.WindowState == WindowState.Minimized) return;
            _telemetryBusy = true;
            bool pollSensors = ShouldPollSensors(forceSensors);
            if (pollSensors) _lastSensorPoll = DateTime.UtcNow;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    float cpuVal = 0;
                    if (_cpuCounter != null)
                    {
                        try { cpuVal = _cpuCounter.NextValue(); } catch { }
                    }
                    if (cpuVal < 0) cpuVal = 0;
                    if (cpuVal > 100) cpuVal = 100;

                    MemorySnapshot mem = NativeWin32.GetMemorySnapshot();
                    GpuSnapshot gpu = pollSensors ? NativeWin32.QueryNvidiaGpu() : null;
                    ThermalSnapshot therm = pollSensors ? HardwareSensors.PollAll(gpu) : null;

                    _window.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _txtCpuPercent.Text = string.Format("{0:0}%", cpuVal);
                        _barCpu.Value = cpuVal;

                        _txtRamPercent.Text = string.Format("{0}%", mem.LoadPercent);
                        _barRam.Value = mem.LoadPercent;
                        _txtRamDetail.Text = string.Format("Em uso: {0:0.0} GB / Livre: {1:0.0} GB (Total {2:0.0} GB)", mem.UsedGB, mem.FreeGB, mem.TotalGB);

                        if (gpu == null)
                        {
                            // Sem nova leitura neste ciclo: mantém os últimos valores exibidos.
                        }
                        else if (gpu.Available)
                        {
                            _txtGpuPercent.Text = string.Format("{0}%", gpu.GpuUtilPercent);
                            _barGpu.Value = gpu.GpuUtilPercent;
                            _txtGpuDetail.Text = string.Format("{0} • VRAM {1}/{2} MB • {3}°C • {4}", gpu.Name, gpu.VramUsedMB, gpu.VramTotalMB, gpu.TempC, gpu.PowerWatts);
                        }
                        else
                        {
                            _txtGpuPercent.Text = "N/A";
                            _barGpu.Value = 0;
                            _txtGpuDetail.Text = "GPU NVIDIA não detectada ou nvidia-smi indisponível";
                        }

                        UpdateThermalUI(therm);
                    }));
                }
                finally
                {
                    _telemetryBusy = false;
                }
            });
        }

        private void UpdateThermalUI(ThermalSnapshot therm)
        {
            if (therm == null) return;

            // CPU Temperature
            if (therm.HasCpuTemp)
            {
                string st = HardwareSensors.GetTempStatus(therm.CpuTempC, false);
                Brush br = new SolidColorBrush((Color)ColorConverter.ConvertFromString(HardwareSensors.GetTempColor(therm.CpuTempC, false)));
                string txt = string.Format("{0:0.0} °C", therm.CpuTempC);
                _txtDashCpuTemp.Text = txt;
                _txtDashCpuTemp.Foreground = br;
                _txtDashCpuTempStatus.Text = st;
                _txtDashCpuTempStatus.Foreground = br;
                _txtDashCpuFan.Text = therm.HasFans ? string.Format("Fan CPU: {0} RPM • {1}", therm.CpuFanRpm, therm.CpuTempSource) : ("Fonte: " + therm.CpuTempSource);

                _txtThermCpuVal.Text = txt;
                _txtThermCpuVal.Foreground = br;
                _txtThermCpuStatus.Text = st;
                _txtThermCpuStatus.Foreground = br;
                _barThermCpu.Value = Math.Min(105, therm.CpuTempC);
                _barThermCpu.Foreground = br;
                _txtThermCpuSub.Text = _txtDashCpuFan.Text;
            }
            else
            {
                _txtDashCpuTemp.Text = "N/D";
                _txtDashCpuTempStatus.Text = "ADMIN";
                _txtDashCpuFan.Text = "Execute como Admin (BIOS WMI)";
                _txtThermCpuVal.Text = "N/D";
                _txtThermCpuSub.Text = "Sensor CPU requer privilégios Admin";
            }

            // GPU Temperature
            if (therm.HasGpuTemp)
            {
                string st = HardwareSensors.GetTempStatus(therm.GpuTempC, false);
                Brush br = new SolidColorBrush((Color)ColorConverter.ConvertFromString(HardwareSensors.GetTempColor(therm.GpuTempC, false)));
                string txt = string.Format("{0:0.0} °C", therm.GpuTempC);
                _txtDashGpuTemp.Text = txt;
                _txtDashGpuTemp.Foreground = br;
                _txtDashGpuTempStatus.Text = st;
                _txtDashGpuTempStatus.Foreground = br;
                _txtDashGpuFan.Text = therm.HasFans ? string.Format("Fan GPU: {0} RPM • {1}", therm.GpuFanRpm, therm.GpuInfo) : therm.GpuInfo;

                _txtThermGpuVal.Text = txt;
                _txtThermGpuVal.Foreground = br;
                _txtThermGpuStatus.Text = st;
                _txtThermGpuStatus.Foreground = br;
                _barThermGpu.Value = Math.Min(100, therm.GpuTempC);
                _barThermGpu.Foreground = br;
                _txtThermGpuSub.Text = _txtDashGpuFan.Text;
            }
            else
            {
                _txtDashGpuTemp.Text = "N/D";
                _txtDashGpuTempStatus.Text = "--";
                _txtThermGpuVal.Text = "N/D";
            }

            // SSD NVMe Temperature
            if (therm.HasSsdTemp)
            {
                string st = HardwareSensors.GetTempStatus(therm.SsdTempC, true);
                Brush br = new SolidColorBrush((Color)ColorConverter.ConvertFromString(HardwareSensors.GetTempColor(therm.SsdTempC, true)));
                string txt = string.Format("{0:0.0} °C", therm.SsdTempC);
                _txtDashSsdTemp.Text = txt;
                _txtDashSsdTemp.Foreground = br;
                _txtDashSsdTempStatus.Text = st;
                _txtDashSsdTempStatus.Foreground = br;
                _txtDashSsdInfo.Text = therm.SsdExtra;

                _txtThermSsdVal.Text = txt;
                _txtThermSsdVal.Foreground = br;
                _txtThermSsdStatus.Text = st;
                _txtThermSsdStatus.Foreground = br;
                _barThermSsd.Value = Math.Min(85, therm.SsdTempC);
                _barThermSsd.Foreground = br;
                _txtThermSsdSub.Text = therm.SsdExtra;
            }
            else
            {
                _txtDashSsdTemp.Text = "N/D";
                _txtDashSsdTempStatus.Text = "ADMIN";
                _txtDashSsdInfo.Text = "NVMe SMART requer Admin";
                _txtThermSsdVal.Text = "N/D";
                _txtThermSsdSub.Text = "Execute como Admin para ler NVMe";
            }

            // ACPI / System & Fans
            if (therm.HasAcpiTemp)
            {
                string st = HardwareSensors.GetTempStatus(therm.AcpiTempC, false);
                Brush br = new SolidColorBrush((Color)ColorConverter.ConvertFromString(HardwareSensors.GetTempColor(therm.AcpiTempC, false)));
                _txtDashAcpiTemp.Text = string.Format("{0:0.0} °C", therm.AcpiTempC);
                _txtDashAcpiTemp.Foreground = br;
                _txtDashAcpiStatus.Text = st;
                _txtDashAcpiStatus.Foreground = br;
                _txtDashAcpiInfo.Text = therm.AcpiInfo;
            }
            else
            {
                _txtDashAcpiTemp.Text = therm.HasFans ? string.Format("{0} RPM", therm.CpuFanRpm) : "N/D";
                _txtDashAcpiStatus.Text = therm.HasFans ? "FANS" : "--";
                _txtDashAcpiInfo.Text = therm.HasFans ? string.Format("CPU {0} / GPU {1} RPM", therm.CpuFanRpm, therm.GpuFanRpm) : "Sem zona ACPI adicional";
            }

            if (therm.HasFans)
            {
                _txtThermFansVal.Text = string.Format("{0} RPM", therm.CpuFanRpm);
                _txtThermFansSub.Text = string.Format("CPU Fan: {0} RPM\nGPU Fan: {1} RPM", therm.CpuFanRpm, therm.GpuFanRpm);
            }
            else
            {
                _txtThermFansVal.Text = "Auto BIOS";
                _txtThermFansSub.Text = "Disponível via Dell BIOS WMI (modo Admin)";
            }

            _gridThermalSensors.ItemsSource = therm.Sensors;
        }

        // =========================================================================
        // BACKGROUND OPERATIONS
        // =========================================================================
        private void RefreshEverythingAsync()
        {
            SetFooter("Escaneando status atual dos serviços, registro, tarefas e processos...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                _engine.RefreshStatuses(_allTweaks);
                List<ProcessSummary> procs = NativeWin32.GetTopProcesses(35);
                List<BackupListItem> backups = _engine.ListBackups();

                int optimized = 0;
                int pendingSafe = 0;
                foreach (OptimizationItem it in _allTweaks)
                {
                    if (it.LiveStatus == "OTIMIZADO" || it.LiveStatus == "NÃO INSTALADO") optimized++;
                    else if (it.RecommendedDefault) pendingSafe++;
                }

                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _gridDashProcs.ItemsSource = procs.Count > 12 ? procs.GetRange(0, 12) : procs;
                    _gridAllProcs.ItemsSource = procs;
                    _gridBackups.ItemsSource = backups;
                    _txtOptimizedScore.Text = string.Format("{0} / {1}", optimized, _allTweaks.Count);
                    if (pendingSafe > 0)
                    {
                        _txtDashSummary.Text = string.Format("Foram detectadas {0} otimizações SEGURAS pendentes (bloatware Dell, telemetria, GameDVR, Edge/Chrome em segundo plano, OneDrive auto-start e NTFS Dev). Clique em 'Aplicar Perfil Dev Seguro' para otimizar com backup automático.", pendingSafe);
                    }
                    else
                    {
                        _txtDashSummary.Text = "Excelente! Todas as otimizações recomendadas do perfil Dev Seguro já estão aplicadas neste sistema.";
                    }
                    SetFooter("Análise concluída. Pronto.");
                }));
            });
        }

        private void RefreshProcessesAsync()
        {
            SetFooter("Atualizando lista de processos...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<ProcessSummary> procs = NativeWin32.GetTopProcesses(40);
                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _gridDashProcs.ItemsSource = procs.Count > 12 ? procs.GetRange(0, 12) : procs;
                    _gridAllProcs.ItemsSource = procs;
                    SetFooter("Processos atualizados.");
                }));
            });
        }

        private void RefreshBackups()
        {
            _gridBackups.ItemsSource = _engine.ListBackups();
        }

        private void ApplySafeProfile()
        {
            if (_isBusy) return;
            List<OptimizationItem> safeItems = new List<OptimizationItem>();
            foreach (OptimizationItem it in _allTweaks)
            {
                if (it.RecommendedDefault)
                {
                    it.IsSelected = true;
                    safeItems.Add(it);
                }
            }

            MessageBoxResult confirm = MessageBox.Show(
                string.Format("Deseja aplicar o Perfil Dev Seguro ({0} otimizações seguras)?\n\n• Um snapshot JSON completo de reversão será salvo antes.\n• Suas ferramentas Dev (VS Code, Antigravity, Claude, TOTVS WebAgent, FortiClient, Java, Defender) NÃO serão afetadas.", safeItems.Count),
                "Confirmar Perfil Dev Seguro",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;
            RunApplyWorker(safeItems);
        }

        private void ApplySelectedTweaks()
        {
            if (_isBusy) return;
            List<OptimizationItem> selected = new List<OptimizationItem>();
            bool hasAdvanced = false;
            foreach (OptimizationItem it in _allTweaks)
            {
                if (it.IsSelected)
                {
                    selected.Add(it);
                    if (it.RiskLevel == "Avançado") hasAdvanced = true;
                }
            }

            if (selected.Count == 0)
            {
                MessageBox.Show("Selecione pelo menos uma otimização na lista.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string conflict = FindSelectedConflict(selected);
            if (conflict != null)
            {
                MessageBox.Show(conflict, "Otimizações Conflitantes", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string extraWarn = hasAdvanced ? "\n\nATENÇÃO: Você marcou item(ns) de nível AVANÇADO (ex: HVCI). Revise antes de confirmar." : "";
            MessageBoxResult confirm = MessageBox.Show(
                string.Format("Aplicar {0} otimização(ões) selecionada(s)?\n\nUm backup automático será salvo em 'backups\\' para reversão em 1 clique.{1}", selected.Count, extraWarn),
                "Confirmar Otimizações",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;
            RunApplyWorker(selected);
        }

        // =========================================================================
        // BANDEJA DO SISTEMA (SYSTEM TRAY)
        // =========================================================================
        private void InitTrayIcon()
        {
            if (_trayIcon != null) return;
            try
            {
                _trayIcon = new System.Windows.Forms.NotifyIcon();
                try { _trayIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(AutoUpdater.CurrentExePath); }
                catch { _trayIcon.Icon = System.Drawing.SystemIcons.Application; }
                _trayIcon.Text = "PROTech v" + AutoUpdater.CurrentVersionText;

                System.Windows.Forms.ContextMenuStrip menu = new System.Windows.Forms.ContextMenuStrip();
                System.Windows.Forms.ToolStripMenuItem open = new System.Windows.Forms.ToolStripMenuItem("Abrir PROTech");
                open.Font = new System.Drawing.Font(open.Font, System.Drawing.FontStyle.Bold);
                open.Click += delegate { RestoreFromTray(); };
                menu.Items.Add(open);
                menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                menu.Items.Add("Liberar Memória RAM", null, delegate { TrayPurgeRam(); });
                menu.Items.Add("Verificar Atualizações", null, delegate { RestoreFromTray(); CheckForUpdatesAsync(true); });
                menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                menu.Items.Add("Sair", null, delegate { _window.Dispatcher.BeginInvoke(new Action(delegate { _window.Close(); })); });
                _trayIcon.ContextMenuStrip = menu;

                _trayIcon.MouseClick += delegate(object s, System.Windows.Forms.MouseEventArgs e)
                {
                    if (e.Button == System.Windows.Forms.MouseButtons.Left) RestoreFromTray();
                };
                _trayIcon.BalloonTipClicked += delegate { RestoreFromTray(); };
                _trayIcon.Visible = false;
            }
            catch (Exception ex)
            {
                _trayIcon = null;
                AppendLog("[TRAY] Bandeja indisponível: " + ex.Message);
            }
        }

        private void MinimizeToTray()
        {
            if (_trayIcon == null || _exiting) return;
            _window.ShowInTaskbar = false;
            _window.Hide();
            _trayIcon.Visible = true;
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                _trayIcon.ShowBalloonTip(3000, "PROTech continua em execução",
                    "Ele está na bandeja, ao lado do relógio. Clique no ícone para abrir ou com o botão direito para mais opções.",
                    System.Windows.Forms.ToolTipIcon.Info);
            }
        }

        private void RestoreFromTray()
        {
            _window.Dispatcher.BeginInvoke(new Action(delegate
            {
                _window.Show();
                _window.ShowInTaskbar = true;
                if (_window.WindowState == WindowState.Minimized) _window.WindowState = _lastVisibleState;
                _window.Activate();
                if (_trayIcon != null) _trayIcon.Visible = false;
            }));
        }

        private void TrayPurgeRam()
        {
            if (_isBusy) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg;
                try
                {
                    double freed;
                    msg = NativeWin32.PurgeStandbyAndWorkingSets(out freed);
                }
                catch (Exception ex) { msg = "Falha ao liberar memória: " + ex.Message; }
                AppendLog("[TRAY] " + msg);
                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_trayIcon != null && _trayIcon.Visible)
                        _trayIcon.ShowBalloonTip(3000, "PROTech — Memória RAM", msg, System.Windows.Forms.ToolTipIcon.Info);
                }));
            });
        }

        private void DisposeTrayIcon()
        {
            if (_trayIcon == null) return;
            try
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            catch { }
            _trayIcon = null;
        }

        // =========================================================================
        // ATUALIZAÇÃO AUTOMÁTICA (GITHUB RELEASES)
        // =========================================================================
        private void CheckForUpdatesAsync(bool manual)
        {
            if (_updateChecking) return;
            if (_pendingUpdateExe != null)
            {
                if (manual) PromptInstallUpdate();
                return;
            }
            _updateChecking = true;
            if (manual) SetFooter("Verificando atualizações...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (!manual) Thread.Sleep(5000); // não disputa recursos com a abertura do app
                    AutoUpdater.CleanupPreviousVersion();

                    if (AutoUpdater.IsDevBuild)
                    {
                        UiNotifyUpdate(manual, "[UPDATE] Build de desenvolvimento (v0.0.0): atualização automática desativada.",
                            "Esta é uma build local de desenvolvimento.\nA atualização automática só funciona nas versões publicadas nas Releases do GitHub.");
                        return;
                    }

                    UpdateInfo info = AutoUpdater.CheckForUpdate();
                    if (info == null)
                    {
                        UiNotifyUpdate(manual, "[UPDATE] PROTech v" + AutoUpdater.CurrentVersionText + " já é a versão mais recente.",
                            "Você já está na versão mais recente (v" + AutoUpdater.CurrentVersionText + ").");
                        return;
                    }

                    AppendLogSafe(string.Format("[UPDATE] Nova versão {0} encontrada. Baixando e validando SHA-256...", info.Tag));
                    string exe = AutoUpdater.DownloadAndVerify(info);
                    _pendingUpdateExe = exe;
                    _pendingUpdateVersion = info.Version;
                    AppendLogSafe("[UPDATE] Download verificado. Pronto para instalar v" + AutoUpdater.ToText(info.Version) + ".");
                    _window.Dispatcher.BeginInvoke(new Action(PromptInstallUpdate));
                }
                catch (Exception ex)
                {
                    UiNotifyUpdate(manual, "[UPDATE] Falha ao verificar atualizações: " + ex.Message,
                        "Não foi possível verificar atualizações:\n" + ex.Message);
                }
                finally
                {
                    _updateChecking = false;
                }
            });
        }

        private void UiNotifyUpdate(bool manual, string logLine, string dialogText)
        {
            AppendLogSafe(logLine);
            if (!manual) return;
            _window.Dispatcher.BeginInvoke(new Action(delegate
            {
                SetFooter("Pronto.");
                MessageBox.Show(dialogText, "PROTech — Atualizações", MessageBoxButton.OK, MessageBoxImage.Information);
            }));
        }

        private void AppendLogSafe(string line)
        {
            string stamped = string.Format("[{0}] {1}", DateTime.Now.ToString("HH:mm:ss"), line);
            _window.Dispatcher.BeginInvoke(new Action(delegate { AppendLog(stamped); }));
        }

        private void PromptInstallUpdate()
        {
            if (_pendingUpdateExe == null) return;
            string ver = AutoUpdater.ToText(_pendingUpdateVersion);

            if (_isBusy)
            {
                SetFooter("PROTech v" + ver + " baixado. Será instalado ao fechar o app.");
                return;
            }

            // Na bandeja: avisa com balão em vez de abrir uma caixa de diálogo.
            if (!_window.IsVisible && _trayIcon != null && _trayIcon.Visible)
            {
                _trayIcon.ShowBalloonTip(5000, "PROTech v" + ver + " disponível",
                    "Atualização baixada e verificada. Será instalada ao sair; ou abra o PROTech > Verificar Atualizações para instalar agora.",
                    System.Windows.Forms.ToolTipIcon.Info);
                return;
            }

            MessageBoxResult r = MessageBox.Show(
                string.Format("Nova versão do PROTech disponível: v{0} (atual: v{1}).\n\nO download já foi feito e verificado.\nInstalar agora e reiniciar o app?\n\n(Se escolher Não, a atualização será instalada automaticamente ao fechar o PROTech.)", ver, AutoUpdater.CurrentVersionText),
                "PROTech — Atualização Disponível", MessageBoxButton.YesNo, MessageBoxImage.Information);

            if (r != MessageBoxResult.Yes)
            {
                SetFooter("PROTech v" + ver + " será instalado ao fechar o app.");
                return;
            }

            try
            {
                AutoUpdater.ApplyUpdate(_pendingUpdateExe, _pendingUpdateVersion);
                _pendingUpdateExe = null;
                AutoUpdater.RestartApp();
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha ao instalar a atualização:\n" + ex.Message, "PROTech — Atualização", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool ConflictsWithEco(OptimizationItem item)
        {
            foreach (OptimizationItem other in _allTweaks)
            {
                if (!other.EcoPreset) continue;
                if (item.ConflictsWith.Contains(other.Id) || other.ConflictsWith.Contains(item.Id)) return true;
            }
            return false;
        }

        private string FindSelectedConflict(List<OptimizationItem> selected)
        {
            foreach (OptimizationItem a in selected)
            {
                foreach (OptimizationItem b in selected)
                {
                    if (a != b && a.ConflictsWith.Contains(b.Id))
                    {
                        return string.Format("Os itens abaixo têm efeitos opostos e não podem ser aplicados juntos:\n\n• {0}\n• {1}\n\nDesmarque um deles.", a.Title, b.Title);
                    }
                }
            }
            return null;
        }

        private void RunApplyWorker(List<OptimizationItem> items)
        {
            _isBusy = true;
            SetFooter("Aplicando otimizações e salvando backup automático...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string result = _engine.ApplyOptimizations(items);
                double freedMB;
                string ramMsg = NativeWin32.PurgeStandbyAndWorkingSets(out freedMB);
                AppendLog("[RAM] " + ramMsg);

                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    RefreshEverythingAsync();
                    MessageBox.Show(result + "\n\n" + ramMsg + "\n\nDica: Reinicie o Windows para aplicar por completo ajustes de HAGS/DWM e inicialização.", "Otimização Concluída", MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            });
        }

        private void TrimRamAsync()
        {
            if (_isBusy) return;
            _isBusy = true;
            SetFooter("Otimizando Working Set e purgando Standby Memory List...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                double freed;
                string msg = NativeWin32.PurgeStandbyAndWorkingSets(out freed);
                AppendLog("[RAM] " + msg);
                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    SetFooter(msg);
                    PollTelemetryAsync();
                    RefreshProcessesAsync();
                    MessageBox.Show(msg, "Otimização de Memória RAM", MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            });
        }

        private void CleanTempAsync()
        {
            if (_isBusy) return;
            _isBusy = true;
            SetFooter("Limpando arquivos temporários e cache de shaders...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg = _engine.CleanTempAndCaches();
                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    SetFooter(msg);
                    MessageBox.Show(msg, "Limpeza de Temporários", MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            });
        }

        private void CreateRestorePointAsync()
        {
            if (_isBusy) return;
            _isBusy = true;
            SetFooter("Criando Ponto de Restauração do Windows (pode levar ~20s)...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg = _engine.CreateSystemRestorePoint();
                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    SetFooter(msg);
                    MessageBox.Show(msg, "Ponto de Restauração", MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            });
        }

        private void KillSelectedProcess()
        {
            ProcessSummary sel = _gridAllProcs.SelectedItem as ProcessSummary;
            if (sel == null)
            {
                MessageBox.Show("Selecione um processo na tabela primeiro.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (sel.IsProtected)
            {
                MessageBox.Show(
                    string.Format("O processo '{0}' está marcado como PROTEGIDO (Sistema ou ferramenta Dev/Corporativa) e não pode ser encerrado por aqui.", sel.Name),
                    "Processo Protegido",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            MessageBoxResult confirm = MessageBox.Show(
                string.Format("Deseja encerrar todas as {0} instância(s) de '{1}' (usando {2:0.0} MB de RAM)?", sel.Count, sel.Name, sel.RamMB),
                "Confirmar Encerramento",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            string msg = _engine.KillProcessGroup(sel.Name);
            SetFooter(msg);
            RefreshProcessesAsync();
        }

        private void ScanAppxAsync()
        {
            if (_isBusy) return;
            _isBusy = true;
            SetFooter("Escaneando pacotes UWP instalados...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<AppxBloatItem> found = _engine.ScanInstalledBloatAppx();
                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    _appxItems.Clear();
                    foreach (AppxBloatItem a in found) _appxItems.Add(a);
                    SetFooter(string.Format("Encontrados {0} aplicativos UWP bloatware instaláveis para remoção.", found.Count));
                }));
            });
        }

        private void RemoveSelectedAppxAsync()
        {
            if (_isBusy) return;
            List<AppxBloatItem> sel = new List<AppxBloatItem>();
            foreach (AppxBloatItem a in _appxItems)
            {
                if (a.IsSelected && a.Status == "INSTALADO") sel.Add(a);
            }
            if (sel.Count == 0)
            {
                MessageBox.Show("Nenhum app UWP marcado para remoção.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            MessageBoxResult confirm = MessageBox.Show(
                string.Format("Remover {0} aplicativo(s) UWP selecionado(s) para o seu usuário?\n\nEles podem ser reinstalados pela Microsoft Store caso precise no futuro.", sel.Count),
                "Confirmar Remoção UWP",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            _isBusy = true;
            SetFooter("Removendo pacotes UWP selecionados...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg = _engine.RemoveSelectedAppx(sel);
                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    SetFooter(msg);
                    MessageBox.Show(msg, "Remoção UWP Concluída", MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            });
        }

        private void ApplyDefenderExclusionsAsync()
        {
            if (_isBusy) return;
            string[] folders = (_txtDefenderFolders.Text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            _isBusy = true;
            SetFooter("Aplicando exclusões de pastas/builds no Microsoft Defender...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg = _engine.AddDefenderDevExclusions(folders);
                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    SetFooter(msg);
                    MessageBox.Show(msg, "Microsoft Defender — Perfil Dev", MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            });
        }

        private void RestoreSelectedBackupAsync()
        {
            if (_isBusy) return;
            BackupListItem sel = _gridBackups.SelectedItem as BackupListItem;
            if (sel == null)
            {
                MessageBox.Show("Selecione um snapshot de backup na lista acima para restaurar.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            MessageBoxResult confirm = MessageBox.Show(
                string.Format("Restaurar o backup '{0}' ({1} registros)?\n\nServiços, chaves de registro, inicialização e tarefas voltarão exatamente ao estado anterior.", sel.FileName, sel.RecordCount),
                "Confirmar Restauração",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            _isBusy = true;
            SetFooter("Restaurando snapshot de backup...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                string msg = _engine.RestoreBackup(sel.FilePath);
                _window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    _isBusy = false;
                    RefreshEverythingAsync();
                    MessageBox.Show(msg, "Restauração Concluída", MessageBoxButton.OK, MessageBoxImage.Information);
                }));
            });
        }

        private void SetFooter(string msg)
        {
            if (_window == null) return;
            _window.Dispatcher.BeginInvoke(new Action(delegate
            {
                _txtStatusFooter.Text = msg;
            }));
        }

        private void AppendLog(string line)
        {
            if (_window == null) return;
            _window.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (_txtLogConsole != null)
                {
                    _txtLogConsole.AppendText(line + Environment.NewLine);
                    _txtLogConsole.ScrollToEnd();
                }
            }));
        }
    }
}
