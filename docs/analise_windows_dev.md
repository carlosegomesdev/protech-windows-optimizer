# Relatório Técnico de Análise — Windows 11 Pro (Perfil Dev / Analista de Sistemas)

> [!IMPORTANT]
> Este diagnóstico foi coletado diretamente do seu sistema atual (**Dell G15 5530 — Windows 11 Pro Build 26300**). Todas as recomendações abaixo preservam integralmente seu ambiente de trabalho e desenvolvimento (VS Code, Antigravity, Claude, TOTVS WebAgent, FortiClient VPN, Java 8, .NET 8/10 e Microsoft Defender).

---

## 1. Resumo de Hardware e Estado Atual

| Componente | Especificação Detectada | Estado Atual na Coleta |
| :--- | :--- | :--- |
| **Equipamento** | Dell G15 5530 | Plano de Energia: `Balanced` (S0ix Modern Standby) |
| **Sistema Operacional** | Microsoft Windows 11 Pro (Build 26300, 64-bit) | 90 instâncias `svchost` ativas |
| **Processador (CPU)** | 13th Gen Intel Core i5-13450HX (10 cores / 16 threads) | **37% de carga contínua** |
| **Memória RAM** | 23,69 GB utilizáveis (24 GB instalados) | **17,6 GB em uso (74%)** • apenas 6,1 GB livres • `Memory Compression` em 572,5 MB |
| **GPU Dedicada** | NVIDIA GeForce RTX 3050 6GB Laptop GPU (Driver 616.87) | **27% GPU / 30% Memória** • 259 MiB VRAM • 42 °C • 5,1 W |
| **GPU Integrada** | Intel UHD Graphics (Driver 32.0.101.7088) | 1920×1080 @ 120 Hz |
| **Armazenamento** | SSD NVMe C: 930,35 GB | 575,87 GB livres (saudável) |

---

## 2. Principais Gargalos Encontrados (Por Categoria)

### A. Stack de Bloatware Dell & Alienware (~1,65 GB de RAM + Alto Uso de CPU)

Este é o maior desperdício invisível de recursos rodando 24/7 no seu notebook:

| Processo / Serviço | RAM (Working Set) | CPU Acumulada | Ação Recomendada |
| :--- | ---: | ---: | :--- |
| `SupportAssistAgent` (Serviço `SupportAssistAgent`) | 390,6 MB | Contínuo | **Desativar** (Seguro) |
| `Dell.TechHub.Instrumentation.SubAgent` (`DellTechHub`) | 282,9 MB | Contínuo | **Desativar** (Seguro) |
| `AlienFXSubAgent` (RGB / Alienware) | 187,5 MB | **118,7 s (7º maior)** | **Desativar** (Moderado*) |
| `AWPerformance.UCSubAgent` | 165,3 MB | 19,7 s | **Desativar** (Moderado*) |
| `AWCC.UCSubAgent` (Alienware Command Center) | 147,0 MB | 47,7 s | **Desativar** (Moderado*) |
| `Dell.TechHub.Analytics.SubAgent` | 137,9 MB | Contínuo | **Desativar** (Seguro) |
| `Dell.TechHub.Diagnostics.SubAgent` | 136,5 MB | Contínuo | **Desativar** (Seguro) |
| `Dell.CoreServices.Client` | 135,9 MB | Contínuo | **Desativar** (Seguro) |
| `GameEyeApp` | 74,1 MB | 7,5 s | **Desativar** (Seguro) |
| Serviços `DellClientManagementService`, `DellConnectedServiceDelivery`, `XTU3SERVICE` | Adicional | Contínuo | **Desativar** (Seguro) |

> [!NOTE]
> *Sobre o **Alienware Command Center (AWCC)**: ele controla o perfil térmico "G-Mode" e o RGB do teclado no Dell G15. Se desativado, o controle de ventoinhas volta a ser gerenciado automaticamente pelo BIOS da Dell (estável e seguro), liberando ~570 MB de RAM e quase 200 segundos de CPU.*

