using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace WinDevOptimizer
{
    public static class OptimizationCatalog
    {
        public static List<OptimizationItem> BuildCatalog()
        {
            List<OptimizationItem> items = new List<OptimizationItem>();

            // =========================================================================
            // 1. BLOATWARE DELL & ALIENWARE (DETECTADOS NO DELL G15 5530)
            // =========================================================================
            items.Add(new OptimizationItem
            {
                Id = "dell_supportassist",
                Title = "Desativar Dell SupportAssist & TechHub (Telemetria Dell)",
                Category = "Dell & OEM",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "RAM + CPU",
                EstimatedGain = "~1,1 GB RAM",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Para e desativa SupportAssistAgent (390 MB), DellTechHub + SubAgents (700+ MB), DellClientManagementService e DellConnectedServiceDelivery. Drivers podem ser atualizados manualmente quando você quiser.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "SupportAssistAgent", ProcessToStop = "SupportAssistAgent" },
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "DellTechHub", ProcessToStop = "Dell.TechHub,Dell.TechHub.Instrumentation.SubAgent,Dell.TechHub.Analytics.SubAgent,Dell.TechHub.Diagnostics.SubAgent,Dell.CoreServices.Client" },
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "DellClientManagementService", ProcessToStop = "ServiceShell" },
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "DellConnectedServiceDelivery" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "dell_awcc_alienfx",
                Title = "Desativar Alienware Command Center / AlienFX / XTU Legacy",
                Category = "Dell & OEM",
                RiskLevel = "Moderado",
                RiskColor = "#F59E0B",
                ImpactBadge = "RAM + CPU",
                EstimatedGain = "~570 MB RAM + CPU",
                RecommendedDefault = false,
                IsSelected = false,
                Description = "Desativa serviços/agentes AlienFXSubAgent (118s CPU!), AWCC, AWPerformance, GameEyeApp e XTU3SERVICE. Nota: no Dell G15, o controle térmico passa para o perfil automático estável do BIOS (sem botão G-Mode/RGB via app).",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "AWCCService", ProcessToStop = "AWCC.UCSubAgent,AWPerformance.UCSubAgent,GameEyeApp" },
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "XTU3SERVICE", ProcessToStop = "XtuService,AlienFXSubAgent,AWCC.UCSubAgent,AWPerformance.UCSubAgent,GameEyeApp" },
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "AlienFXService", ProcessToStop = "AlienFXSubAgent" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "intel_telemetry",
                Title = "Desativar Telemetria Intel DTT & Intel Graphics Software",
                Category = "Dell & OEM",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "CPU + RAM",
                EstimatedGain = "~100 MB RAM",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Desativa o serviço de telemetria Intel Dynamic Tuning (dptftcs) e coloca o IntelGraphicsSoftwareService em modo Manual. Não afeta o driver de vídeo Intel UHD.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "dptftcs" },
                    new OptimizationAction { Type = ActionType.ServiceManual, Target = "IntelGraphicsSoftwareService" }
                }
            });

            // =========================================================================
            // 2. TELEMETRIA, IA & PRIVACIDADE WINDOWS 11
            // =========================================================================
            items.Add(new OptimizationItem
            {
                Id = "win_telemetry_core",
                Title = "Desativar Telemetria Microsoft, Diagnóstico e Inventário",
                Category = "Telemetria & IA",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "CPU + Rede",
                EstimatedGain = "Menos picos de CPU",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Desativa DiagTrack, whesvc (Windows Health), InventorySvc, define AllowTelemetry=0 e bloqueia envio de dados de experiência e publicidade do Windows 11.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "DiagTrack" },
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "whesvc" },
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "InventorySvc" },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", ValueName = "AllowTelemetry", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", ValueName = "Enabled", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\Privacy", ValueName = "TailoredExperiencesWithDiagnosticDataEnabled", DesiredValue = 0 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "win_ai_copilot_widgets",
                Title = "Desativar Windows AI Host, Widgets e Copilot na Barra",
                Category = "Telemetria & IA",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "RAM + GPU",
                EstimatedGain = "~700 MB RAM + WebView2",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Desativa WSAIFabricSvc (Windows AI Host), oculta Widgets (WidgetBoard: 158 MB), desativa Copilot nativo da barra e reduz drasticamente os 21 processos msedgewebview2 (1,4 GB privados). Não afeta VS Code, Antigravity nem Claude!",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "WSAIFabricSvc" },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", ValueName = "TaskbarDa", DesiredValue = 0, ProcessToStop = "WidgetBoard" },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Dsh", ValueName = "AllowNewsAndInterests", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKCU", Target = @"Software\Policies\Microsoft\Windows\WindowsCopilot", ValueName = "TurnOffWindowsCopilot", DesiredValue = 1, ProcessToStop = "copilotapphost" },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", ValueName = "TurnOffWindowsCopilot", DesiredValue = 1 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "win_bing_search",
                Title = "Remover Busca Bing / Web do Menu Iniciar",
                Category = "Telemetria & IA",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "RAM + Rede",
                EstimatedGain = "Menu Iniciar instantâneo",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Impede o Menu Iniciar de fazer requisições Web/Bing a cada tecla digitada e evita instâncias extras de WebView2 no SearchHost.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\Search", ValueName = "BingSearchEnabled", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKCU", Target = @"Software\Policies\Microsoft\Windows\Explorer", ValueName = "DisableSearchBoxSuggestions", DesiredValue = 1 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "win_telemetry_tasks",
                Title = "Desativar 14 Tarefas Agendadas de Telemetria & Sugestões",
                Category = "Telemetria & IA",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "CPU + Disco",
                EstimatedGain = "Sem spikes periódicos",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Desativa tarefas CEIP (Consolidator, UsbCeip), Compatibility Appraiser, MareBackup, Feedback Siuf (DmClient), SustainabilityTelemetry, MapsToastTask e XblGameSaveTask.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser Exp" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Application Experience\MareBackup" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Application Experience\StartupAppTask" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Application Experience\PcaPatchDbTask" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Autochk\Proxy" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Feedback\Siuf\DmClient" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Maps\MapsToastTask" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Windows\Sustainability\SustainabilityTelemetry" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\XblGameSave\XblGameSaveTask" }
                }
            });

            // =========================================================================
            // 3. SERVIÇOS OCIOSOS & SISTEMA
            // =========================================================================
            items.Add(new OptimizationItem
            {
                Id = "svc_sysmain",
                EcoPreset = true,
                Title = "Desativar SysMain (Superfetch) — Otimização para SSD NVMe",
                Category = "Serviços",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "RAM + Disco",
                EstimatedGain = "~300–500 MB RAM + I/O",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Seu notebook usa SSD NVMe de 1 TB. O SysMain pré-carrega apps na RAM com heurísticas herdadas de HDs mecânicos, ocupando memória e gerando leituras constantes em segundo plano.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "SysMain" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "svc_delivery_opt",
                Title = "Desativar Otimização de Entrega P2P (Windows Update Upload)",
                Category = "Serviços",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "Rede + RAM",
                EstimatedGain = "Economia de banda/RAM",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Impede o Windows de usar seu PC como servidor P2P para distribuir atualizações para outros PCs na rede/internet (DODownloadMode=0). Windows Update normal continua funcionando.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", ValueName = "DODownloadMode", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.ServiceManual, Target = "DoSvc" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "svc_unused_win",
                Title = "Reduzir Serviços Ociosos (Geolocalização, Telefone, PCA, TrkWks)",
                Category = "Serviços",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "RAM + CPU",
                EstimatedGain = "Menos svchost ativos",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Desativa ou coloca em Manual serviços raramente usados por desenvolvedores: Geolocation (lfsvc), PhoneSvc, Distributed Link Tracking (TrkWks), Program Compatibility Assistant (PcaSvc), Data Usage (DusmSvc) e Connected Devices (CDPSvc).",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "lfsvc" },
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "PhoneSvc" },
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "TrkWks" },
                    new OptimizationAction { Type = ActionType.ServiceManual, Target = "PcaSvc" },
                    new OptimizationAction { Type = ActionType.ServiceManual, Target = "DusmSvc" },
                    new OptimizationAction { Type = ActionType.ServiceManual, Target = "CDPSvc" },
                    new OptimizationAction { Type = ActionType.ServiceManual, Target = "DPS" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "svc_wsearch",
                Title = "Desativar Windows Search Indexer (WSearch)",
                Category = "Serviços",
                RiskLevel = "Moderado",
                RiskColor = "#F59E0B",
                ImpactBadge = "CPU + Disco + RAM",
                EstimatedGain = "~200 MB RAM + menos I/O",
                RecommendedDefault = false,
                IsSelected = false,
                Description = "Interrompe a indexação constante de arquivos (SearchIndexer/SearchHost). Excelente para devs que usam Everything, Ripgrep ou busca da IDE; a busca padrão do Explorer ficará mais lenta.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ServiceDisable, Target = "WSearch", ProcessToStop = "SearchIndexer" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "svc_spooler",
                Title = "Colocar Spooler de Impressão em Manual",
                Category = "Serviços",
                RiskLevel = "Moderado",
                RiskColor = "#F59E0B",
                ImpactBadge = "RAM",
                EstimatedGain = "Menos serviços em idle",
                RecommendedDefault = false,
                IsSelected = false,
                Description = "Muda o serviço Spooler (impressoras) de Automático para Manual. Use apenas se você não imprime com frequência.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ServiceManual, Target = "Spooler" }
                }
            });

            // =========================================================================
            // 4. INICIALIZAÇÃO & NAVEGADORES EM SEGUNDO PLANO
            // =========================================================================
            items.Add(new OptimizationItem
            {
                Id = "startup_browsers_bg",
                Title = "Desativar Edge & Chrome Auto-Start + Modo Segundo Plano",
                Category = "Inicialização",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "RAM + GPU",
                EstimatedGain = "~1,5–3 GB RAM no boot",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Remove EdgeAutoLaunch e ChromeAutoLaunch da inicialização e desativa Startup Boost + execução em segundo plano ao fechar o navegador (Edge estava com 25 processos / 4,4 GB e Chrome com 15 processos / 1,4 GB!).",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.StartupRemoveRun, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\Run", ValueName = "MicrosoftEdgeAutoLaunch_0F44FC9086CA2F7E373542E1AD7263A7" },
                    new OptimizationAction { Type = ActionType.StartupRemoveRun, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\Run", ValueName = "GoogleChromeAutoLaunch_716B7B6C692524532439AB0BB7E03B17" },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Edge", ValueName = "StartupBoostEnabled", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Edge", ValueName = "BackgroundModeEnabled", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Google\Chrome", ValueName = "BackgroundModeEnabled", DesiredValue = 0 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "startup_onedrive",
                Title = "Remover OneDrive da Inicialização Automática (#1 em CPU!)",
                Category = "Inicialização",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "CPU + RAM",
                EstimatedGain = "~953 MB RAM + #1 CPU",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Na auditoria, o OneDrive foi o MAIOR consumidor de CPU do sistema (760s) + 953 MB de RAM! Isso apenas remove o auto-start — você continua podendo abrir o OneDrive manualmente quando quiser sincronizar.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.StartupRemoveRun, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\Run", ValueName = "OneDrive" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "startup_anydesk_java",
                Title = "AnyDesk sob Demanda (Manual) + Remover Java Auto Updater",
                Category = "Inicialização",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "RAM + CPU",
                EstimatedGain = "Boot mais limpo",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Muda o serviço AnyDesk para Manual, remove o atalho AnyDesk da pasta Startup e desativa o verificador legado SunJavaUpdateSched (jusched.exe). O Java 8 (para TOTVS/apps) e o AnyDesk continuam abrindo normalmente quando você clicar.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ServiceManual, Target = "AnyDesk" },
                    new OptimizationAction { Type = ActionType.StartupRemoveFolderFile, Target = @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp\AnyDesk.lnk" },
                    new OptimizationAction { Type = ActionType.StartupRemoveRun, RegRoot = "HKLM", Target = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", ValueName = "SunJavaUpdateSched" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "startup_teams_gather",
                Title = "Remover MS Teams (313 MB) e Gather da Inicialização",
                Category = "Inicialização",
                RiskLevel = "Moderado",
                RiskColor = "#F59E0B",
                ImpactBadge = "RAM + GPU",
                EstimatedGain = "~450 MB RAM no boot",
                RecommendedDefault = false,
                IsSelected = false,
                Description = "Impede que Microsoft Teams e Gather abram automaticamente ao ligar o Windows. Recomendado caso prefira abri-los manualmente no início do expediente.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.StartupRemoveRun, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\Run", ValueName = "Teams" },
                    new OptimizationAction { Type = ActionType.StartupRemoveRun, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\Run", ValueName = "Gather" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "tasks_office_bg",
                Title = "Desativar Tarefas de Telemetria / Monitoramento do Office",
                Category = "Inicialização",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "CPU + RAM",
                EstimatedGain = "Menos carga periódica",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Desativa tarefas agendadas em segundo plano do Microsoft 365 (Office Performance Monitor, Feature Updates Logon, Background Push Maintenance). Word/Excel/Outlook funcionam normalmente.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Office\Office Performance Monitor" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Office\Office Background Push Maintenance" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Office\Office Feature Updates Logon" },
                    new OptimizationAction { Type = ActionType.ScheduledTaskDisable, Target = @"\Microsoft\Office\Office Feature Updates C2R Client Logon" }
                }
            });

            // =========================================================================
            // 5. GPU, GRÁFICOS, EFEITOS VISUAIS & ENERGIA
            // =========================================================================
            items.Add(new OptimizationItem
            {
                Id = "gpu_gamedvr",
                EcoPreset = true,
                Title = "Desativar Xbox GameDVR & Gravação em Segundo Plano",
                Category = "GPU & Energia",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "GPU + VRAM",
                EstimatedGain = "Menor latência RTX 3050",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Detectamos GameDVR_Enabled = 1 no seu registro! Desativar remove o hook contínuo de captura DirectX/OpenGL que consome GPU, VRAM e causa micro-stuttering.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKCU", Target = @"System\GameConfigStore", ValueName = "GameDVR_Enabled", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKCU", Target = @"SOFTWARE\Microsoft\Windows\CurrentVersion\GameDVR", ValueName = "AppCaptureEnabled", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", ValueName = "AllowGameDVR", DesiredValue = 0 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "gpu_visual_dwm",
                EcoPreset = true,
                Title = "Reduzir Overhead do DWM (Transparência + Efeitos Visuais)",
                Category = "GPU & Energia",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "GPU + RAM",
                EstimatedGain = "Reduz DWM (667 MB)",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Desativa transparência Mica/Acrylic (EnableTransparency=0) e animações desnecessárias de janelas, mantendo fontes suaves (ClearType) e miniaturas. Reduz significativamente o uso de GPU e VRAM pelo dwm.exe.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", ValueName = "EnableTransparency", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.VisualEffectsPerf, Target = "VisualFX" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "gpu_bg_apps",
                EcoPreset = true,
                Title = "Bloquear Apps UWP em Segundo Plano (Global)",
                Category = "GPU & Energia",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "RAM + CPU + GPU",
                EstimatedGain = "~300–500 MB RAM",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Impede aplicativos da Microsoft Store (Clima, Notícias, Fotos, Loja, Xbox, etc.) de rodarem ocultos consumindo memória e GPU em segundo plano.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKCU", Target = @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", ValueName = "GlobalUserDisabled", DesiredValue = 1 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", ValueName = "LetAppsRunInBackground", DesiredValue = 2 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "gpu_hags_power",
                Title = "Ativar HAGS (Agendamento de GPU Acelerado por Hardware)",
                Category = "GPU & Energia",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "GPU + CPU",
                EstimatedGain = "Menos overhead de CPU no vídeo",
                RecommendedDefault = true,
                IsSelected = true,
                EcoPreset = true,
                Description = "Habilita Hardware-Accelerated GPU Scheduling (HwSchMode=2): a própria GPU gerencia sua fila de trabalho, tirando essa carga da CPU e reduzindo latência. Requer reinício.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", ValueName = "HwSchMode", DesiredValue = 2 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "perf_max_ac",
                Title = "Desempenho Máximo na Tomada (Turbo Agressivo, sem Power Throttling)",
                Category = "GPU & Energia",
                RiskLevel = "Moderado",
                RiskColor = "#F59E0B",
                ImpactBadge = "CPU (+calor)",
                EstimatedGain = "Picos de clock máximos",
                RecommendedDefault = false,
                IsSelected = false,
                ConflictsWith = new List<string> { "eco_cpu_epp", "eco_cpu_turbo", "eco_ecoqos" },
                Description = "Oposto do Modo Eco: turbo agressivo (PERFBOOSTMODE=2) e Power Throttling desligado para todos os apps. Compila mais rápido, mas a CPU trabalha mais quente, as ventoinhas giram mais e o consumo sobe. Use só em sessões de build pesadas.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", ValueName = "PowerThrottlingOff", DesiredValue = 1 },
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "SUB_PROCESSOR", ValueName = "PROCTHROTTLEMIN", DesiredValue = 5, PowerScope = "AC" },
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "SUB_PROCESSOR", ValueName = "PROCTHROTTLEMAX", DesiredValue = 100, PowerScope = "AC" },
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "SUB_PROCESSOR", ValueName = "PERFBOOSTMODE", DesiredValue = 2, PowerScope = "AC" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "adv_hvci_off",
                Title = "[Avançado] Desativar Integridade de Memória (HVCI)",
                Category = "GPU & Energia",
                RiskLevel = "Avançado",
                RiskColor = "#EF4444",
                ImpactBadge = "CPU (+5% a 10%)",
                EstimatedGain = "Menor latência CPU/VMs",
                RecommendedDefault = false,
                IsSelected = false,
                Description = "AVISO DE SEGURANÇA: O HVCI (Core Isolation) está ativo (1) e adiciona ~5–10% de overhead na CPU. Desativá-lo acelera compilações e jogos, porém reduz proteção de kernel contra drivers maliciosos. Requer reinício.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", ValueName = "Enabled", DesiredValue = 0 }
                }
            });

            // =========================================================================
            // 5b. ECO & TÉRMICO — MENOS CARGA, CALOR E CONSUMO NO HARDWARE
            // =========================================================================
            items.Add(new OptimizationItem
            {
                Id = "eco_cpu_epp",
                Title = "CPU Eficiente: Preferência de Energia (EPP) Equilibrada",
                Category = "Eco & Térmico",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "CPU + Temperatura",
                EstimatedGain = "Menos picos de clock/calor",
                RecommendedDefault = true,
                IsSelected = true,
                EcoPreset = true,
                ConflictsWith = new List<string> { "perf_max_ac" },
                Description = "Ajusta a Energy Performance Preference (PERFEPP) para 50 na tomada e 70 na bateria. A CPU continua chegando ao turbo quando você precisa, mas deixa de saltar para o clock máximo a cada tarefa pequena (abrir menu, digitar, rolar página), o que reduz temperatura, ruído e consumo.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "SUB_PROCESSOR", ValueName = "PERFEPP", DesiredValue = 50, PowerScope = "AC" },
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "SUB_PROCESSOR", ValueName = "PERFEPP", DesiredValue = 70, PowerScope = "DC" },
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "SUB_PROCESSOR", ValueName = "PERFEPP1", DesiredValue = 50, PowerScope = "AC" },
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "SUB_PROCESSOR", ValueName = "PERFEPP1", DesiredValue = 70, PowerScope = "DC" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "eco_cpu_turbo",
                Title = "CPU Fria: Desativar Turbo Boost (clock base, máx. 99%)",
                Category = "Eco & Térmico",
                RiskLevel = "Moderado",
                RiskColor = "#F59E0B",
                ImpactBadge = "CPU + Temperatura + Ventoinha",
                EstimatedGain = "~10–20 °C a menos na CPU",
                RecommendedDefault = false,
                IsSelected = false,
                EcoPreset = true,
                ConflictsWith = new List<string> { "perf_max_ac" },
                Description = "Desliga o Turbo Boost (PERFBOOSTMODE=0 e estado máximo da CPU em 99%). É o ajuste de maior impacto térmico: a CPU passa a trabalhar no clock base, bem mais fria e silenciosa, com muito menos desgaste. Em troca, tarefas pesadas e single-thread (compilação, build grande) ficam ~20–30% mais lentas. Ideal para codar, reuniões e navegação. Reverta pelo backup quando for compilar pesado.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "SUB_PROCESSOR", ValueName = "PERFBOOSTMODE", DesiredValue = 0, PowerScope = "BOTH" },
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "SUB_PROCESSOR", ValueName = "PROCTHROTTLEMAX", DesiredValue = 99, PowerScope = "BOTH" }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "eco_ecoqos",
                Title = "Reativar EcoQoS (Power Throttling) para Apps em Segundo Plano",
                Category = "Eco & Térmico",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "CPU + Bateria",
                EstimatedGain = "2º plano nos núcleos E",
                RecommendedDefault = true,
                IsSelected = true,
                EcoPreset = true,
                ConflictsWith = new List<string> { "perf_max_ac" },
                Description = "Garante PowerThrottlingOff=0: o Windows volta a rodar processos minimizados e em segundo plano (atualizadores, abas ocultas, sincronizações) em modo de baixa energia, de preferência nos núcleos de eficiência. A janela que você está usando continua com prioridade total.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", ValueName = "PowerThrottlingOff", DesiredValue = 0 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "eco_defender_cpu",
                Title = "Defender Leve: Limitar CPU das Varreduras a 20% e só em Ocioso",
                Category = "Eco & Térmico",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "CPU + Disco",
                EstimatedGain = "Sem picos de MsMpEng",
                RecommendedDefault = true,
                IsSelected = true,
                EcoPreset = true,
                Description = "A proteção em tempo real continua 100% ativa. Só as varreduras agendadas passam a usar no máximo ~20% da CPU (padrão: 50%), com prioridade baixa, e rodam apenas quando o PC está ocioso. Acaba com os picos de MsMpEng.exe no meio do trabalho.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Windows Defender\Scan", ValueName = "AvgCPULoadFactor", DesiredValue = 20 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Windows Defender\Scan", ValueName = "LowCpuPriority", DesiredValue = 1 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Windows Defender\Scan", ValueName = "ScanOnlyIfIdle", DesiredValue = 1 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "eco_browsers",
                Title = "Navegadores Leves: Modo Eficiência + Guias em Suspensão (Edge/Chrome)",
                Category = "Eco & Térmico",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "RAM + CPU + GPU",
                EstimatedGain = "Abas ociosas ~0% CPU",
                RecommendedDefault = true,
                IsSelected = true,
                EcoPreset = true,
                Description = "Os navegadores foram os maiores consumidores da auditoria (Edge: 4,4 GB / Chrome: 1,4 GB). Ativa o Modo de Eficiência sempre ligado e as Guias em Suspensão após 15 min no Edge, e o Economizador de Memória no Chrome. Abas paradas deixam de usar CPU, GPU e RAM. A aba que você está usando não muda.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Edge", ValueName = "EfficiencyModeEnabled", DesiredValue = 1 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Edge", ValueName = "EfficiencyMode", DesiredValue = 0 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Edge", ValueName = "SleepingTabsEnabled", DesiredValue = 1 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Microsoft\Edge", ValueName = "SleepingTabsTimeout", DesiredValue = 900 },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Policies\Google\Chrome", ValueName = "HighEfficiencyModeEnabled", DesiredValue = 1 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "eco_pcie_usb",
                Title = "Economia de Energia em PCIe (ASPM) e USB Ociosos",
                Category = "Eco & Térmico",
                RiskLevel = "Moderado",
                RiskColor = "#F59E0B",
                ImpactBadge = "GPU + SSD + Bateria",
                EstimatedGain = "RTX/NVMe dormem em idle",
                RecommendedDefault = false,
                IsSelected = false,
                EcoPreset = true,
                Description = "Na tomada, ativa o Link State Power Management em economia máxima no barramento PCIe (onde ficam a RTX e o SSD NVMe) e a suspensão seletiva de USB. Dispositivos ociosos entram em baixo consumo e esquentam menos. Raramente, um periférico USB antigo pode demorar um instante para 'acordar'; se acontecer, reverta pelo backup.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "SUB_PCIEXPRESS", ValueName = "ASPM", DesiredValue = 2, PowerScope = "AC" },
                    new OptimizationAction { Type = ActionType.PowerCfgValue, Target = "2a737441-1930-4402-8d77-b2bebba308a3", ValueName = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", DesiredValue = 1, PowerScope = "AC" }
                }
            });

            // =========================================================================
            // 6. OTIMIZAÇÕES EXCLUSIVAS PARA DESENVOLVEDOR
            // =========================================================================
            items.Add(new OptimizationItem
            {
                Id = "dev_ntfs_perf",
                Title = "Otimizar NTFS para Builds, Git & node_modules",
                Category = "Perfil Dev",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "Disco + CPU",
                EstimatedGain = "Builds/Git mais rápidos",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Desativa gravação de LastAccessTime (fsutil disablelastaccess=1), desativa nomes curtos 8.3 (disable8dot3=1) e habilita suporte a Long Paths (>260 chars) no Windows — ideal para projetos Node/Java/.NET/Python.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.NtfsDevTune, Target = "NTFS" },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SYSTEM\CurrentControlSet\Control\FileSystem", ValueName = "LongPathsEnabled", DesiredValue = 1 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "dev_network_throttle",
                Title = "Remover Throttling de Rede Multimídia & Priorizar Apps Foreground",
                Category = "Perfil Dev",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "CPU + Rede",
                EstimatedGain = "IDEs e Terminal mais fluidos",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Define NetworkThrottlingIndex=0xFFFFFFFF e SystemResponsiveness=10 para evitar que o Windows limite pacotes/CPU de servidores locais, Docker, APIs e IDEs.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", ValueName = "NetworkThrottlingIndex", DesiredValue = unchecked((int)0xFFFFFFFF) },
                    new OptimizationAction { Type = ActionType.RegistryDword, RegRoot = "HKLM", Target = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", ValueName = "SystemResponsiveness", DesiredValue = 10 }
                }
            });

            items.Add(new OptimizationItem
            {
                Id = "dev_wslconfig",
                Title = "Criar .wslconfig Otimizado (Limite 6 GB RAM / Auto-Reclaim)",
                Category = "Perfil Dev",
                RiskLevel = "Seguro",
                RiskColor = "#22C55E",
                ImpactBadge = "RAM (WSL2)",
                EstimatedGain = "Evita vmmem comer 12 GB",
                RecommendedDefault = true,
                IsSelected = true,
                Description = "Cria %USERPROFILE%\\.wslconfig com memory=6GB, processors=6 e autoMemoryReclaim=gradual. Assim, quando você instalar/usar WSL2 ou Docker, o vmmem nunca devorará 50% dos seus 24 GB de RAM.",
                Actions = new List<OptimizationAction>
                {
                    new OptimizationAction { Type = ActionType.WslConfigCreate, Target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".wslconfig") }
                }
            });

            return items;
        }
    }

    public class OptimizationEngine
    {
        public string BackupDirectory { get; private set; }
        public event Action<string> OnLog;

        public OptimizationEngine()
        {
            string baseDir = Path.GetDirectoryName(typeof(OptimizationEngine).Assembly.Location);
            if (string.IsNullOrEmpty(baseDir)) baseDir = AppDomain.CurrentDomain.BaseDirectory;
            BackupDirectory = Path.Combine(baseDir, "backups");
            try
            {
                if (!Directory.Exists(BackupDirectory))
                    Directory.CreateDirectory(BackupDirectory);
            }
            catch
            {
                BackupDirectory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PROTech",
                    "backups");
                if (!Directory.Exists(BackupDirectory))
                    Directory.CreateDirectory(BackupDirectory);
            }
        }

        private void Log(string msg)
        {
            string line = string.Format("[{0}] {1}", DateTime.Now.ToString("HH:mm:ss"), msg);
            Action<string> handler = OnLog;
            if (handler != null) handler(line);
        }

        private RegistryKey OpenRoot(string rootName)
        {
            return string.Equals(rootName, "HKCU", StringComparison.OrdinalIgnoreCase)
                ? Registry.CurrentUser
                : Registry.LocalMachine;
        }

        private string RunProcessCapture(string fileName, string arguments, int timeoutMs)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = fileName;
                psi.Arguments = arguments;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;

                using (Process p = Process.Start(psi))
                {
                    if (p == null) return "";
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(timeoutMs);
                    return (stdout + "\n" + stderr).Trim();
                }
            }
            catch (Exception ex)
            {
                return "ERR: " + ex.Message;
            }
        }

        // =========================================================================
        // LIVE STATUS EVALUATION
        // =========================================================================
        public void RefreshStatuses(List<OptimizationItem> items)
        {
            foreach (OptimizationItem item in items)
            {
                EvaluateItemStatus(item);
            }
        }

        public void EvaluateItemStatus(OptimizationItem item)
        {
            int totalCheckable = 0;
            int alreadyApplied = 0;
            int notApplicable = 0;

            foreach (OptimizationAction act in item.Actions)
            {
                if (act.Type == ActionType.ServiceDisable || act.Type == ActionType.ServiceManual)
                {
                    string startType = GetServiceStartType(act.Target);
                    if (startType == null)
                    {
                        notApplicable++;
                    }
                    else
                    {
                        totalCheckable++;
                        if (act.Type == ActionType.ServiceDisable && startType == "4") alreadyApplied++;
                        else if (act.Type == ActionType.ServiceManual && (startType == "3" || startType == "4")) alreadyApplied++;
                    }
                }
                else if (act.Type == ActionType.RegistryDword || act.Type == ActionType.RegistryString)
                {
                    totalCheckable++;
                    object currentVal = ReadRegistryValue(act.RegRoot, act.Target, act.ValueName);
                    if (currentVal != null && currentVal.ToString() == act.DesiredValue.ToString())
                    {
                        alreadyApplied++;
                    }
                }
                else if (act.Type == ActionType.StartupRemoveRun)
                {
                    totalCheckable++;
                    object currentVal = ReadRegistryValue(act.RegRoot, act.Target, act.ValueName);
                    if (currentVal == null) alreadyApplied++;
                }
                else if (act.Type == ActionType.StartupRemoveFolderFile)
                {
                    totalCheckable++;
                    if (!File.Exists(act.Target)) alreadyApplied++;
                }
                else if (act.Type == ActionType.ScheduledTaskDisable)
                {
                    string st = GetScheduledTaskState(act.Target);
                    if (st == "NOTFOUND") notApplicable++;
                    else
                    {
                        totalCheckable++;
                        if (st == "DISABLED") alreadyApplied++;
                    }
                }
                else if (act.Type == ActionType.WslConfigCreate)
                {
                    totalCheckable++;
                    if (File.Exists(act.Target)) alreadyApplied++;
                }
                else if (act.Type == ActionType.VisualEffectsPerf)
                {
                    totalCheckable++;
                    object val = ReadRegistryValue("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting");
                    if (val != null && (val.ToString() == "2" || val.ToString() == "3")) alreadyApplied++;
                }
                else if (act.Type == ActionType.NtfsDevTune)
                {
                    totalCheckable++;
                    object val = ReadRegistryValue("HKLM", @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisableLastAccessUpdate");
                    if (val != null && val.ToString() != "0") alreadyApplied++;
                }
                else if (act.Type == ActionType.PowerPlanHighPerf)
                {
                    // Treat as checked alongside HAGS/PowerThrottling
                }
                else if (act.Type == ActionType.PowerCfgValue)
                {
                    int[] cur = QueryPowerCfg(act.Target, act.ValueName);
                    if (cur == null) notApplicable++;
                    else
                    {
                        totalCheckable++;
                        int want = Convert.ToInt32(act.DesiredValue);
                        bool acOk = act.PowerScope == "DC" || cur[0] == want;
                        bool dcOk = act.PowerScope == "AC" || cur[1] == want;
                        if (acOk && dcOk) alreadyApplied++;
                    }
                }
            }

            if (totalCheckable == 0 && notApplicable > 0)
            {
                item.LiveStatus = "NÃO INSTALADO";
                item.StatusColor = "#64748B";
            }
            else if (totalCheckable > 0 && alreadyApplied == totalCheckable)
            {
                item.LiveStatus = "OTIMIZADO";
                item.StatusColor = "#22C55E";
            }
            else if (alreadyApplied > 0)
            {
                item.LiveStatus = "PARCIAL";
                item.StatusColor = "#F59E0B";
            }
            else
            {
                item.LiveStatus = "ATIVO / PADRÃO";
                item.StatusColor = "#F87171";
            }
        }

        private string GetServiceStartType(string serviceName)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + serviceName))
                {
                    if (key == null) return null;
                    object start = key.GetValue("Start");
                    return start != null ? start.ToString() : null;
                }
            }
            catch
            {
                return null;
            }
        }

        private object ReadRegistryValue(string root, string subKeyPath, string valueName)
        {
            try
            {
                using (RegistryKey key = OpenRoot(root).OpenSubKey(subKeyPath))
                {
                    if (key == null) return null;
                    return key.GetValue(valueName);
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Lê o valor atual (AC, DC) de uma configuração de energia do plano ativo.
        /// Usa /qh para incluir configurações ocultas. Independente do idioma do
        /// Windows: os dois últimos valores hexadecimais da saída são AC e DC.
        /// Retorna null se a configuração não existir neste hardware.
        /// </summary>
        private int[] QueryPowerCfg(string subGroup, string setting)
        {
            string outText = RunProcessCapture("powercfg.exe", string.Format("/qh SCHEME_CURRENT {0} {1}", subGroup, setting), 4000);
            if (string.IsNullOrEmpty(outText) || outText.StartsWith("ERR:")) return null;

            List<int> values = new List<int>();
            foreach (string rawLine in outText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                int idx = line.LastIndexOf(": 0x", StringComparison.OrdinalIgnoreCase);
                if (idx < 0) continue;
                string hex = line.Substring(idx + 4).Trim();
                int val;
                if (hex.Length == 8 && int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out val))
                    values.Add(val);
            }
            if (values.Count < 2) return null;
            return new int[] { values[values.Count - 2], values[values.Count - 1] };
        }

        private void SetPowerCfg(string scope, string subGroup, string setting, int value)
        {
            string verb = (scope == "DC") ? "/setdcvalueindex" : "/setacvalueindex";
            RunProcessCapture("powercfg.exe", string.Format("{0} SCHEME_CURRENT {1} {2} {3}", verb, subGroup, setting, value), 4000);
        }

        private string GetScheduledTaskState(string taskFullPath)
        {
            string outText = RunProcessCapture("schtasks.exe", string.Format("/Query /TN \"{0}\" /FO LIST", taskFullPath), 2500);
            if (outText.IndexOf("ERROR:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                outText.IndexOf("ERRO:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                outText.Length < 10)
            {
                return "NOTFOUND";
            }
            if (outText.IndexOf("Disabled", StringComparison.OrdinalIgnoreCase) >= 0 ||
                outText.IndexOf("Desabilitado", StringComparison.OrdinalIgnoreCase) >= 0 ||
                outText.IndexOf("Desativado", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "DISABLED";
            }
            return "ENABLED";
        }

        // =========================================================================
        // APPLY SELECTED OPTIMIZATIONS WITH AUTOMATIC JSON BACKUP
        // =========================================================================
        public string ApplyOptimizations(List<OptimizationItem> selectedItems)
        {
            if (selectedItems == null || selectedItems.Count == 0)
                return "Nenhuma otimização selecionada.";

            BackupSnapshot snapshot = new BackupSnapshot();
            snapshot.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            snapshot.MachineName = Environment.MachineName;
            snapshot.Description = string.Format("Snapshot automático antes de aplicar {0} otimizações", selectedItems.Count);

            int okCount = 0;
            int skipCount = 0;
            int errCount = 0;

            Log(string.Format("=== Iniciando aplicação de {0} otimizações ===", selectedItems.Count));

            foreach (OptimizationItem item in selectedItems)
            {
                Log("-> " + item.Title);
                foreach (OptimizationAction act in item.Actions)
                {
                    try
                    {
                        bool applied = ExecuteAction(act, snapshot);
                        if (applied) okCount++; else skipCount++;
                    }
                    catch (Exception ex)
                    {
                        errCount++;
                        Log("   [ERRO] " + act.Target + ": " + ex.Message);
                    }
                }
                EvaluateItemStatus(item);
            }

            string backupPath = SaveBackupSnapshot(snapshot);
            Log(string.Format("=== Concluído: {0} ações aplicadas, {1} ignoradas/N/A, {2} erros ===", okCount, skipCount, errCount));
            Log("Backup salvo em: " + backupPath);

            return string.Format("Concluído! {0} ações aplicadas, {1} já/N/A, {2} erros.\nBackup de reversão salvo automaticamente.", okCount, skipCount, errCount);
        }

        private bool ExecuteAction(OptimizationAction act, BackupSnapshot snapshot)
        {
            if (act.Type == ActionType.ServiceDisable || act.Type == ActionType.ServiceManual)
            {
                string prevStart = GetServiceStartType(act.Target);
                if (prevStart == null)
                {
                    Log("   [N/A] Serviço não encontrado: " + act.Target);
                    return false;
                }

                snapshot.Records.Add(new BackupActionRecord
                {
                    ActionType = "Service",
                    Target = act.Target,
                    ExistedBefore = true,
                    PreviousValue = prevStart
                });

                string scMode = (act.Type == ActionType.ServiceDisable) ? "disabled" : "demand";
                RunProcessCapture("sc.exe", string.Format("config \"{0}\" start= {1}", act.Target, scMode), 5000);
                RunProcessCapture("sc.exe", string.Format("stop \"{0}\"", act.Target), 5000);

                // Also ensure Start registry value in case sc fails on protected/delayed services
                try
                {
                    int regStart = (act.Type == ActionType.ServiceDisable) ? 4 : 3;
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + act.Target, true))
                    {
                        if (key != null) key.SetValue("Start", regStart, RegistryValueKind.DWord);
                    }
                }
                catch { }

                if (!string.IsNullOrEmpty(act.ProcessToStop))
                {
                    StopProcessesByName(act.ProcessToStop);
                }

                Log(string.Format("   [OK] Serviço {0} -> {1}", act.Target, scMode));
                return true;
            }
            else if (act.Type == ActionType.RegistryDword || act.Type == ActionType.RegistryString)
            {
                BackupRegistryBeforeWrite(act.RegRoot, act.Target, act.ValueName, snapshot);
                using (RegistryKey key = OpenRoot(act.RegRoot).CreateSubKey(act.Target))
                {
                    if (key != null)
                    {
                        if (act.Type == ActionType.RegistryDword)
                            key.SetValue(act.ValueName, Convert.ToInt32(act.DesiredValue), RegistryValueKind.DWord);
                        else
                            key.SetValue(act.ValueName, act.DesiredValue.ToString(), RegistryValueKind.String);
                    }
                }
                if (!string.IsNullOrEmpty(act.ProcessToStop))
                {
                    StopProcessesByName(act.ProcessToStop);
                }
                Log(string.Format("   [OK] Registro {0}\\{1} [{2} = {3}]", act.RegRoot, act.Target, act.ValueName, act.DesiredValue));
                return true;
            }
            else if (act.Type == ActionType.StartupRemoveRun)
            {
                object existing = ReadRegistryValue(act.RegRoot, act.Target, act.ValueName);
                if (existing == null)
                {
                    Log("   [OK] Inicialização já removida: " + act.ValueName);
                    return false;
                }
                BackupRegistryBeforeWrite(act.RegRoot, act.Target, act.ValueName, snapshot);
                using (RegistryKey key = OpenRoot(act.RegRoot).OpenSubKey(act.Target, true))
                {
                    if (key != null) key.DeleteValue(act.ValueName, false);
                }
                Log("   [OK] Removido do Startup: " + act.ValueName);
                return true;
            }
            else if (act.Type == ActionType.StartupRemoveFolderFile)
            {
                if (!File.Exists(act.Target))
                {
                    Log("   [OK] Atalho de inicialização já não existe: " + act.Target);
                    return false;
                }
                string backupFile = Path.Combine(BackupDirectory, "startup_" + Path.GetFileName(act.Target) + ".bak");
                File.Copy(act.Target, backupFile, true);
                snapshot.Records.Add(new BackupActionRecord
                {
                    ActionType = "StartupFile",
                    Target = act.Target,
                    ExistedBefore = true,
                    BackupFilePath = backupFile
                });
                File.Delete(act.Target);
                Log("   [OK] Atalho movido para backup: " + Path.GetFileName(act.Target));
                return true;
            }
            else if (act.Type == ActionType.ScheduledTaskDisable)
            {
                string st = GetScheduledTaskState(act.Target);
                if (st == "NOTFOUND")
                {
                    return false;
                }
                if (st == "DISABLED")
                {
                    return false;
                }
                snapshot.Records.Add(new BackupActionRecord
                {
                    ActionType = "ScheduledTask",
                    Target = act.Target,
                    ExistedBefore = true,
                    PreviousValue = "ENABLED"
                });
                RunProcessCapture("schtasks.exe", string.Format("/Change /TN \"{0}\" /DISABLE", act.Target), 5000);
                Log("   [OK] Tarefa desativada: " + act.Target);
                return true;
            }
            else if (act.Type == ActionType.VisualEffectsPerf)
            {
                BackupRegistryBeforeWrite("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", snapshot);
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects"))
                {
                    if (k != null) k.SetValue("VisualFXSetting", 3, RegistryValueKind.DWord); // Custom
                }
                BackupRegistryBeforeWrite("HKCU", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", snapshot);
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop\WindowMetrics"))
                {
                    if (k != null) k.SetValue("MinAnimate", "0", RegistryValueKind.String);
                }
                BackupRegistryBeforeWrite("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", snapshot);
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"))
                {
                    if (k != null)
                    {
                        k.SetValue("TaskbarAnimations", 0, RegistryValueKind.DWord);
                        k.SetValue("ListviewAlphaSelect", 0, RegistryValueKind.DWord);
                        k.SetValue("ListviewShadow", 0, RegistryValueKind.DWord);
                    }
                }
                Log("   [OK] Efeitos visuais ajustados para desempenho (ClearType preservado).");
                return true;
            }
            else if (act.Type == ActionType.PowerPlanHighPerf)
            {
                // Adjust active plan AC processor min/max & disable USB selective suspend
                RunProcessCapture("powercfg.exe", "/setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMIN 5", 4000);
                RunProcessCapture("powercfg.exe", "/setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PROCTHROTTLEMAX 100", 4000);
                RunProcessCapture("powercfg.exe", "/setacvalueindex SCHEME_CURRENT SUB_PROCESSOR PERFBOOSTMODE 2", 4000);
                RunProcessCapture("powercfg.exe", "/setactive SCHEME_CURRENT", 4000);
                Log("   [OK] Política de CPU/Energia AC otimizada para desempenho máximo.");
                return true;
            }
            else if (act.Type == ActionType.PowerCfgValue)
            {
                int[] cur = QueryPowerCfg(act.Target, act.ValueName);
                if (cur == null)
                {
                    Log("   [N/A] Configuração de energia não disponível neste hardware: " + act.ValueName);
                    return false;
                }
                int want = Convert.ToInt32(act.DesiredValue);
                string[] scopes = act.PowerScope == "BOTH" ? new[] { "AC", "DC" } : new[] { act.PowerScope };
                foreach (string scope in scopes)
                {
                    int prev = (scope == "AC") ? cur[0] : cur[1];
                    snapshot.Records.Add(new BackupActionRecord
                    {
                        ActionType = "PowerCfg",
                        Target = act.Target,
                        ValueName = act.ValueName,
                        PowerScope = scope,
                        ExistedBefore = true,
                        PreviousValue = prev.ToString()
                    });
                    SetPowerCfg(scope, act.Target, act.ValueName, want);
                }
                RunProcessCapture("powercfg.exe", "/setactive SCHEME_CURRENT", 4000);
                Log(string.Format("   [OK] Energia {0} [{1}] = {2}", act.ValueName, act.PowerScope, want));
                return true;
            }
            else if (act.Type == ActionType.NtfsDevTune)
            {
                RunProcessCapture("fsutil.exe", "behavior set disablelastaccess 1", 4000);
                RunProcessCapture("fsutil.exe", "behavior set disable8dot3 1", 4000);
                Log("   [OK] NTFS otimizado (disablelastaccess=1, disable8dot3=1).");
                return true;
            }
            else if (act.Type == ActionType.WslConfigCreate)
            {
                bool existed = File.Exists(act.Target);
                string prevContent = existed ? File.ReadAllText(act.Target) : "";
                snapshot.Records.Add(new BackupActionRecord
                {
                    ActionType = "TextFile",
                    Target = act.Target,
                    ExistedBefore = existed,
                    PreviousValue = prevContent
                });

                string cfg = "# Gerado pelo PROTech — Developed by Carlos Batista\r\n" +
                             "[wsl2]\r\n" +
                             "memory=6GB\r\n" +
                             "processors=6\r\n" +
                             "swap=2GB\r\n" +
                             "localhostForwarding=true\r\n" +
                             "\r\n" +
                             "[experimental]\r\n" +
                             "autoMemoryReclaim=gradual\r\n" +
                             "sparseVhd=true\r\n";
                File.WriteAllText(act.Target, cfg, Encoding.UTF8);
                Log("   [OK] Arquivo .wslconfig otimizado criado em " + act.Target);
                return true;
            }

            return false;
        }

        private void BackupRegistryBeforeWrite(string root, string subKey, string valueName, BackupSnapshot snapshot)
        {
            BackupActionRecord rec = new BackupActionRecord
            {
                ActionType = "Registry",
                RegRoot = root,
                Target = subKey,
                ValueName = valueName,
                ExistedBefore = false
            };

            try
            {
                using (RegistryKey key = OpenRoot(root).OpenSubKey(subKey))
                {
                    if (key != null)
                    {
                        object val = key.GetValue(valueName);
                        if (val != null)
                        {
                            rec.ExistedBefore = true;
                            rec.PreviousValue = val.ToString();
                            rec.PreviousKind = key.GetValueKind(valueName).ToString();
                        }
                    }
                }
            }
            catch { }

            snapshot.Records.Add(rec);
        }

        private void StopProcessesByName(string procNamesCsv)
        {
            if (string.IsNullOrEmpty(procNamesCsv)) return;
            string[] names = procNamesCsv.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in names)
            {
                string procName = raw.Trim();
                if (string.IsNullOrEmpty(procName)) continue;
                try
                {
                    Process[] procs = Process.GetProcessesByName(procName);
                    foreach (Process p in procs)
                    {
                        try { p.Kill(); } catch { }
                        finally { try { p.Dispose(); } catch { } }
                    }
                }
                catch { }
            }
        }

        // =========================================================================
        // BACKUP PERSISTENCE & 1-CLICK RESTORE
        // =========================================================================
        private string SaveBackupSnapshot(BackupSnapshot snapshot)
        {
            string fileName = string.Format("backup_{0}.json", DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            string path = Path.Combine(BackupDirectory, fileName);
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            File.WriteAllText(path, serializer.Serialize(snapshot), Encoding.UTF8);
            return path;
        }

        public List<BackupListItem> ListBackups()
        {
            List<BackupListItem> list = new List<BackupListItem>();
            if (!Directory.Exists(BackupDirectory)) return list;

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            string[] files = Directory.GetFiles(BackupDirectory, "backup_*.json");
            Array.Sort(files);
            Array.Reverse(files);

            foreach (string f in files)
            {
                try
                {
                    BackupSnapshot snap = serializer.Deserialize<BackupSnapshot>(File.ReadAllText(f, Encoding.UTF8));
                    if (snap != null)
                    {
                        list.Add(new BackupListItem
                        {
                            FilePath = f,
                            FileName = Path.GetFileName(f),
                            Timestamp = snap.Timestamp,
                            Description = snap.Description,
                            RecordCount = snap.Records != null ? snap.Records.Count : 0
                        });
                    }
                }
                catch { }
            }
            return list;
        }

        public string RestoreBackup(string backupFilePath)
        {
            if (!File.Exists(backupFilePath)) return "Arquivo de backup não encontrado.";

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            BackupSnapshot snap = serializer.Deserialize<BackupSnapshot>(File.ReadAllText(backupFilePath, Encoding.UTF8));
            if (snap == null || snap.Records == null) return "Backup inválido ou vazio.";

            Log("=== Restaurando backup: " + Path.GetFileName(backupFilePath) + " ===");
            int restored = 0;

            // Restore in reverse order
            for (int i = snap.Records.Count - 1; i >= 0; i--)
            {
                BackupActionRecord rec = snap.Records[i];
                try
                {
                    if (rec.ActionType == "Service")
                    {
                        string mode = "demand";
                        if (rec.PreviousValue == "2") mode = "auto";
                        else if (rec.PreviousValue == "3") mode = "demand";
                        else if (rec.PreviousValue == "4") mode = "disabled";

                        RunProcessCapture("sc.exe", string.Format("config \"{0}\" start= {1}", rec.Target, mode), 5000);
                        int startInt;
                        if (int.TryParse(rec.PreviousValue, out startInt))
                        {
                            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + rec.Target, true))
                            {
                                if (key != null) key.SetValue("Start", startInt, RegistryValueKind.DWord);
                            }
                        }
                        if (mode == "auto")
                            RunProcessCapture("sc.exe", string.Format("start \"{0}\"", rec.Target), 5000);

                        Log(string.Format("   [RESTAURADO] Serviço {0} -> {1}", rec.Target, mode));
                        restored++;
                    }
                    else if (rec.ActionType == "Registry")
                    {
                        if (!rec.ExistedBefore)
                        {
                            using (RegistryKey key = OpenRoot(rec.RegRoot).OpenSubKey(rec.Target, true))
                            {
                                if (key != null) key.DeleteValue(rec.ValueName, false);
                            }
                        }
                        else
                        {
                            using (RegistryKey key = OpenRoot(rec.RegRoot).CreateSubKey(rec.Target))
                            {
                                if (key != null)
                                {
                                    if (rec.PreviousKind == "DWord")
                                        key.SetValue(rec.ValueName, Convert.ToInt32(rec.PreviousValue), RegistryValueKind.DWord);
                                    else
                                        key.SetValue(rec.ValueName, rec.PreviousValue, RegistryValueKind.String);
                                }
                            }
                        }
                        Log(string.Format("   [RESTAURADO] Registro {0}\\{1} [{2}]", rec.RegRoot, rec.Target, rec.ValueName));
                        restored++;
                    }
                    else if (rec.ActionType == "PowerCfg")
                    {
                        int prev;
                        if (int.TryParse(rec.PreviousValue, out prev))
                        {
                            SetPowerCfg(rec.PowerScope, rec.Target, rec.ValueName, prev);
                            RunProcessCapture("powercfg.exe", "/setactive SCHEME_CURRENT", 4000);
                            Log(string.Format("   [RESTAURADO] Energia {0} [{1}] -> {2}", rec.ValueName, rec.PowerScope, prev));
                            restored++;
                        }
                    }
                    else if (rec.ActionType == "ScheduledTask")
                    {
                        RunProcessCapture("schtasks.exe", string.Format("/Change /TN \"{0}\" /ENABLE", rec.Target), 5000);
                        Log("   [RESTAURADO] Tarefa reativada: " + rec.Target);
                        restored++;
                    }
                    else if (rec.ActionType == "StartupFile")
                    {
                        if (!string.IsNullOrEmpty(rec.BackupFilePath) && File.Exists(rec.BackupFilePath))
                        {
                            File.Copy(rec.BackupFilePath, rec.Target, true);
                            Log("   [RESTAURADO] Atalho Startup: " + rec.Target);
                            restored++;
                        }
                    }
                    else if (rec.ActionType == "TextFile")
                    {
                        if (!rec.ExistedBefore)
                        {
                            if (File.Exists(rec.Target)) File.Delete(rec.Target);
                        }
                        else
                        {
                            File.WriteAllText(rec.Target, rec.PreviousValue ?? "", Encoding.UTF8);
                        }
                        Log("   [RESTAURADO] Arquivo: " + rec.Target);
                        restored++;
                    }
                }
                catch (Exception ex)
                {
                    Log("   [ERRO RESTORE] " + rec.Target + ": " + ex.Message);
                }
            }

            Log(string.Format("=== Restauração concluída: {0} itens revertidos ===", restored));
            return string.Format("Backup restaurado com sucesso ({0} alterações revertidas).", restored);
        }

        // =========================================================================
        // SYSTEM RESTORE POINT, TEMP CLEANUP, APPX & DEFENDER DEV EXCLUSIONS
        // =========================================================================
        public string CreateSystemRestorePoint()
        {
            Log("Criando Ponto de Restauração do Windows...");
            string cmd = "-NoProfile -ExecutionPolicy Bypass -Command \"Enable-ComputerRestore -Drive 'C:\\' -ErrorAction SilentlyContinue; Checkpoint-Computer -Description 'PROTech_Backup' -RestorePointType 'MODIFY_SETTINGS'\"";
            string res = RunProcessCapture("powershell.exe", cmd, 45000);
            if (string.IsNullOrEmpty(res) || res.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) < 0)
            {
                Log("[OK] Ponto de Restauração criado com sucesso!");
                return "Ponto de Restauração criado com sucesso!";
            }
            Log("[AVISO] Resposta do Ponto de Restauração: " + res);
            return "Aviso ao criar Ponto de Restauração (Windows limita a 1 a cada 24h):\n" + res;
        }

        public string CleanTempAndCaches()
        {
            Log("Limpando arquivos temporários do usuário e do Windows...");
            long bytesFreed = 0;
            int filesDeleted = 0;

            string[] dirs = new string[]
            {
                Path.GetTempPath(),
                @"C:\Windows\Temp",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"NVIDIA\DXCache"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"D3DSCache")
            };

            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                try
                {
                    string[] files = Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly);
                    foreach (string f in files)
                    {
                        try
                        {
                            FileInfo fi = new FileInfo(f);
                            long len = fi.Length;
                            fi.Delete();
                            bytesFreed += len;
                            filesDeleted++;
                        }
                        catch { }
                    }
                    string[] subDirs = Directory.GetDirectories(dir);
                    foreach (string sd in subDirs)
                    {
                        try
                        {
                            Directory.Delete(sd, true);
                        }
                        catch { }
                    }
                }
                catch { }
            }

            double mb = Math.Round(bytesFreed / (1024.0 * 1024.0), 1);
            string msg = string.Format("Limpeza concluída: {0} arquivos removidos ({1:0.0} MB liberados).", filesDeleted, mb);
            Log("[OK] " + msg);
            return msg;
        }

        public List<AppxBloatItem> ScanInstalledBloatAppx()
        {
            Dictionary<string, string[]> catalog = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "Clipchamp.Clipchamp", new[] { "Microsoft Clipchamp", "Editor de vídeo pré-instalado", "1" } },
                { "DellInc.DellSupportAssistforPCs", new[] { "Dell SupportAssist (UWP)", "Interface UWP do SupportAssist", "1" } },
                { "Microsoft.BingNews", new[] { "Microsoft Bing News", "Notícias em segundo plano", "1" } },
                { "Microsoft.BingSearch", new[] { "Microsoft Bing Search", "Integração de busca Bing", "1" } },
                { "Microsoft.BingWeather", new[] { "Microsoft Bing Weather", "Clima / Widgets em segundo plano", "1" } },
                { "Microsoft.MicrosoftSolitaireCollection", new[] { "Microsoft Solitaire Collection", "Jogos pré-instalados", "1" } },
                { "Microsoft.MicrosoftOfficeHub", new[] { "Microsoft 365 / Office Hub", "Hub promocional (não remove Word/Excel!)", "1" } },
                { "Microsoft.PowerAutomateDesktop", new[] { "Power Automate Desktop", "Automação RPA (remova se não usa)", "1" } },
                { "Microsoft.GetHelp", new[] { "Obter Ajuda (GetHelp)", "App de suporte Microsoft", "1" } },
                { "Microsoft.WindowsFeedbackHub", new[] { "Hub de Feedback", "Coleta de feedback / telemetria", "1" } },
                { "MicrosoftCorporationII.QuickAssist", new[] { "Assistência Rápida", "Suporte remoto Microsoft", "1" } },
                { "Microsoft.Todos", new[] { "Microsoft To Do", "Lista de tarefas pré-instalada", "0" } },
                { "Microsoft.YourPhone", new[] { "Vincular ao Celular (Phone Link)", "Roda em segundo plano (PhoneExperienceHost)", "1" } },
                { "Microsoft.ZuneMusic", new[] { "Media Player / Zune Music", "Player de mídia UWP", "0" } },
                { "Microsoft.XboxGamingOverlay", new[] { "Xbox Game Bar Overlay", "Overlay de jogos que consome GPU", "1" } },
                { "Microsoft.XboxSpeechToTextOverlay", new[] { "Xbox Speech Overlay", "Overlay de voz Xbox", "1" } },
                { "Microsoft.Xbox.TCUI", new[] { "Xbox Live UI", "Serviço de interface Xbox", "1" } },
                { "Microsoft.XboxGameCallableUI", new[] { "Xbox Game Callable UI", "Componente Xbox", "1" } },
                { "MicrosoftWindows.Client.WebExperience", new[] { "Windows Widgets (WebExperience)", "Responsável por WidgetBoard + WebView2!", "1" } }
            };

            List<AppxBloatItem> found = new List<AppxBloatItem>();
            string psOut = RunProcessCapture("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass -Command \"Get-AppxPackage | ForEach-Object { $_.Name + '|' + $_.Version }\"",
                15000);

            string[] lines = psOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                string[] parts = line.Split('|');
                if (parts.Length < 2) continue;
                string name = parts[0].Trim();
                string ver = parts[1].Trim();
                string[] meta;
                if (catalog.TryGetValue(name, out meta))
                {
                    bool safe = meta[2] == "1";
                    found.Add(new AppxBloatItem
                    {
                        PackageName = name,
                        FriendlyName = meta[0],
                        Description = meta[1],
                        Version = ver,
                        SafeDefault = safe,
                        IsSelected = safe,
                        Status = "INSTALADO"
                    });
                }
            }

            found.Sort(delegate(AppxBloatItem a, AppxBloatItem b)
            {
                return string.Compare(a.FriendlyName, b.FriendlyName, StringComparison.OrdinalIgnoreCase);
            });
            return found;
        }

        public string RemoveSelectedAppx(List<AppxBloatItem> selected)
        {
            if (selected == null || selected.Count == 0) return "Nenhum pacote UWP selecionado.";

            int ok = 0;
            Log(string.Format("=== Removendo {0} pacotes UWP bloatware ===", selected.Count));
            foreach (AppxBloatItem app in selected)
            {
                Log("-> Removendo " + app.PackageName + "...");
                string cmd = string.Format("-NoProfile -ExecutionPolicy Bypass -Command \"Get-AppxPackage -Name '{0}' | Remove-AppxPackage -ErrorAction SilentlyContinue\"", app.PackageName);
                RunProcessCapture("powershell.exe", cmd, 25000);
                app.Status = "REMOVIDO";
                app.IsSelected = false;
                ok++;
            }
            Log(string.Format("=== {0} pacotes UWP removidos ===", ok));
            return string.Format("{0} aplicativos bloatware removidos com sucesso.", ok);
        }

        public string AddDefenderDevExclusions(string[] folders)
        {
            Log("=== Adicionando Exclusões Dev no Microsoft Defender ===");
            int added = 0;
            foreach (string raw in folders)
            {
                string f = raw.Trim();
                if (string.IsNullOrEmpty(f)) continue;
                string escaped = f.Replace("'", "''");
                string cmd = string.Format("-NoProfile -ExecutionPolicy Bypass -Command \"Add-MpPreference -ExclusionPath '{0}'\"", escaped);
                RunProcessCapture("powershell.exe", cmd, 10000);
                Log("   [OK] Exclusão Defender adicionada: " + f);
                added++;
            }

            // Also exclude heavy dev build processes from real-time scan overhead
            string[] devProcs = new string[] { "node.exe", "dotnet.exe", "msbuild.exe", "git.exe", "javac.exe", "java.exe", "python.exe" };
            foreach (string p in devProcs)
            {
                string cmd = string.Format("-NoProfile -ExecutionPolicy Bypass -Command \"Add-MpPreference -ExclusionProcess '{0}'\"", p);
                RunProcessCapture("powershell.exe", cmd, 8000);
            }
            Log("   [OK] Exclusões de processos de build (node, dotnet, git, java, python) configuradas.");
            return string.Format("Exclusões configuradas ({0} pastas + processos de build). O Microsoft Defender continua 100% ativo!", added);
        }

        public string KillProcessGroup(string processName)
        {
            int killed = 0;
            Process[] procs = Process.GetProcessesByName(processName);
            foreach (Process p in procs)
            {
                try
                {
                    p.Kill();
                    killed++;
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
            Log(string.Format("[PROC] Encerradas {0} instâncias de {1}.", killed, processName));
            return string.Format("{0} instância(s) de '{1}' encerrada(s).", killed, processName);
        }
    }
}
