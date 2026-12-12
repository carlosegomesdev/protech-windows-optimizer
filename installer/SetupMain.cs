using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace PROTechSetup
{
    public class SetupApp
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private Window _window;
        private int _currentPage = 1;
        private string _installedExePath = "";

        private StackPanel _pageWelcome, _pageOptions, _pageInstalling, _pageDone;
        private TextBlock _step1, _step2, _step3, _step4;
        private TextBlock _txtInstallStatus, _txtDonePath;
        private TextBox _txtInstallDir, _txtInstallLog;
        private CheckBox _chkDesktop, _chkStartMenu, _chkRegisterApps, _chkLaunchNow;
        private ProgressBar _barInstall;
        private Button _btnCancel, _btnBack, _btnNext, _btnInstall, _btnFinish, _btnBrowse;

        [STAThread]
        public static int Main(string[] args)
        {
            bool uninstallMode = false;
            bool selfTestMode = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase)) uninstallMode = true;
                    if (string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)) selfTestMode = true;
                }
            }

            try
            {
                if (uninstallMode)
                {
                    return RunUninstaller();
                }

                SetupApp app = new SetupApp();
                return app.RunInstaller(selfTestMode);
            }
            catch (Exception ex)
            {
                if (selfTestMode)
                {
                    Console.Error.WriteLine("SETUP SELF-TEST FAILED: " + ex.ToString());
                    return 1;
                }
                MessageBox.Show("Erro no instalador PROTech:\n\n" + ex.Message, "PROTech Setup", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }

        private static Stream GetEmbeddedResource(string suffix)
        {
            Assembly asm = typeof(SetupApp).Assembly;
            string[] names = asm.GetManifestResourceNames();
            foreach (string n in names)
            {
                if (n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return asm.GetManifestResourceStream(n);
                }
            }
            return null;
        }

        private static void ExtractResourceToFile(string suffix, string destPath)
        {
            using (Stream s = GetEmbeddedResource(suffix))
            {
                if (s == null) throw new FileNotFoundException("Recurso embutido não encontrado: " + suffix);
                using (FileStream fs = File.Create(destPath))
                {
                    byte[] buf = new byte[65536];
                    int read;
                    while ((read = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        fs.Write(buf, 0, read);
                    }
                }
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string arguments, string iconPath, string description)
        {
            string dir = Path.GetDirectoryName(shortcutPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                if (!string.IsNullOrEmpty(arguments))
                    scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(targetPath) });
                if (!string.IsNullOrEmpty(iconPath))
                    scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconPath + ",0" });
                if (!string.IsNullOrEmpty(description))
                    scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                Marshal.FinalReleaseComObject(shortcut);
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }

        public int RunInstaller(bool selfTest)
        {
            string xaml;
            using (Stream s = GetEmbeddedResource("SetupWindow.xaml"))
            {
                if (s == null) throw new FileNotFoundException("SetupWindow.xaml não encontrado.");
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                {
                    xaml = sr.ReadToEnd();
                }
            }

            _window = (Window)XamlReader.Parse(xaml);
            BindControls();
            LoadBrandLogo();
            WireEvents();

            if (selfTest)
            {
                string[] required = new string[] { "SetupWindow.xaml", "PROTech.exe", "PROTech.ico", "PROTech.png", "README.md" };
                foreach (string req in required)
                {
                    using (Stream st = GetEmbeddedResource(req))
                    {
                        if (st == null || st.Length == 0)
                            throw new Exception("Recurso ausente ou vazio: " + req);
                        Console.WriteLine("Embedded OK: " + req + " (" + st.Length + " bytes)");
                    }
                }
                Console.WriteLine("SETUP SELF-TEST OK");
                Console.WriteLine("Window Title: " + _window.Title);
                return 0;
            }

            _window.SourceInitialized += delegate
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(_window).Handle;
                    int dark = 1;
                    DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
                    DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
                }
                catch { }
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
            _pageWelcome = Find<StackPanel>("PageWelcome");
            _pageOptions = Find<StackPanel>("PageOptions");
            _pageInstalling = Find<StackPanel>("PageInstalling");
            _pageDone = Find<StackPanel>("PageDone");

            _step1 = Find<TextBlock>("StepLbl1");
            _step2 = Find<TextBlock>("StepLbl2");
            _step3 = Find<TextBlock>("StepLbl3");
            _step4 = Find<TextBlock>("StepLbl4");

            _txtInstallDir = Find<TextBox>("TxtInstallDir");
            _txtInstallLog = Find<TextBox>("TxtInstallLog");
            _txtInstallStatus = Find<TextBlock>("TxtInstallStatus");
            _txtDonePath = Find<TextBlock>("TxtDonePath");

            _chkDesktop = Find<CheckBox>("ChkDesktop");
            _chkStartMenu = Find<CheckBox>("ChkStartMenu");
            _chkRegisterApps = Find<CheckBox>("ChkRegisterApps");
            _chkLaunchNow = Find<CheckBox>("ChkLaunchNow");
            _barInstall = Find<ProgressBar>("BarInstall");

            _btnCancel = Find<Button>("BtnCancel");
            _btnBack = Find<Button>("BtnBack");
            _btnNext = Find<Button>("BtnNext");
            _btnInstall = Find<Button>("BtnInstall");
            _btnFinish = Find<Button>("BtnFinish");
            _btnBrowse = Find<Button>("BtnBrowse");
        }

        private void LoadBrandLogo()
        {
            try
            {
                using (Stream s = GetEmbeddedResource("PROTech.png"))
                {
                    if (s != null)
                    {
                        BitmapImage bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.StreamSource = s;
                        bmp.EndInit();
                        bmp.Freeze();

                        Image img = Find<Image>("ImgSetupLogo");
                        if (img != null) img.Source = bmp;
                        _window.Icon = bmp;
                    }
                }
            }
            catch { }
        }

        private void WireEvents()
        {
            _btnCancel.Click += delegate
            {
                _window.Close();
            };

            _btnNext.Click += delegate
            {
                ShowPage(2);
            };

            _btnBack.Click += delegate
            {
                ShowPage(1);
            };

            _btnBrowse.Click += delegate
            {
                using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dlg.Description = "Selecione a pasta de instalação do PROTech:";
                    dlg.SelectedPath = _txtInstallDir.Text;
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        string chosen = dlg.SelectedPath;
                        if (!chosen.EndsWith("PROTech", StringComparison.OrdinalIgnoreCase))
                            chosen = Path.Combine(chosen, "PROTech");
                        _txtInstallDir.Text = chosen;
                    }
                }
            };

            _btnInstall.Click += delegate
            {
                StartInstallation();
            };

            _btnFinish.Click += delegate
            {
                if (_chkLaunchNow.IsChecked == true && File.Exists(_installedExePath))
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo(_installedExePath);
                        psi.UseShellExecute = true;
                        psi.WorkingDirectory = Path.GetDirectoryName(_installedExePath);
                        Process.Start(psi);
                    }
                    catch { }
                }
                _window.Close();
            };
        }

        private void ShowPage(int page)
        {
            _currentPage = page;
            _pageWelcome.Visibility = (page == 1) ? Visibility.Visible : Visibility.Collapsed;
            _pageOptions.Visibility = (page == 2) ? Visibility.Visible : Visibility.Collapsed;
            _pageInstalling.Visibility = (page == 3) ? Visibility.Visible : Visibility.Collapsed;
            _pageDone.Visibility = (page == 4) ? Visibility.Visible : Visibility.Collapsed;

            _btnBack.Visibility = (page == 2) ? Visibility.Visible : Visibility.Collapsed;
            _btnNext.Visibility = (page == 1) ? Visibility.Visible : Visibility.Collapsed;
            _btnInstall.Visibility = (page == 2) ? Visibility.Visible : Visibility.Collapsed;
            _btnFinish.Visibility = (page == 4) ? Visibility.Visible : Visibility.Collapsed;
            _btnCancel.Visibility = (page == 4) ? Visibility.Collapsed : Visibility.Visible;
            _btnCancel.IsEnabled = (page != 3);

            UpdateStepLabel(_step1, 1, "1. Boas-vindas");
            UpdateStepLabel(_step2, 2, "2. Pasta & Opções");
            UpdateStepLabel(_step3, 3, "3. Instalação");
            UpdateStepLabel(_step4, 4, "4. Concluído");
        }

        private void UpdateStepLabel(TextBlock lbl, int stepNum, string text)
        {
            if (_currentPage == stepNum)
            {
                lbl.Text = "● " + text;
                lbl.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#38BDF8"));
                lbl.FontWeight = FontWeights.Bold;
            }
            else if (_currentPage > stepNum)
            {
                lbl.Text = "✓ " + text;
                lbl.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22C55E"));
                lbl.FontWeight = FontWeights.SemiBold;
            }
            else
            {
                lbl.Text = "○ " + text;
                lbl.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64748B"));
                lbl.FontWeight = FontWeights.Normal;
            }
        }

        private void LogProgress(int pct, string status, string logLine)
        {
            _window.Dispatcher.BeginInvoke(new Action(delegate
            {
                _barInstall.Value = pct;
                _txtInstallStatus.Text = status;
                if (!string.IsNullOrEmpty(logLine))
                {
                    _txtInstallLog.AppendText(logLine + Environment.NewLine);
                    _txtInstallLog.ScrollToEnd();
                }
            }));
        }

        private void StartInstallation()
        {
            string installDir = (_txtInstallDir.Text ?? "").Trim();
            if (string.IsNullOrEmpty(installDir))
            {
                MessageBox.Show("Informe uma pasta de instalação válida.", "PROTech Setup", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool makeDesktop = (_chkDesktop.IsChecked == true);
            bool makeStartMenu = (_chkStartMenu.IsChecked == true);
            bool registerApps = (_chkRegisterApps.IsChecked == true);

            ShowPage(3);
            _txtInstallLog.Clear();

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    LogProgress(10, "Verificando instâncias em execução...", "[1/6] Encerrando instâncias abertas do PROTech...");
                    foreach (Process p in Process.GetProcessesByName("PROTech"))
                    {
                        try { p.Kill(); p.WaitForExit(3000); } catch { }
                    }

                    LogProgress(25, "Criando diretório de destino...", "[2/6] Criando pasta: " + installDir);
                    if (!Directory.Exists(installDir)) Directory.CreateDirectory(installDir);
                    string backupsDir = Path.Combine(installDir, "backups");
                    if (!Directory.Exists(backupsDir)) Directory.CreateDirectory(backupsDir);

                    LogProgress(45, "Extraindo executável PROTech.exe e recursos...", "[3/6] Extraindo PROTech.exe, PROTech.ico, PROTech.png e README.md...");
                    string exePath = Path.Combine(installDir, "PROTech.exe");
                    string icoPath = Path.Combine(installDir, "PROTech.ico");
                    string pngPath = Path.Combine(installDir, "PROTech.png");
                    string readmePath = Path.Combine(installDir, "README.md");
                    string uninstallPath = Path.Combine(installDir, "Uninstall.exe");

                    ExtractResourceToFile("PROTech.exe", exePath);
                    ExtractResourceToFile("PROTech.ico", icoPath);
                    ExtractResourceToFile("PROTech.png", pngPath);
                    ExtractResourceToFile("README.md", readmePath);

                    // Copy self as Uninstall.exe
                    string selfPath = typeof(SetupApp).Assembly.Location;
                    if (!string.IsNullOrEmpty(selfPath) && File.Exists(selfPath) &&
                        !string.Equals(selfPath, uninstallPath, StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(selfPath, uninstallPath, true);
                    }

                    _installedExePath = exePath;
                    LogProgress(65, "Criando atalhos do Windows...", "[4/6] Configurando atalhos...");

                    if (makeDesktop)
                    {
                        string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
                        if (string.IsNullOrEmpty(desktopDir)) desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                        string lnk = Path.Combine(desktopDir, "PROTech.lnk");
                        CreateShortcut(lnk, exePath, "", icoPath, "PROTech — Windows 11 Dev Optimizer (Developed by Carlos Batista)");
                        LogProgress(72, "Atalho na Área de Trabalho criado.", "      ✓ Desktop: " + lnk);
                    }

                    if (makeStartMenu)
                    {
                        string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "PROTech");
                        string lnkApp = Path.Combine(startDir, "PROTech.lnk");
                        string lnkUninst = Path.Combine(startDir, "Desinstalar PROTech.lnk");
                        CreateShortcut(lnkApp, exePath, "", icoPath, "PROTech — Windows 11 Dev Optimizer (Developed by Carlos Batista)");
                        CreateShortcut(lnkUninst, uninstallPath, "--uninstall", icoPath, "Desinstalar PROTech");
                        LogProgress(82, "Atalhos no Menu Iniciar criados.", "      ✓ Menu Iniciar: " + startDir);
                    }

                    if (registerApps)
                    {
                        LogProgress(90, "Registrando em Aplicativos Instalados...", "[5/6] Gravando registro do desinstalador Windows...");
                        using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PROTech"))
                        {
                            if (key != null)
                            {
                                key.SetValue("DisplayName", "PROTech — Windows 11 Dev Optimizer", RegistryValueKind.String);
                                Version sv = typeof(SetupApp).Assembly.GetName().Version;
                                key.SetValue("DisplayVersion", string.Format("{0}.{1}.{2}", sv.Major, sv.Minor, Math.Max(0, sv.Build)), RegistryValueKind.String);
                                key.SetValue("Publisher", "PROTech — Developed by Carlos Batista", RegistryValueKind.String);
                                key.SetValue("DisplayIcon", icoPath, RegistryValueKind.String);
                                key.SetValue("InstallLocation", installDir, RegistryValueKind.String);
                                key.SetValue("UninstallString", "\"" + uninstallPath + "\" --uninstall", RegistryValueKind.String);
                                key.SetValue("QuietUninstallString", "\"" + uninstallPath + "\" --uninstall", RegistryValueKind.String);
                                key.SetValue("EstimatedSize", 1024, RegistryValueKind.DWord);
                                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                            }
                        }
                        LogProgress(96, "Registro concluído.", "      ✓ Registrado em Configurações > Aplicativos Instalados.");
                    }

                    LogProgress(100, "Instalação concluída com sucesso!", "[6/6] PROTech instalado com sucesso! (Developed by Carlos Batista)");
                    Thread.Sleep(450);

                    _window.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _txtDonePath.Text = "Instalado em: " + installDir;
                        ShowPage(4);
                    }));
                }
                catch (Exception ex)
                {
                    _window.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        _btnCancel.IsEnabled = true;
                        MessageBox.Show("Erro durante a instalação:\n\n" + ex.Message, "PROTech Setup — Erro", MessageBoxButton.OK, MessageBoxImage.Error);
                        ShowPage(2);
                    }));
                }
            });
        }

        private static int RunUninstaller()
        {
            MessageBoxResult res = MessageBox.Show(
                "Deseja desinstalar o PROTech — Windows 11 Dev Optimizer do seu computador?\n\nNota: Os atalhos e arquivos do programa serão removidos.",
                "Desinstalar PROTech — Developed by Carlos Batista",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (res != MessageBoxResult.Yes) return 0;

            string installDir = "";
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PROTech"))
                {
                    if (key != null)
                    {
                        object loc = key.GetValue("InstallLocation");
                        if (loc != null) installDir = loc.ToString();
                    }
                }
            }
            catch { }

            if (string.IsNullOrEmpty(installDir))
            {
                installDir = Path.GetDirectoryName(typeof(SetupApp).Assembly.Location);
            }

            foreach (Process p in Process.GetProcessesByName("PROTech"))
            {
                try { p.Kill(); p.WaitForExit(3000); } catch { }
            }

            // Remove shortcuts
            try
            {
                string desktopCommon = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "PROTech.lnk");
                if (File.Exists(desktopCommon)) File.Delete(desktopCommon);
                string desktopUser = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PROTech.lnk");
                if (File.Exists(desktopUser)) File.Delete(desktopUser);
                string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "PROTech");
                if (Directory.Exists(startDir)) Directory.Delete(startDir, true);
            }
            catch { }

            // Remove Uninstall Registry Key
            try
            {
                Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PROTech", false);
            }
            catch { }

            // Schedule self-cleanup of installDir after this process exits
            if (!string.IsNullOrEmpty(installDir) && Directory.Exists(installDir))
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "cmd.exe";
                    psi.Arguments = string.Format("/C timeout /t 2 /nobreak >NUL & rmdir /s /q \"{0}\"", installDir);
                    psi.WindowStyle = ProcessWindowStyle.Hidden;
                    psi.CreateNoWindow = true;
                    Process.Start(psi);
                }
                catch { }
            }

            MessageBox.Show("PROTech foi desinstalado com sucesso.", "Desinstalar PROTech", MessageBoxButton.OK, MessageBoxImage.Information);
            return 0;
        }
    }
}
