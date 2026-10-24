using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một kịch bản trên tab Khung nhìn (bật = tạo bản vẽ theo kịch bản này).</summary>
    public sealed class ScenarioOptionViewModel : ObservableObject
    {
        private bool _isChecked;

        internal ScenarioOptionViewModel(ViewTemplate template, bool isChecked)
        {
            Id = template.Id;
            Name = template.Name;
            Group = template.Group;
            _isChecked = isChecked;
        }

        public string Id { get; }

        public string Name { get; }

        public string Group { get; }

        public bool IsChecked
        {
            get => _isChecked;
            set => SetProperty(ref _isChecked, value);
        }
    }

    /// <summary>Tầng chọn để tạo bản vẽ kịch bản ("" = mọi tầng đã có mặt bằng).</summary>
    public sealed class ScenarioLevelOption
    {
        internal ScenarioLevelOption(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }

        public string Name { get; }

        public override string ToString() => Name;
    }

    /// <summary>Phần "Kịch bản bản vẽ" của tab Khung nhìn (R5a): chọn kịch bản + tầng + đặt vào khung → TPA_SCENARIO_VIEW.</summary>
    public sealed partial class ProjectViewModel
    {
        private ScenarioLevelOption? _scenarioLevel;
        private bool _scenarioWithSheet = true;
        private ICommand? _createScenarioCommand;
        private ICommand? _editTemplatesCommand;

        public ObservableCollection<ScenarioOptionViewModel> Scenarios { get; } = new ObservableCollection<ScenarioOptionViewModel>();

        public ObservableCollection<ScenarioLevelOption> ScenarioLevels { get; } = new ObservableCollection<ScenarioLevelOption>();

        public ScenarioLevelOption? ScenarioLevel
        {
            get => _scenarioLevel;
            set => SetProperty(ref _scenarioLevel, value);
        }

        /// <summary>Đặt sẵn mỗi bản vẽ vào một khung bản vẽ khổ vừa đủ (A3 → A0) ở tỷ lệ bản vẽ.</summary>
        public bool ScenarioWithSheet
        {
            get => _scenarioWithSheet;
            set => SetProperty(ref _scenarioWithSheet, value);
        }

        public ICommand CreateScenarioCommand => _createScenarioCommand!;

        public ICommand EditTemplatesCommand => _editTemplatesCommand!;

        private void InitScenarios()
        {
            _createScenarioCommand = new RelayCommand(CreateScenario, () => Scenarios.Any(s => s.IsChecked));
            _editTemplatesCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.ViewTemplates));
            LoadScenarioOptions();
        }

        /// <summary>Nạp lại kịch bản (giữ ô đã tích) và danh sách tầng (giữ tầng đang chọn).</summary>
        private void LoadScenarioOptions()
        {
            if (_createScenarioCommand is null)
            {
                return; // chưa khởi tạo xong
            }

            var checkedIds = new HashSet<string>(Scenarios.Where(s => s.IsChecked).Select(s => s.Id));
            bool first = Scenarios.Count == 0;
            foreach (ScenarioOptionViewModel old in Scenarios)
            {
                old.PropertyChanged -= OnScenarioToggled;
            }

            Scenarios.Clear();
            foreach (ViewTemplate template in _service.LoadTemplates())
            {
                bool on = first ? template.Id == "tpl-kt" : checkedIds.Contains(template.Id);
                var option = new ScenarioOptionViewModel(template, on);
                option.PropertyChanged += OnScenarioToggled;
                Scenarios.Add(option);
            }

            string keep = _scenarioLevel?.Id ?? string.Empty;
            ScenarioLevels.Clear();
            ScenarioLevels.Add(new ScenarioLevelOption(string.Empty, "Mọi tầng đã có mặt bằng"));
            foreach (BuildingLevel level in ProjectRules.Sorted(_service.GetCurrent().Levels))
            {
                ScenarioLevels.Add(new ScenarioLevelOption(level.Id, level.Name));
            }

            _scenarioLevel = ScenarioLevels.FirstOrDefault(l => l.Id == keep) ?? ScenarioLevels[0];
            OnPropertyChanged(nameof(ScenarioLevel));
            RelayCommand.RaiseCanExecuteChanged();
        }

        private void OnScenarioToggled(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => RelayCommand.RaiseCanExecuteChanged();

        private void CreateScenario()
        {
            var request = new ScenarioRequest { WithSheet = _scenarioWithSheet };
            request.TemplateIds.AddRange(Scenarios.Where(s => s.IsChecked).Select(s => s.Id));
            if (!string.IsNullOrEmpty(_scenarioLevel?.Id))
            {
                request.LevelIds.Add(_scenarioLevel!.Id);
            }

            if (request.TemplateIds.Count == 0)
            {
                return;
            }

            _service.PendingScenario = request;
            _commands.Send(ProjectCommandNames.ScenarioView);
        }
    }
}