---

### B. Windows 11 AI, Widgets, WebView2, Copilot e Telemetria (~1,4+ GB de RAM + GPU)

- **`msedgewebview2` (21 processos simultâneos)**: consumindo **734,3 MB (Working Set) / 1.421,5 MB (Private Memory)** e **120,6 s de CPU**. Alimentado por Widgets, Copilot e recursos em segundo plano do Edge/Office.
- **`copilotapphost` + `copilotapp` (10 processos)**: **311,9 MB Working Set / 518 MB Private Memory** + 31,2 s de CPU.
- **`WidgetBoard`**: **158,2 MB** só para manter o painel de notícias/clima na barra de tarefas.
- **`SearchHost` + `WSearch` (Windows Search Indexer)**: **169,6 MB** + indexação contínua de arquivos em disco (pesado quando há repositórios com `node_modules` / builds).
- **Serviços de Telemetria e Overhead Ativos**:
  - `DiagTrack` (Telemetria Microsoft)
  - `WSAIFabricSvc` (Windows AI Components Host)
  - `whesvc` (Windows Health and Optimized Experiences)
  - `InventorySvc` (Inventário e Telemetria de Compatibilidade)
  - `SysMain` (Superfetch — desnecessário em SSD NVMe; consome RAM e I/O)
  - `DoSvc` (Otimização de Entrega P2P do Windows Update)
  - `DPS`, `PcaSvc`, `DusmSvc`, `CDPSvc`, `PhoneSvc`, `lfsvc`, `TrkWks`
  - `dptftcs` (Intel Dynamic Tuning Telemetry) e `IntelGraphicsSoftwareService`
- **14 Tarefas Agendadas de Telemetria Ativas**: `Consolidator`, `UsbCeip`, `Microsoft Compatibility Appraiser Exp`, `MareBackup`, `DmClient`, `SustainabilityTelemetry`, `XblGameSaveTask`, `SoftLanding*`, além de 10 tarefas em segundo plano do Office.

---

### C. Inicialização Pesada e Aplicativos em Segundo Plano

Itens configurados para iniciar automaticamente no boot/logon (`HKCU\Run`, `HKLM\Run` e pasta Startup):

| Item de Inicialização | Impacto Detectado | Recomendação |
| :--- | :--- | :--- |
| **`OneDrive`** | **#1 em CPU do PC (760,2 s!)** + **953,3 MB RAM** | Desativar inicialização automática (abrir sob demanda) |
| **`MicrosoftEdgeAutoLaunch`** | Pré-carrega Edge oculto (`msedge` está usando **4,4 GB RAM** em 25 processos!) | Desativar Startup Boost + Background Mode |
| **`GoogleChromeAutoLaunch`** | Pré-carrega Chrome no logon (**1,41 GB RAM** em 15 processos) | Desativar inicialização automática + Background Mode |
| **`AnyDesk` (Serviço Auto + Atalho Startup)** | Roda 24/7 em segundo plano | Mudar serviço para `Manual` e remover do Startup |
| **`MSTeams` (`ms-teams`)** | **313 MB RAM** no boot | Opcional: iniciar sob demanda |
| **`Gather`** | Auto-start no logon | Opcional: iniciar sob demanda |
| **`SunJavaUpdateSched` (`jusched.exe`)** | Verificador legado do Java 8 | **Desativar** (não afeta o runtime Java!) |

---

### D. GPU (RTX 3050 + Intel UHD), Efeitos Visuais e Virtualização

