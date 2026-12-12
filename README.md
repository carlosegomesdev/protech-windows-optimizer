# PROTech — Windows 11 Dev Optimizer

**Developed by Carlos Batista**

Aplicativo nativo em **C# + WPF (.NET Framework 4.8)** projetado para otimizar o Windows 11 com perfil de **Analista de Sistemas e Desenvolvedor**, reduzindo consumo de Memória RAM, CPU e GPU sem afetar ferramentas profissionais.

## Instalação (Setup Oficial)

Baixe o **`PROTech-Setup.exe`** da [última Release](https://github.com/carlosegomesdev/protech-windows-optimizer/releases/latest) e execute-o (duplo clique) para iniciar o assistente de instalação do **PROTech**:
- Instala em `C:\Program Files\PROTech` (pasta configurável)
- Cria atalhos na **Área de Trabalho** e **Menu Iniciar** com o logo oficial **PROTech**
- Registra em **Configurações do Windows > Aplicativos Instalados** com **Desinstalador integrado (`Uninstall.exe`)**
- Instalador 100% autocontido (arquivo único distribuível)
- **Atualização automática**: depois de instalado, o PROTech verifica as Releases ao abrir, baixa a nova versão, confere o hash SHA-256 e se atualiza (na hora ou ao fechar). Também há o botão **⟳ Verificar Atualizações** no rodapé.

## Principais Recursos

1. **Dashboard, Monitor & Temperaturas de Hardware**: CPU %, Memória RAM, GPU NVIDIA RTX (`nvidia-smi`), **Temperaturas em Tempo Real** (CPU via Dell BIOS WMI / ACPI, GPU RTX + Clocks/Watts, SSD NVMe via Windows IOCTL/SMART, e rotação das Ventoinhas CPU/GPU em RPM) com registro de Mín/Máx da sessão.
2. **25 Otimizações Categorizadas**: Dell/OEM bloatware, Telemetria & IA Win11, Serviços ociosos, Inicialização/Navegadores, GPU/DWM/GameDVR/HAGS e Perfil Dev (NTFS + `.wslconfig`).
3. **Otimizador de RAM Nativo (Win32 P/Invoke)**: `EmptyWorkingSet` + purga da *Standby Memory List*.
4. **Removedor Seguro de Bloatware UWP**: Remove apps desnecessários preservando a Microsoft Store.
5. **Exclusões Dev no Microsoft Defender**: Mantém o antivírus 100% ativo reduzindo travamentos em builds.
6. **Backup JSON Automático + Reversão em 1 Clique**: Todas as alterações são totalmente reversíveis.
7. **Modo Eco & Térmico**: preset de 1 clique que reduz a carga, a temperatura e o consumo do hardware: EPP equilibrado, Turbo Boost opcional desligado, EcoQoS para apps em 2º plano, Defender com varreduras limitadas a 20% de CPU, navegadores em modo eficiência e economia de energia em PCIe/USB. Os ajustes de energia (`powercfg`) também entram no backup.
8. **Monitor de baixo consumo**: os sensores pesados (`nvidia-smi` + WMI) só rodam nas abas Dashboard/Temperaturas, a cada 10 s (30 s na bateria), e o monitor pausa com a janela minimizada, para não manter a GPU RTX acordada.
9. **Execução na Bandeja**: ao minimizar, o PROTech sai da barra de tarefas e fica na bandeja (ao lado do relógio) com o monitor pausado. Clique no ícone para abrir; o botão direito oferece *Liberar Memória RAM*, *Verificar Atualizações* e *Sair*.

## Como Recompilar (App + Instalador)

Compila o `dist\PROTech.exe` e o `dist\PROTech-Setup.exe` com o compilador nativo do Windows (.NET Framework 4.8):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1                    # build local "dev" (v0.0.0, sem auto-update)
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Version 1.2.0     # build com versão
```

## Publicando uma Nova Versão (Colaboradores)

O deploy é automático pelo GitHub Actions ([.github/workflows/release.yml](.github/workflows/release.yml)). Escolha **uma** das formas:

1. **Pelo GitHub**: *Releases > Draft a new release*, crie a tag `vX.Y.Z` (ex: `v1.2.0`) e clique em **Publish release**.
2. **Pelo terminal**:
   ```bash
   git tag v1.2.0
   git push origin v1.2.0
   ```

Em poucos minutos o CI compila a versão, anexa `PROTech.exe`, `PROTech-Setup.exe` e os arquivos `.sha256` à Release, e todos os PROTech instalados passam a se atualizar sozinhos.

- A versão da tag precisa ser **maior** que a anterior (versionamento semântico).
- Releases marcadas como *pre-release* ou *draft* **não** são distribuídas pelo auto-update.
- Todo push e pull request na `main` também roda uma compilação de verificação ([build.yml](.github/workflows/build.yml)).
