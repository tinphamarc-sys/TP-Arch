using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Ô "tầng đang vẽ" ở đầu khung palette (hiện ở mọi tab — spec docs/specs/project/working-level.md): tên + cos tầng đang vẽ, bấm → danh sách
    /// tầng (cao xuống thấp), Theo khung đang xem, Thiết lập tầng…. Đổi tầng chỉ đổi trong bộ nhớ (như ô chọn tầng cũ), không ghi bản vẽ.
    /// </summary>
    public sealed class LevelSwitcherViewModel : ObservableObject
    {
        private readonly IProjectService _project;
        private readonly ILevelFollowOption _follow;
        private string _name = string.Empty;
        private string _cos = string.Empty;
        private string _hint = string.Empty;
        private bool _isOpen;

        public LevelSwitcherViewModel(IProjectService project, ICommandSender commands, ILevelFollowOption follow)
        {
            _project = project ?? throw new ArgumentNullException(nameof(project));
            _follow = follow ?? throw new ArgumentNullException(nameof(follow));
            if (commands is null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            PickCommand = new RelayCommand(p =>
            {
                IsOpen = false;
                if (p is LevelChoice choice && !choice.IsCurrent)
                {
                    _project.SetWorkingLevel(choice.Id);
                }
            });
            ToggleFollowCommand = new RelayCommand(() => FollowView = !FollowView);
            SetupCommand = new RelayCommand(() =>
            {
                IsOpen = false;
                commands.Send(ProjectCommandNames.LevelsForm);
            });

            _project.Changed += (sender, args) => Refresh();
            _follow.FollowChanged += (sender, args) => OnPropertyChanged(nameof(FollowView));
            Refresh();
        }

        public ObservableCollection<LevelChoice> Levels { get; } = new ObservableCollection<LevelChoice>();

        /// <summary>Tên tầng đang vẽ: "Tầng 2".</summary>
        public string Name
        {
            get => _name;
            private set => SetProperty(ref _name, value);
        }

        /// <summary>Cos tầng đang vẽ: "+3.600".</summary>
        public string Cos
        {
            get => _cos;
            private set => SetProperty(ref _cos, value);
        }

        /// <summary>Một dòng: tường mới lấy chân / cao theo tầng này.</summary>
        public string Hint
        {
            get => _hint;
            private set => SetProperty(ref _hint, value);
        }

        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                if (SetProperty(ref _isOpen, value))
                {
                    OnPropertyChanged(nameof(IsClosed));
                }
            }
        }

        /// <summary>Ô bấm được khi danh sách đang đóng (bấm lại ô lúc đang mở chỉ để đóng, không mở lại).</summary>
        public bool IsClosed => !_isOpen;

        public bool FollowView
        {
            get => _follow.FollowView;
            set
            {
                if (_follow.FollowView != value)
                {
                    _follow.FollowView = value;
                    OnPropertyChanged();
                }
            }
        }

        public ICommand PickCommand { get; }

        public ICommand ToggleFollowCommand { get; }

        public ICommand SetupCommand { get; }

        public void Refresh()
        {
            ProjectModel model = _project.GetCurrent();
            BuildingLevel? current = model.CurrentLevel;
            Levels.Clear();
            foreach ((string id, string name, string cos) in LevelChoices.TopDown(model.Levels))
            {
                Levels.Add(new LevelChoice(id, name, cos, id == current?.Id));
            }

            Name = current?.Name ?? "Chưa có tầng";
            Cos = current is null ? string.Empty : ProjectRules.FormatCos(current.Elevation);
            if (current is null)
            {
                Hint = string.Empty;
                return;
            }

            double? wall = ProjectRules.WallHeight(model, current);
            Hint = wall.HasValue
                ? $"Tường mới: chân {Cos}, cao {wall.Value.ToString("0.##", CultureInfo.InvariantCulture)}"
                : $"Tường mới: chân {Cos}";
        }
    }

    /// <summary>Một dòng trong danh sách tầng của ô tầng đang vẽ.</summary>
    public sealed class LevelChoice
    {
        public LevelChoice(string id, string name, string cos, bool isCurrent)
        {
            Id = id;
            Name = name;
            Cos = cos;
            IsCurrent = isCurrent;
        }

        public string Id { get; }

        public string Name { get; }

        public string Cos { get; }

        public bool IsCurrent { get; }
    }
}