1. **`GameDVR_Enabled = 1`**: O gancho de gravação em segundo plano do Xbox Game Bar está **ativo**, interceptando frames DirectX/OpenGL e consumindo ciclos de GPU/VRAM.
2. **`EnableTransparency = 1` + Efeitos Visuais padrão**: O `dwm.exe` (Desktop Window Manager) consome **667,1 MB de memória privada** e mantém aceleração constante de GPU para transparências Mica/Acrylic e animações.
3. **RTX 3050 acordando em 27% no desktop**: Navegadores Chromium (`msedge`, `chrome`, `msedgewebview2`), `Spotify` (844 MB), `Antigravity` e `Claude` disputam composição de GPU. Desativar Background Apps, GameDVR, Transparência e Startup Boost reduz drasticamente picos de GPU e consumo elétrico/térmico.
4. **Hardware-Accelerated GPU Scheduling (`HwSchMode`)**: Não configurado explicitamente — ativar (`2`) reduz latência de fila entre CPU e RTX 3050.
5. **Integridade de Memória (`HVCI = 1`)**: Ativa no sistema (adiciona ~5%–10% de overhead de CPU). Classificada no app como **Avançado / Opcional** com aviso de segurança explícito.

---

### E. Bloatware UWP Detectado (Apps Pré-Instalados Desnecessários)

Detectados 20+ pacotes UWP removíveis com segurança sem afetar a Microsoft Store ou ferramentas Dev:
- `Clipchamp.Clipchamp`, `DellInc.DellSupportAssistforPCs`
- `Microsoft.BingNews`, `Microsoft.BingSearch`, `Microsoft.BingWeather`
- `Microsoft.MicrosoftSolitaireCollection`, `Microsoft.MicrosoftOfficeHub`, `Microsoft.PowerAutomateDesktop`
- `Microsoft.GetHelp`, `Microsoft.WindowsFeedbackHub`, `MicrosoftCorporationII.QuickAssist`, `Microsoft.Todos`
- `Microsoft.YourPhone`, `Microsoft.ZuneMusic`, `Microsoft.Windows.PeopleExperienceHost`
- `Microsoft.Xbox.TCUI`, `Microsoft.XboxGameCallableUI`, `Microsoft.XboxGamingOverlay`, `Microsoft.XboxIdentityProvider`, `Microsoft.XboxSpeechToTextOverlay`
- `MicrosoftWindows.Client.WebExperience` (Widgets)

---

## 3. Ferramentas de Trabalho e Desenvolvimento Protegidas

O aplicativo otimizador foi projetado com **lista de proteção estrita** para nunca quebrar seu ambiente profissional:

- **Desenvolvimento & IA**: `Visual Studio Code`, `Antigravity`, `Claude` (`CoworkVMServiceStore`), `GitHub Copilot CLI`, `.NET 8 / 10 Desktop Runtimes`.
- **Ambiente Corporativo**: `FortiClient VPN` (`FA_Scheduler`), `TOTVS WebAgent`, `Java 8 Runtime` (apenas o atualizador `jusched.exe` é alvo), `Microsoft 365`.
- **Segurança**: `Windows Defender` (`WinDefend` / `MsMpEng`) permanece **100% ativo** — em vez de desativá-lo, o app oferece um módulo de **Exclusões Dev no Defender** (pastas de código, `node_modules`, `.git`, `bin/obj`, `.nuget`) para eliminar travamentos de CPU/RAM durante compilações.

---

## 4. Estimativa de Ganho Após Otimização Recomendada

| Recurso | Cenário Atual | Ganho Estimado (Perfil Seguro + Recomendado) |
| :--- | :--- | :--- |
| **Memória RAM** | ~17,6 GB em uso (74%) | **-3,5 GB a -5,5 GB liberados** (bloatware Dell/AWCC + Copilot/Widgets/WebView2 + OneDrive/Edge/AnyDesk em idle + purge de Working Set/Standby) |
| **CPU em Idle / Background** | ~37% | **-15% a -25% menos carga de fundo** (fim de telemetria, indexação excessiva, AlienFX/SupportAssist e sincronização contínua) |
| **GPU (RTX 3050 + Intel UHD)** | 27% no desktop / DWM 667 MB | **Redução forte de wake-ups da RTX 3050** (sem GameDVR, sem transparência DWM, sem Edge/Chrome em background, HAGS otimizado) |
