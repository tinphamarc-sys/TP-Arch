using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một thẻ nội dung mặt bằng trên tab Bản vẽ (kiến trúc, nội thất, lát sàn, trần… — kịch bản của bản vẽ): hình + tên ngắn, bấm = vẽ mặt bằng đó.</summary>
    public sealed class ScenarioOptionViewModel
    {
        internal ScenarioOptionViewModel(string name, string label, string picture, ICommand open)
        {
            Name = name;
            Label = label;
            Picture = picture;
            OpenCommand = open;
        }

        /// <summary>Tên đủ (chú thích rê chuột).</summary>
        public string Name { get; }

        public string Label { get; }

        /// <summary>Mã hình (Core ToolPictures).</summary>
        public string Picture { get; }

        public ICommand OpenCommand { get; }
    }

    /// <summary>
    /// Khối "Mặt bằng" của tab Bản vẽ (24/12, spec docs/specs/ui/picture-tabs.md; trước là danh sách tick kịch bản + tầng + khung): mỗi nội dung một thẻ hình, bấm = chạy
    /// TPA_SCENARIO_VIEW với nội dung đó tick sẵn (chọn mặt bằng → đặt; tick thêm nội dung khác trên mini panel). Thẻ cuối = bảng Kịch bản.
    /// </summary>
    public sealed partial class ProjectViewModel
    {
        private string _scenarioKey = string.Empty;

        public ObservableCollection<ScenarioOptionViewModel> Scenarios { get; } = new ObservableCollection<ScenarioOptionViewModel>();

        /// <summary>Dựng lại thẻ khi kịch bản của bản vẽ đổi (đổi bản vẽ, sửa bảng) — không đổi thì giữ nguyên.</summary>
        private void LoadScenarioOptions()
        {
            List<ViewTemplate> templates = _service.LoadTemplates().ToList();
            string key = string.Join("|", templates.Select(t => t.Id + ":" + t.Name + ":" + ScenarioRules.Picture(t)));
            if (Scenarios.Count > 0 && key == _scenarioKey)
            {
                return;
            }

            _scenarioKey = key;
            Scenarios.Clear();
            foreach (ViewTemplate template in templates)
            {
                string id = template.Id;
                Scenarios.Add(new ScenarioOptionViewModel(template.Name, ScenarioRules.ShortName(template.Name), ScenarioRules.Picture(template),
                    new RelayCommand(() => OpenScenario(id))));
            }

            Scenarios.Add(new ScenarioOptionViewModel("Sửa nội dung từng loại mặt bằng", "Sửa mẫu", "PlanEdit",
                new RelayCommand(() => _commands.Send(ProjectCommandNames.ViewTemplates))));
        }

        private void OpenScenario(string id)
        {
            ToolState.SetString(ScenarioPickPanel.TickKey, id);
            _commands.Send(ProjectCommandNames.ScenarioView);
        }
    }
}
