using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace WinDevOptimizer
{
    public enum ActionType
    {
        ServiceDisable,
        ServiceManual,
        RegistryDword,
        RegistryString,
        StartupRemoveRun,
        StartupRemoveFolderFile,
        ScheduledTaskDisable,
        PowerPlanHighPerf,
        VisualEffectsPerf,
        NtfsDevTune,
        WslConfigCreate,
        PowerCfgValue       // Target = subgrupo (ex: SUB_PROCESSOR), ValueName = configuração (ex: PERFEPP)
    }

    public class OptimizationAction
    {
        public ActionType Type { get; set; }
        public string Target { get; set; }          // Service name, RegPath, Task full path, File path
        public string ValueName { get; set; }       // Registry value name or Startup value name
        public object DesiredValue { get; set; }    // Registry DWORD/String value
        public string RegRoot { get; set; }         // HKLM or HKCU
        public string ProcessToStop { get; set; }   // Optional process name to stop when disabling service/app
        public string PowerScope { get; set; }      // PowerCfgValue: "AC", "DC" ou "BOTH"

        public OptimizationAction()
        {
            Target = "";
            ValueName = "";
            RegRoot = "HKLM";
            ProcessToStop = "";
            PowerScope = "BOTH";
        }
    }

    public class OptimizationItem : INotifyPropertyChanged
    {
        private bool _isSelected;
        private string _liveStatus;
        private string _statusColor;

        public string Id { get; set; }
        public string Title { get; set; }
        public string Category { get; set; }
        public string RiskLevel { get; set; }       // Seguro, Moderado, Avançado
        public string RiskColor { get; set; }
        public string ImpactBadge { get; set; }     // e.g. "RAM + CPU", "GPU + RAM", "CPU + Disco"
        public string EstimatedGain { get; set; }   // e.g. "~950 MB RAM"
        public string Description { get; set; }
        public bool RecommendedDefault { get; set; }
        public bool EcoPreset { get; set; }          // Incluído no preset "Modo Eco" (menos calor/consumo)
        public List<string> ConflictsWith { get; set; } // Ids de itens com efeito oposto
        public List<OptimizationAction> Actions { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged("IsSelected");
                }
            }
        }

        public string LiveStatus
        {
            get { return _liveStatus; }
            set
            {
                if (_liveStatus != value)
                {
                    _liveStatus = value;
                    OnPropertyChanged("LiveStatus");
                }
            }
        }

        public string StatusColor
        {
            get { return _statusColor; }
            set
            {
                if (_statusColor != value)
                {
                    _statusColor = value;
                    OnPropertyChanged("StatusColor");
                }
            }
        }

        public OptimizationItem()
        {
            Actions = new List<OptimizationAction>();
            ConflictsWith = new List<string>();
            _liveStatus = "VERIFICANDO...";
            _statusColor = "#94A3B8";
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propName));
        }
    }

    public class AppxBloatItem : INotifyPropertyChanged
    {
        private bool _isSelected;
        private string _status;

        public string PackageName { get; set; }
        public string FriendlyName { get; set; }
        public string Version { get; set; }
        public string Description { get; set; }
        public bool SafeDefault { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged("IsSelected");
                }
            }
        }

        public string Status
        {
            get { return _status; }
            set
            {
                if (_status != value)
                {
                    _status = value;
                    OnPropertyChanged("Status");
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propName));
        }
    }

    public class BackupActionRecord
    {
        public string ActionType { get; set; }
        public string Target { get; set; }
        public string RegRoot { get; set; }
        public string ValueName { get; set; }
        public bool ExistedBefore { get; set; }
        public string PreviousValue { get; set; }
        public string PreviousKind { get; set; }
        public string BackupFilePath { get; set; }
        public string PowerScope { get; set; }      // PowerCfg: "AC" ou "DC"
    }

    public class BackupSnapshot
    {
        public string Timestamp { get; set; }
        public string MachineName { get; set; }
        public string Description { get; set; }
        public List<BackupActionRecord> Records { get; set; }

        public BackupSnapshot()
        {
            Records = new List<BackupActionRecord>();
        }
    }

    public class BackupListItem
    {
        public string FilePath { get; set; }
        public string FileName { get; set; }
        public string Timestamp { get; set; }
        public string Description { get; set; }
        public int RecordCount { get; set; }
    }
}
